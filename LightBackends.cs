using System.Collections.Concurrent;
using System.IO;
using System.Net.Http;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;

namespace ResetExplode;

/// <summary>Uma "ponte" para um fabricante/serviço de iluminação (Corsair iCUE, OpenRGB, Razer Chroma...).</summary>
public interface ILightBackend
{
    string Name { get; }
    /// <summary>Intervalo mínimo entre envios para o mesmo dispositivo (0 = a cada quadro).</summary>
    int MinIntervalMs { get; }
    /// <summary>Assume o controle do dispositivo. Devolve 0 se deu certo.</summary>
    int Acquire(LightDevice d, bool exclusive);
    int Send(LightDevice d, ReadOnlySpan<(byte R, byte G, byte B)> colors);
    void Release(LightDevice d);
    /// <summary>Chamado depois de liberar todos os dispositivos desta ponte.</summary>
    void EndSession();
    string ErrorText(int e);
    void Shutdown();
}

/// <summary>Dispositivo de iluminação já traduzido para um formato comum entre as pontes.</summary>
public sealed class LightDevice
{
    public ILightBackend Backend { get; init; } = null!;
    public string Id { get; init; } = "";
    public string Name { get; init; } = "";
    public string Detail { get; init; } = "";
    /// <summary>Posição horizontal (0–1) de cada LED; o tamanho do vetor é a quantidade de LEDs.</summary>
    public double[] LedX { get; init; } = Array.Empty<double>();
    public int LedCount => LedX?.Length ?? 0;
    public object? Native { get; init; }
    public string Key => (Backend?.Name ?? "") + "|" + Id;
}

// =====================================================================================================================
// Corsair iCUE (usa CorsairSdk.cs)
// =====================================================================================================================
public sealed class CorsairBackend : ILightBackend
{
    private readonly CorsairSdk? _sdk;
    private readonly Func<CorsairDevice, (byte R, byte G, byte B)[], int>? _sendOverride;
    private readonly Func<CorsairDevice, int, int>? _acquireOverride;
    private readonly Func<CorsairDevice, int>? _releaseOverride;

    // Envio fora da janela, como OpenRGB/Razer: o tick de 33 ms só
    // enfileira a última cor de cada dispositivo (coalescência) e um
    // worker único chama o SDK nativo. iCUE travado bloqueia o worker,
    // nunca a janela. O gate serializa TODAS as chamadas ao SDK
    // (SetColors usa buffer compartilhado no CorsairSdk; Acquire/
    // Release/Shutdown não intercalam com um envio em andamento) e a
    // geração descarta quadro pendente de sessão anterior: liberar ou
    // desconectar não é repintado por quadro atrasado.
    private readonly ConcurrentDictionary<string, (CorsairDevice Device, long Generation, (byte R, byte G, byte B)[] Colors)> _pending = new();
    private readonly object _sdkGate = new();
    private int _workerRunning;
    private long _generation;
    private int _errors;

    public CorsairBackend(CorsairSdk sdk) => _sdk = sdk;

    /// <summary>Costura de teste: chamadas ao SDK injetáveis (sem iCUE).</summary>
    internal CorsairBackend(
        Func<CorsairDevice, (byte R, byte G, byte B)[], int> sendOverride,
        Func<CorsairDevice, int, int>? acquireOverride = null,
        Func<CorsairDevice, int>? releaseOverride = null)
    {
        _sendOverride = sendOverride;
        _acquireOverride = acquireOverride;
        _releaseOverride = releaseOverride;
    }

    /// <summary>Erros de envio no worker (a janela só vê "aceito").</summary>
    internal int SendErrors => Volatile.Read(ref _errors);

    /// <summary>Geração corrente da fila (costura de teste/diagnóstico).</summary>
    internal long CurrentGeneration => Volatile.Read(ref _generation);

    private void InvalidatePending()
    {
        Interlocked.Increment(ref _generation);
        _pending.Clear();
    }

    public string Name => "Corsair iCUE";
    public int MinIntervalMs => 0;

    public List<LightDevice> Wrap(IEnumerable<CorsairDevice> devs) => devs.Select(d => new LightDevice
    {
        Backend = this, Id = d.Id,
        Name = string.IsNullOrWhiteSpace(d.Model) ? d.TypeName : d.Model,
        Detail = $"Corsair · {d.TypeName} · {d.LedCount} LEDs",
        LedX = d.LedX, Native = d,
    }).ToList();

    public int Acquire(LightDevice d, bool exclusive)
    {
        if (d.Native is not CorsairDevice dev) return 1;
        InvalidatePending();
        lock (_sdkGate)
            return _acquireOverride?.Invoke(dev, exclusive ? 1 : 0)
                   ?? _sdk?.RequestControl(dev, exclusive ? 1 : 0) ?? 1;
    }

    /// <summary>
    /// Enfileira a última cor do dispositivo e volta na hora: 0 =
    /// aceito (igual a OpenRGB/Razer), 1 = dispositivo desconhecido.
    /// Falha do SDK acontece no worker e fica no log.
    /// </summary>
    public int Send(LightDevice d, ReadOnlySpan<(byte R, byte G, byte B)> colors)
    {
        if (d.Native is not CorsairDevice dev) return 1;
        _pending[d.Id] = (dev, Volatile.Read(ref _generation), colors.ToArray());
        if (Interlocked.Exchange(ref _workerRunning, 1) == 0)
            _ = Task.Run(DrainPending);
        return 0;
    }

    private void DrainPending()
    {
        try
        {
            while (!_pending.IsEmpty)
            {
                foreach (string id in _pending.Keys.ToArray())
                {
                    if (!_pending.TryRemove(id, out var frame)) continue;
                    try
                    {
                        int err;
                        // Geração conferida dentro do gate: descarte e
                        // envio são atômicos frente ao Release.
                        lock (_sdkGate)
                        {
                            if (frame.Generation != Volatile.Read(ref _generation)) continue;
                            err = _sendOverride?.Invoke(frame.Device, frame.Colors)
                                  ?? _sdk?.SetColors(frame.Device, frame.Colors) ?? 1;
                        }
                        if (err != 0)
                        {
                            Interlocked.Increment(ref _errors);
                            if (frame.Generation == Volatile.Read(ref _generation))
                                AppLog.WarnOnce("integracao",
                                    "Falha ao enviar cores ao iCUE: " + CorsairSdk.ErrorText(err));
                        }
                    }
                    catch (Exception ex)
                    {
                        Interlocked.Increment(ref _errors);
                        if (frame.Generation == Volatile.Read(ref _generation))
                            AppLog.WarnOnce("integracao", "Falha ao enviar cores ao iCUE.", ex);
                    }
                }
            }
        }
        catch (Exception ex)
        {
            // Falha fora do envio de um quadro (montar a lista de
            // pendentes, por exemplo) nao pode morrer em silencio no
            // Task.Run solto: registra uma vez e o finally retoma.
            AppLog.WarnOnce("integracao", "Falha no worker de envio de cores ao iCUE.", ex);
        }
        finally
        {
            Interlocked.Exchange(ref _workerRunning, 0);
            // Quadro que entrou na janela de saída não se perde.
            if (!_pending.IsEmpty
                && Interlocked.Exchange(ref _workerRunning, 1) == 0)
                _ = Task.Run(DrainPending);
        }
    }

    public void Release(LightDevice d)
    {
        InvalidatePending();
        if (d.Native is not CorsairDevice dev) return;
        lock (_sdkGate)
        {
            if (_releaseOverride != null) _releaseOverride(dev);
            else _sdk?.ReleaseControl(dev);
        }
    }

    public void EndSession() => InvalidatePending();
    public string ErrorText(int e) => CorsairSdk.ErrorText(e);

    public void Shutdown()
    {
        InvalidatePending();
        // Espera um envio nativo em andamento terminar: quem chama
        // libera o SDK (buffer de cores) logo depois, sem corrida.
        lock (_sdkGate) { }
    }
}

// =====================================================================================================================
// OpenRGB (servidor SDK em localhost:6742). Cobre MSI Mystic Light, Gigabyte RGB Fusion, ASUS Aura, RAM, Razer, Logitech, etc.
// Protocolo binário little-endian; negociamos a versão 3 do protocolo.
// =====================================================================================================================
public sealed class OpenRgbBackend : ILightBackend
{
    private TcpClient? _tcp;
    private NetworkStream? _ns;
    // Prazo total da conversa de conexão (timestamp monotônico; 0 =
    // sem prazo): ReadTimeout é por leitura e renova a cada byte,
    // então servidor gotejando prenderia o conectar sem fim.
    private long _connectDeadline;
    internal const int ConnectDeadlineSeconds = 15;
    internal static int RemainingMs(long deadline, long now)
    {
        if (deadline == 0) return 3000;
        double ms = System.Diagnostics.Stopwatch.GetElapsedTime(now, deadline)
            .TotalMilliseconds;
        return ms <= 0 ? 0 : (int)Math.Min(3000, Math.Ceiling(ms));
    }
    private int _proto = 3;
    private readonly Dictionary<string, (int Index, int ActiveMode, byte[]? ModeBytes)> _info = new();
    // _info é lido no tick/envio e trocado no Connect (outra thread):
    // Dictionary sem trava corrompe ou lança em leitura+escrita juntas.
    private readonly object _infoGate = new();

    // Envio fora da janela, como o Razer: o tick de 33 ms só enfileira a
    // última cor de cada dispositivo (coalescência) e um worker único
    // escreve no socket. Servidor travado bloqueia o worker até o
    // WriteTimeout, nunca a janela. O gate serializa TODAS as escritas
    // (cabeçalho+payload nunca intercalam com Acquire/Release/Connect)
    // e a geração descarta quadro pendente de sessão anterior: parar o
    // controle restaura o modo e quadro atrasado não repinta depois.
    private readonly ConcurrentDictionary<string, (uint Index, long Generation, byte[] Payload)> _pending = new();
    private readonly object _writeGate = new();
    private int _workerRunning;
    private long _generation;
    private int _errors;
    private readonly Action<uint, uint, byte[]>? _writeOverride;

    public OpenRgbBackend() { }

    /// <summary>Costura de teste: escrita injetável (sem servidor).</summary>
    internal OpenRgbBackend(Action<uint, uint, byte[]> writeOverride) =>
        _writeOverride = writeOverride;

    /// <summary>Erros de envio no worker (a janela só vê "aceito").</summary>
    internal int SendErrors => Volatile.Read(ref _errors);

    /// <summary>Geração corrente da fila (costura de teste/diagnóstico).</summary>
    internal long CurrentGeneration => Volatile.Read(ref _generation);

    /// <summary>Registra dispositivo sem servidor (costura de teste).</summary>
    internal void RegisterDevice(string id, int index, int activeMode = 0, byte[]? modeBytes = null)
    {
        lock (_infoGate) _info[id] = (index, activeMode, modeBytes);
    }

    private bool TryGetInfo(string id,
        out (int Index, int ActiveMode, byte[]? ModeBytes) info)
    {
        lock (_infoGate) return _info.TryGetValue(id, out info);
    }

    private void InvalidatePending()
    {
        Interlocked.Increment(ref _generation);
        _pending.Clear();
    }

    public string Name => "OpenRGB";
    public int MinIntervalMs => 25;
    public int ProtocolVersion => _proto;

    private const uint ReqControllerCount = 0, ReqControllerData = 1, ReqProtocolVersion = 40, SetClientName = 50,
                       UpdateMode = 1101, UpdateLeds = 1050, SetCustomMode = 1100;

    // ---------------- Protocolo puro (testável sem servidor) ----------------

    internal static byte[] BuildHeader(uint dev, uint type, int payloadLength)
    {
        var h = new byte[16];
        "ORGB"u8.CopyTo(h);
        BitConverter.TryWriteBytes(h.AsSpan(4), dev);
        BitConverter.TryWriteBytes(h.AsSpan(8), type);
        BitConverter.TryWriteBytes(h.AsSpan(12), (uint)Math.Max(0, payloadLength));
        return h;
    }

    internal static bool TryParseHeader(ReadOnlySpan<byte> h, out uint dev, out uint type, out int size)
    {
        dev = 0; type = 0; size = 0;
        if (h.Length < 16 || h[0] != 'O' || h[1] != 'R' || h[2] != 'G' || h[3] != 'B') return false;
        dev = BitConverter.ToUInt32(h[4..]);
        type = BitConverter.ToUInt32(h[8..]);
        uint raw = BitConverter.ToUInt32(h[12..]);
        if (raw > 4_000_000) return false;
        size = (int)raw;
        return true;
    }

    internal static bool TryReadUInt32(byte[]? data, out uint value)
    {
        value = 0;
        if (data == null || data.Length < 4) return false;
        value = BitConverter.ToUInt32(data, 0);
        return true;
    }

    /// <summary>Versão negociada: no máximo 3; abaixo de 3 é antiga demais (devolve o valor para a mensagem).</summary>
    internal static int NegotiateProtocol(uint server) => (int)Math.Min(3u, server);

    internal static double[] LedPositions(int leds)
    {
        if (leds <= 0) return Array.Empty<double>();
        var x = new double[leds];
        for (int k = 0; k < leds; k++) x[k] = leds > 1 ? k / (double)(leds - 1) : 0;
        return x;
    }

    internal static byte[] BuildLedPayload(ReadOnlySpan<(byte R, byte G, byte B)> colors, int ledCount)
    {
        int n = Math.Max(0, Math.Min(colors.Length, ledCount));
        var p = new byte[6 + 4 * n];
        BitConverter.TryWriteBytes(p.AsSpan(0), (uint)p.Length);
        BitConverter.TryWriteBytes(p.AsSpan(4), (ushort)n);
        for (int i = 0; i < n; i++) { p[6 + i * 4] = colors[i].R; p[7 + i * 4] = colors[i].G; p[8 + i * 4] = colors[i].B; }
        return p;
    }

    internal static byte[] BuildModePayload(int active, byte[] mode)
    {
        var p = new byte[8 + mode.Length];
        BitConverter.TryWriteBytes(p.AsSpan(0), (uint)p.Length);
        BitConverter.TryWriteBytes(p.AsSpan(4), (uint)active);
        mode.CopyTo(p, 8);
        return p;
    }

    private void Write(uint dev, uint type, byte[] payload)
    {
        lock (_writeGate)
        {
            if (_writeOverride != null) { _writeOverride(dev, type, payload); return; }
            // Captura local: Shutdown concorrente anula o campo e
            // descarta o stream; reler _ns no meio virava
            // NullReferenceException em vez de falha de conexão.
            NetworkStream ns = _ns
                ?? throw new IOException("sem conexão com o OpenRGB");
            var h = BuildHeader(dev, type, payload.Length);
            ns.Write(h, 0, 16);
            if (payload.Length > 0) ns.Write(payload, 0, payload.Length);
            ns.Flush();
        }
    }

    private byte[] ReadExact(int n)
    {
        var b = new byte[n];
        int o = 0;
        while (o < n)
        {
            int remaining = RemainingMs(_connectDeadline,
                System.Diagnostics.Stopwatch.GetTimestamp());
            if (remaining <= 0)
                throw new IOException("o OpenRGB demorou demais para responder");
            _ns!.ReadTimeout = remaining;
            int r = _ns.Read(b, o, n - o);
            if (r <= 0) throw new IOException("conexão encerrada pelo OpenRGB");
            o += r;
        }
        return b;
    }

    /// <summary>Lê pacotes até chegar o do tipo pedido (ignora avisos assíncronos do servidor).</summary>
    private byte[] ReadType(uint wanted)
    {
        for (int i = 0; i < 20; i++)
        {
            var h = ReadExact(16);
            if (!TryParseHeader(h, out _, out uint type, out int size))
                throw new IOException("resposta inválida ou pacote grande demais (não é o protocolo do OpenRGB)");
            var data = size > 0 ? ReadExact(size) : Array.Empty<byte>();
            if (type == wanted) return data;
        }
        throw new IOException("o OpenRGB não respondeu como esperado");
    }

    private static string Str(BinaryReader r)
    {
        int len = r.ReadUInt16();
        var b = r.ReadBytes(len);
        if (b.Length < len) throw new EndOfStreamException("dados do controlador truncados");
        int n = b.Length;
        while (n > 0 && b[n - 1] == 0) n--;
        return Encoding.UTF8.GetString(b, 0, n);
    }

    private (string Name, string Vendor, int Leds, int Active, byte[]? ModeBytes) Parse(byte[] data) => ParseControllerData(data, _proto);

    internal static (string Name, string Vendor, int Leds, int Active, byte[]? ModeBytes) ParseControllerData(byte[] data, int proto)
    {
        using var ms = new MemoryStream(data);
        using var r = new BinaryReader(ms);
        r.ReadUInt32(); // tamanho
        r.ReadInt32();  // tipo do dispositivo
        string name = Str(r);
        string vendor = proto >= 1 ? Str(r) : "";
        Str(r);                       // descrição
        Str(r); Str(r); Str(r);       // versão, serial, local
        int numModes = r.ReadUInt16();
        int active = r.ReadInt32();
        byte[]? activeBytes = null;
        for (int m = 0; m < numModes; m++)
        {
            int start = (int)ms.Position;
            Str(r); r.ReadInt32(); r.ReadUInt32();                    // nome, valor, flags
            r.ReadUInt32(); r.ReadUInt32();                           // velocidade mín/máx
            if (proto >= 3) { r.ReadUInt32(); r.ReadUInt32(); }      // brilho mín/máx
            r.ReadUInt32(); r.ReadUInt32();                           // cores mín/máx
            r.ReadUInt32();                                           // velocidade
            if (proto >= 3) r.ReadUInt32();                          // brilho
            r.ReadUInt32(); r.ReadUInt32();                           // direção, modo de cor
            int nc = r.ReadUInt16();
            r.ReadBytes(nc * 4);
            if (m == active) activeBytes = data[start..(int)ms.Position];
        }
        int numZones = r.ReadUInt16();
        for (int z = 0; z < numZones; z++)
        {
            Str(r); r.ReadInt32(); r.ReadUInt32(); r.ReadUInt32(); r.ReadUInt32();
            int matrixLen = r.ReadUInt16();
            if (matrixLen > 0) r.ReadBytes(matrixLen);
        }
        int numLeds = r.ReadUInt16();
        return (name, vendor, numLeds, active, activeBytes);
    }

    public (List<LightDevice> Devices, string Status) Connect(string host, int port)
    {
        Shutdown();
        var list = new List<LightDevice>();
        try
        {
            var tcp = new TcpClient { NoDelay = true };
            // Cancelamento com prazo em vez de Wait(2000): timeout não
            // deixa ConnectAsync pendente sem observação e a recusa
            // chega como SocketException, sem AggregateException.
            // Chamador já roda fora da janela (Task.Run).
            using (var connectCts = new CancellationTokenSource(2000))
            {
                try { tcp.ConnectAsync(host, port, connectCts.Token).AsTask().GetAwaiter().GetResult(); }
                catch (OperationCanceledException)
                {
                    tcp.Dispose();
                    return (list, "o OpenRGB não respondeu na porta " + port + ".");
                }
                // Recusa (servidor desligado) também descarta: _tcp ainda
                // é nulo aqui, então o Shutdown do catch externo não
                // alcançava este socket e o handle vazava até o GC.
                catch { tcp.Dispose(); throw; }
            }
            _tcp = tcp;
            _ns = tcp.GetStream();
            _ns.ReadTimeout = 3000;
            _ns.WriteTimeout = 3000;
            _connectDeadline = System.Diagnostics.Stopwatch.GetTimestamp()
                + ConnectDeadlineSeconds
                    * System.Diagnostics.Stopwatch.Frequency;

            Write(0, SetClientName, Encoding.ASCII.GetBytes("RESET EXPLODE\0"));
            Write(0, ReqProtocolVersion, BitConverter.GetBytes(3u));
            uint server;
            try
            {
                if (!TryReadUInt32(ReadType(ReqProtocolVersion), out server)) throw new IOException("resposta curta");
            }
            catch (IOException) { Shutdown(); return (list, "o OpenRGB é antigo demais (sem negociação de protocolo). Atualize para a versão 0.9 ou mais nova."); }
            _proto = NegotiateProtocol(server);
            if (_proto < 3) { Shutdown(); return (list, $"protocolo {_proto} do OpenRGB é antigo. Atualize para a versão 0.9 ou mais nova."); }

            Write(0, ReqControllerCount, Array.Empty<byte>());
            if (!TryReadUInt32(ReadType(ReqControllerCount), out uint countRaw) || countRaw > 1024)
                throw new IOException("contagem de controladores inválida");
            int count = (int)countRaw;
            var found = new Dictionary<string, (int, int, byte[]?)>();
            for (int i = 0; i < count; i++)
            {
                Write((uint)i, ReqControllerData, BitConverter.GetBytes((uint)_proto));
                var (name, vendor, leds, active, modeBytes) = Parse(ReadType(ReqControllerData));
                if (leds <= 0) continue;
                string id = $"{i}:{name}";
                found[id] = (i, active, modeBytes);
                var x = LedPositions(leds);
                list.Add(new LightDevice
                {
                    Backend = this, Id = id, Name = name,
                    Detail = $"OpenRGB · {(string.IsNullOrWhiteSpace(vendor) ? "—" : vendor)} · {leds} LEDs",
                    LedX = x,
                });
            }
            // Troca atômica no fim: envio durante a conversa usa o
            // registro anterior (limpo pelo Shutdown inicial), nunca
            // índice velho no servidor novo nem dicionário pela metade.
            lock (_infoGate)
            {
                _info.Clear();
                foreach (var kv in found) _info[kv.Key] = kv.Value;
            }
            _connectDeadline = 0;
            return (list, $"conectado (protocolo {_proto}) · {PluralText.Count(list.Count, "dispositivo", "dispositivos")} com LEDs de {count}.");
        }
        catch (Exception ex)
        {
            Shutdown();
            bool refused = ex is SocketException;
            return (list, refused
                ? "o OpenRGB não está com o servidor SDK ligado em " + host + ":" + port + "."
                : "falha na conversa com o OpenRGB: " + UserErrorText.From(ex));
        }
    }

    public int Acquire(LightDevice d, bool exclusive)
    {
        if (!TryGetInfo(d.Id, out var info)) return 1;
        try { Write((uint)info.Index, SetCustomMode, Array.Empty<byte>()); return 0; }
        catch (Exception ex) { AppLog.WarnOnce("integracao", "Falha ao assumir dispositivo no OpenRGB.", ex); return 1; }
    }

    /// <summary>
    /// Enfileira a última cor do dispositivo e volta na hora: 0 =
    /// aceito (igual ao Razer), 1 = sem conexão ou dispositivo
    /// desconhecido. Falha de escrita acontece no worker e fica no log.
    /// </summary>
    public int Send(LightDevice d, ReadOnlySpan<(byte R, byte G, byte B)> colors)
    {
        if (_ns == null && _writeOverride == null) return 1;
        if (!TryGetInfo(d.Id, out var info)) return 1;
        _pending[d.Id] = ((uint)info.Index, Volatile.Read(ref _generation),
                          BuildLedPayload(colors, d.LedCount));
        if (Interlocked.Exchange(ref _workerRunning, 1) == 0)
            _ = Task.Run(DrainPending);
        return 0;
    }

    private void DrainPending()
    {
        try
        {
            while (!_pending.IsEmpty)
            {
                foreach (string id in _pending.Keys.ToArray())
                {
                    if (!_pending.TryRemove(id, out var frame)) continue;
                    try
                    {
                        // Geração conferida dentro do gate: descarte e
                        // escrita são atômicos frente ao Release — quadro
                        // pendente nunca repinta depois de restaurar.
                        lock (_writeGate)
                        {
                            if (frame.Generation == Volatile.Read(ref _generation))
                                Write(frame.Index, UpdateLeds, frame.Payload);
                        }
                    }
                    catch (Exception ex)
                    {
                        Interlocked.Increment(ref _errors);
                        // Dispose no fechamento/reconexão não é falha nova.
                        if (frame.Generation == Volatile.Read(ref _generation))
                            AppLog.WarnOnce("integracao", "Falha ao enviar cores ao OpenRGB.", ex);
                    }
                }
            }
        }
        catch (Exception ex)
        {
            // Falha fora do envio de um quadro (montar a lista de
            // pendentes, por exemplo) nao pode morrer em silencio no
            // Task.Run solto: registra uma vez e o finally retoma.
            AppLog.WarnOnce("integracao", "Falha no worker de envio de cores ao OpenRGB.", ex);
        }
        finally
        {
            Interlocked.Exchange(ref _workerRunning, 0);
            // Quadro que entrou na janela de saída não se perde.
            if (!_pending.IsEmpty
                && Interlocked.Exchange(ref _workerRunning, 1) == 0)
                _ = Task.Run(DrainPending);
        }
    }

    /// <summary>Volta o dispositivo ao modo que estava ativo quando conectamos.</summary>
    public void Release(LightDevice d)
    {
        // Pendentes de todos os dispositivos caem: o único chamador para
        // o controle inteiro antes de liberar (StopLighting).
        InvalidatePending();
        if (!TryGetInfo(d.Id, out var info)) return;
        try
        {
            var (idx, active, mode) = info;
            if (mode == null) return;
            Write((uint)idx, UpdateMode, BuildModePayload(active, mode));
        }
        catch (Exception ex) { AppLog.WarnOnce("integracao", "Falha ao liberar um dispositivo no OpenRGB.", ex); }
    }

    public void EndSession() => InvalidatePending();
    public string ErrorText(int e) => e == 0 ? "sem erro" : "falha de comunicação com o OpenRGB";

    public void Shutdown()
    {
        InvalidatePending();
        // Registro limpo: id da sessão anterior não envia para a
        // próxima conexão (índice pode ser de outro dispositivo).
        lock (_infoGate) _info.Clear();
        NetworkStream? ns = Interlocked.Exchange(ref _ns, null);
        TcpClient? tcp = Interlocked.Exchange(ref _tcp, null);
        try { ns?.Dispose(); } catch { }
        try { tcp?.Dispose(); } catch { }
    }
}

// =====================================================================================================================
// Razer Chroma (API REST local do Razer Synapse, porta 54235). Cor única por categoria de dispositivo.
// =====================================================================================================================
public sealed class RazerChromaBackend : ILightBackend
{
    // Serviço local do Synapse: redirect não pode apontar o app para outro endereço.
    private static readonly HttpClient Http = HttpClients.Create(
        TimeSpan.FromSeconds(3), allowAutoRedirect: false);
    private string? _uri;
    private long _lastBeat;
    private int _errors;
    // Geração da sessão: cor/heartbeat enfileirados numa sessão não
    // vazam para a próxima após EndSession + Connect novo (mesmo
    // padrão Corsair/OpenRGB).
    private long _generation;
    internal long CurrentGeneration => Volatile.Read(ref _generation);
    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, (int Color, long Generation)> _pending = new();
    private int _workerRunning;
    private int _heartbeatRunning;

    private static readonly double[] SingleLed = { 0.0 };

    private static readonly (string Key, string Name)[] Kinds =
    {
        ("keyboard", "Teclado"), ("mouse", "Mouse"), ("headset", "Headset"), ("mousepad", "Mousepad"),
        ("keypad", "Keypad"), ("chromalink", "Chroma Link (iluminação do case)"),
    };

    public string Name => "Razer Chroma";
    public int MinIntervalMs => 100;
    public int Errors => _errors;

    private static async Task<string?> InitAsync()
    {
        var body = JsonSerializer.Serialize(new
        {
            title = "RESET EXPLODE",
            description = "Controle de iluminação do RESET EXPLODE",
            author = new { name = "RESET", contact = "https://github.com/GustavoReset/ResetExplode" },
            device_supported = Kinds.Select(k => k.Key).ToArray(),
            category = "application",
        });
        using var req = new HttpRequestMessage(HttpMethod.Post, "http://localhost:54235/razer/chromasdk")
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json"),
        };
        using var resp = await Http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead);
        return ParseSessionUri(await HttpClients.ReadStringCappedAsync(
            resp.Content, HttpClients.LocalMaxBytes, timeout: Http.Timeout));
    }

    public async Task<(List<LightDevice> Devices, string Status)> ConnectAsync()
    {
        var list = new List<LightDevice>();
        try
        {
            string? uri = await InitAsync();
            if (string.IsNullOrEmpty(uri)) return (list, "o Razer Synapse respondeu, mas não abriu a sessão do Chroma. Ative o Chroma Connect no Synapse.");
            Interlocked.Increment(ref _generation);
            _pending.Clear();
            Volatile.Write(ref _uri, uri);
            _lastBeat = Environment.TickCount64;
            foreach (var (key, name) in Kinds)
                list.Add(new LightDevice { Backend = this, Id = key, Name = name, Detail = "Razer Chroma · cor única (se você tiver este tipo de dispositivo)", LedX = SingleLed });
            return (list, "conectado ao Razer Synapse (Chroma). A lista mostra as categorias; as que você não tem simplesmente não reagem.");
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            return (list, ConnectFailureText(ex is TaskCanceledException));
        }
        catch (Exception ex) { return (list, "falha no Razer Chroma: " + UserErrorText.From(ex)); }
    }

    public int Acquire(LightDevice d, bool exclusive)
    {
        // Sessão nasce no ConnectAsync; aqui nada bloqueia a thread da UI.
        if (string.IsNullOrEmpty(_uri))
        {
            AppLog.WarnOnce("integracao", "Falha ao abrir sessão Razer Chroma.");
            return 1;
        }
        _lastBeat = Environment.TickCount64;
        return 0;
    }

    // ---------------- Regras puras (testáveis sem Synapse) ----------------

    /// <summary>Cor no formato BGR do Chroma.</summary>
    internal static int ToBgr(byte r, byte g, byte b) => r | (g << 8) | (b << 16);

    internal static string StaticEffectJson(int bgrColor) =>
        "{\"effect\":\"CHROMA_STATIC\",\"param\":{\"color\":" + bgrColor + "}}";

    internal static string? ParseSessionUri(string? json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json ?? "");
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty("uri", out var u)
                || u.ValueKind != JsonValueKind.String)
                return null;
            string? uri = u.GetString();
            return IsAllowedSessionUri(uri) ? uri!.TrimEnd('/') : null;
        }
        catch (JsonException) { return null; }
    }

    internal static bool HeartbeatDue(long nowMs, long lastBeatMs) => nowMs - lastBeatMs > 8000;

    /// <summary>Timeout do HttpClient não é ausência: Synapse lento
    /// merece mensagem diferente de Synapse não instalado.</summary>
    internal static string ConnectFailureText(bool timedOut) => timedOut
        ? "O Razer Synapse demorou para responder. Confira se ele está aberto e tente conectar de novo."
        : "Razer Chroma não encontrado. Instale o Razer Synapse (com o módulo Chroma) e deixe-o aberto.";

    /// <summary>Sessão só pode apontar para loopback HTTP, sem credencial/query.</summary>
    internal static bool IsAllowedSessionUri(string? value) =>
        Uri.TryCreate(value, UriKind.Absolute, out Uri? uri)
        && uri.Scheme == Uri.UriSchemeHttp
        && string.IsNullOrEmpty(uri.UserInfo)
        && string.IsNullOrEmpty(uri.Query)
        && string.IsNullOrEmpty(uri.Fragment)
        && uri.Port is >= 1024 and <= 65535
        && (uri.Host.Equals("localhost", StringComparison.OrdinalIgnoreCase)
            || uri.Host == "127.0.0.1" || uri.Host == "::1");

    public int Send(LightDevice d, ReadOnlySpan<(byte R, byte G, byte B)> colors)
    {
        if (Volatile.Read(ref _uri) == null || colors.Length == 0) return 1;
        // Coalescing: última cor de cada categoria vence, um worker só.
        _pending[d.Id] = (ToBgr(colors[0].R, colors[0].G, colors[0].B),
            Volatile.Read(ref _generation));
        if (Interlocked.Exchange(ref _workerRunning, 1) == 0)
            _ = Task.Run(DrainPendingAsync);
        long now = Environment.TickCount64;
        if (HeartbeatDue(now, _lastBeat)
            && Interlocked.Exchange(ref _heartbeatRunning, 1) == 0)
        {
            _lastBeat = now;
            string? uri = Volatile.Read(ref _uri);
            long generation = Volatile.Read(ref _generation);
            if (uri == null) { Interlocked.Exchange(ref _heartbeatRunning, 0); return 0; }
            _ = Task.Run(async () =>
            {
                try
                {
                    if (generation != Volatile.Read(ref _generation)) return;
                    using var req = new HttpRequestMessage(HttpMethod.Put, uri + "/heartbeat")
                    { Content = new StringContent("") };
                    using var r = await Http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead);
                }
                catch (Exception ex) { AppLog.WarnOnce("integracao", "Falha no heartbeat do Razer Synapse.", ex); }
                finally { Interlocked.Exchange(ref _heartbeatRunning, 0); }
            });
        }
        return 0;
    }

    private async Task DrainPendingAsync()
    {
        try
        {
            while (Volatile.Read(ref _uri) is { } uri && !_pending.IsEmpty)
            {
                long generation = Volatile.Read(ref _generation);
                foreach (string kind in _pending.Keys.ToArray())
                {
                    if (!_pending.TryRemove(kind, out var frame)) continue;
                    if (frame.Generation != generation) continue;
                    int color = frame.Color;
                    try
                    {
                        using var req = new HttpRequestMessage(HttpMethod.Put, $"{uri}/{kind}")
                        {
                            Content = new StringContent(
                                StaticEffectJson(color), Encoding.UTF8, "application/json"),
                        };
                        using var r = await Http.SendAsync(
                            req, HttpCompletionOption.ResponseHeadersRead);
                    }
                    catch (Exception ex)
                    {
                        Interlocked.Increment(ref _errors);
                        AppLog.WarnOnce("integracao", "Falha ao enviar cor ao Razer Chroma.", ex);
                    }
                }
            }
        }
        catch (Exception ex)
        {
            // Falha fora do envio de um quadro (montar a lista de
            // pendentes, por exemplo) nao pode morrer em silencio na
            // tarefa solta: registra uma vez e o finally retoma.
            AppLog.WarnOnce("integracao", "Falha no worker de envio de cores ao Razer Chroma.", ex);
        }
        finally
        {
            Interlocked.Exchange(ref _workerRunning, 0);
            if (!_pending.IsEmpty && Volatile.Read(ref _uri) != null
                && Interlocked.Exchange(ref _workerRunning, 1) == 0)
                _ = Task.Run(DrainPendingAsync);
        }
    }

    public void Release(LightDevice d) { }

    /// <summary>Fecha a sessão: o Synapse volta às luzes dele na hora.</summary>
    public void EndSession()
    {
        // Invalida a geração antes de fechar: worker/heartbeat em voo
        // param de enviar para a sessão que está morrendo.
        Interlocked.Increment(ref _generation);
        _pending.Clear();
        var uri = Interlocked.Exchange(ref _uri, null);
        if (uri == null) return;
        // Sem bloquear a thread que fecha (Wait travava o fechamento):
        // o DELETE vai em segundo plano e falha só deixa log.
        _ = Task.Run(async () =>
        {
            try { using var r = await Http.DeleteAsync(uri); }
            catch (Exception ex) { AppLog.WarnOnce("integracao", "Falha ao encerrar a sessão Razer Chroma.", ex); }
        });
    }

    public string ErrorText(int e) => e == 0 ? "sem erro" : "sessão do Razer Chroma indisponível";
    public void Shutdown() => EndSession();
}

