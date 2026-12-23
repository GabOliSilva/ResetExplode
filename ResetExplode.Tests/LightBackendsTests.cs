using System.IO;
using System.Text;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Pontes de iluminação: protocolo binário do OpenRGB e regras do Razer
/// Chroma, sem servidor nem Synapse.
/// </summary>
public sealed class LightBackendsTests
{
    [Fact]
    public void LightDevice_ToleraNulos()
    {
        var d = new LightDevice { Id = "x", LedX = null! };
        Assert.Equal(0, d.LedCount);
        Assert.Equal("|x", d.Key);
    }

    [Fact]
    public void Header_IdaEVoltaEValidacao()
    {
        byte[] h = OpenRgbBackend.BuildHeader(2, 1050, 14);
        Assert.Equal(16, h.Length);
        Assert.True(OpenRgbBackend.TryParseHeader(h, out uint dev, out uint type, out int size));
        Assert.Equal((2u, 1050u, 14), (dev, type, size));
        h[0] = (byte)'X';
        Assert.False(OpenRgbBackend.TryParseHeader(h, out _, out _, out _));
        Assert.False(OpenRgbBackend.TryParseHeader(new byte[8], out _, out _, out _));
        byte[] huge = OpenRgbBackend.BuildHeader(0, 1, int.MaxValue);
        Assert.False(OpenRgbBackend.TryParseHeader(huge, out _, out _, out _));
    }

    [Fact]
    public void OpenRgb_ConexaoRecusadaViraServidorDesligado()
    {
        // Porta livre recém-fechada em loopback: recusa imediata, sem
        // AggregateException nem tarefa pendente sem observação.
        var listener = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0);
        listener.Start();
        int port = ((System.Net.IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        var backend = new OpenRgbBackend();
        var (devices, status) = backend.Connect("127.0.0.1", port);
        Assert.Empty(devices);
        // Recusa imediata ou prazo esgotado, conforme a plataforma:
        // o que importa é status honesto sem exceção escapando.
        Assert.True(status.Contains("servidor SDK ligado") ||
                    status.Contains("não respondeu"), status);
    }

    [Fact]
    public void Payloads_LedsEModo()
    {
        var colors = new (byte, byte, byte)[] { (1, 2, 3), (4, 5, 6), (7, 8, 9) };
        byte[] p = OpenRgbBackend.BuildLedPayload(colors, ledCount: 2);
        Assert.Equal(14, p.Length);
        Assert.Equal(14u, BitConverter.ToUInt32(p, 0));
        Assert.Equal((ushort)2, BitConverter.ToUInt16(p, 4));
        Assert.Equal(new byte[] { 1, 2, 3, 0, 4, 5, 6, 0 }, p[6..]);
        Assert.Equal(6, OpenRgbBackend.BuildLedPayload(colors, 0).Length);

        byte[] mode = OpenRgbBackend.BuildModePayload(3, new byte[] { 9, 9 });
        Assert.Equal(10u, BitConverter.ToUInt32(mode, 0));
        Assert.Equal(3u, BitConverter.ToUInt32(mode, 4));
        Assert.Equal(new byte[] { 9, 9 }, mode[8..]);
    }

    [Fact]
    public void PosicoesENegociacao()
    {
        Assert.Equal(new[] { 0.0 }, OpenRgbBackend.LedPositions(1));
        Assert.Equal(new[] { 0.0, 0.5, 1.0 }, OpenRgbBackend.LedPositions(3));
        Assert.Empty(OpenRgbBackend.LedPositions(0));
        Assert.Equal(3, OpenRgbBackend.NegotiateProtocol(5));
        Assert.Equal(2, OpenRgbBackend.NegotiateProtocol(2));
        Assert.True(OpenRgbBackend.TryReadUInt32(BitConverter.GetBytes(7u), out uint v));
        Assert.Equal(7u, v);
        Assert.False(OpenRgbBackend.TryReadUInt32(new byte[2], out _));
        Assert.False(OpenRgbBackend.TryReadUInt32(null, out _));
    }

    private static byte[] ControllerData()
    {
        using var ms = new MemoryStream();
        using var w = new BinaryWriter(ms);
        void Str(string s)
        {
            byte[] b = Encoding.UTF8.GetBytes(s + "\0");
            w.Write((ushort)b.Length);
            w.Write(b);
        }
        w.Write(0u);          // tamanho (ignorado)
        w.Write(5);           // tipo
        Str("Placa RGB"); Str("Fabricante"); Str("desc"); Str("1.0"); Str("serial"); Str("local");
        w.Write((ushort)1);   // modos
        w.Write(0);           // ativo
        Str("Direct"); w.Write(0); w.Write(0u);
        w.Write(0u); w.Write(0u);           // velocidade mín/máx
        w.Write(0u); w.Write(100u);         // brilho mín/máx (proto 3)
        w.Write(0u); w.Write(0u);           // cores mín/máx
        w.Write(0u);                        // velocidade
        w.Write(50u);                       // brilho (proto 3)
        w.Write(0u); w.Write(0u);           // direção, modo de cor
        w.Write((ushort)0);                 // cores do modo
        w.Write((ushort)1);                 // zonas
        Str("Zona"); w.Write(0); w.Write(0u); w.Write(0u); w.Write(0u);
        w.Write((ushort)0);                 // matriz
        w.Write((ushort)12);                // LEDs
        w.Flush();
        return ms.ToArray();
    }

    [Fact]
    public void ParseControllerData_Sintetico()
    {
        var (name, vendor, leds, active, modeBytes) =
            OpenRgbBackend.ParseControllerData(ControllerData(), proto: 3);
        Assert.Equal("Placa RGB", name);
        Assert.Equal("Fabricante", vendor);
        Assert.Equal(12, leds);
        Assert.Equal(0, active);
        Assert.NotNull(modeBytes);
        Assert.ThrowsAny<Exception>(() =>
            OpenRgbBackend.ParseControllerData(ControllerData()[..10], proto: 3));
    }

    [Fact]
    public void Razer_RegrasPuras()
    {
        Assert.Equal(0x332211, RazerChromaBackend.ToBgr(0x11, 0x22, 0x33));
        Assert.Equal("{\"effect\":\"CHROMA_STATIC\",\"param\":{\"color\":255}}",
            RazerChromaBackend.StaticEffectJson(255));
        Assert.Equal("http://localhost:1234", RazerChromaBackend.ParseSessionUri("{\"uri\":\"http://localhost:1234\"}"));
        Assert.Null(RazerChromaBackend.ParseSessionUri("{\"uri\":42}"));
        Assert.Null(RazerChromaBackend.ParseSessionUri("[]"));
        Assert.Null(RazerChromaBackend.ParseSessionUri("lixo"));
        Assert.Null(RazerChromaBackend.ParseSessionUri(null));
        Assert.Null(RazerChromaBackend.ParseSessionUri("{\"uri\":\"http://example.com:54236/x\"}"));
        Assert.Contains("demorou", RazerChromaBackend.ConnectFailureText(true));
        Assert.Contains("não encontrado", RazerChromaBackend.ConnectFailureText(false));
        string fonte = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "LightBackends.cs"));
        string endSession = fonte[fonte.LastIndexOf("public void EndSession", StringComparison.Ordinal)..];
        Assert.DoesNotContain(".Wait(", endSession);
        Assert.Null(RazerChromaBackend.ParseSessionUri("{\"uri\":\"https://localhost:54236/x\"}"));
        Assert.Null(RazerChromaBackend.ParseSessionUri("{\"uri\":\"http://user@localhost:54236/x\"}"));
        Assert.Equal("http://127.0.0.1:54236/razer/chromasdk/1",
            RazerChromaBackend.ParseSessionUri("{\"uri\":\"http://127.0.0.1:54236/razer/chromasdk/1/\"}"));
        Assert.False(RazerChromaBackend.HeartbeatDue(8000, 0));
        // Geração: encerrar invalida cor/heartbeat da sessão velha.
        var razer = new RazerChromaBackend();
        long antes = razer.CurrentGeneration;
        razer.EndSession();
        Assert.True(razer.CurrentGeneration > antes);
        Assert.Contains("frame.Generation != generation", fonte);
        Assert.True(RazerChromaBackend.HeartbeatDue(8001, 0));
        Assert.False(RazerChromaBackend.HeartbeatDue(0, 1000));
    }

    [Fact]
    public void ErrorText_SucessoEmPortuguesNosDoisBackends()
    {
        // Sucesso continua a frase do diagnóstico da página de
        // integração em português, como todos os outros retornos:
        // "sem erro", nunca "ok" em inglês no meio da frase.
        Assert.Equal("sem erro", new OpenRgbBackend().ErrorText(0));
        Assert.Equal("sem erro", new RazerChromaBackend().ErrorText(0));
        Assert.Contains("OpenRGB", new OpenRgbBackend().ErrorText(1));
        Assert.Contains("Razer Chroma", new RazerChromaBackend().ErrorText(1));
    }

    private static LightDevice Dev(OpenRgbBackend b, string id) =>
        new() { Backend = b, Id = id, LedX = new[] { 0.0 } };

    // Teto folgado de propósito: no CI de push de 2026-12-16 o
    // Task.Run do Release não ganhou thread em 5 s sob a carga do
    // runner e o teste caiu sem defeito do produto. Quem prova é a
    // condição observada, não o relógio.
    private static bool WaitFor(Func<bool> condition, int ms = 30_000)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        while (sw.ElapsedMilliseconds < ms)
        {
            if (condition()) return true;
            Thread.Sleep(5);
        }
        return condition();
    }

    [Fact]
    public void OpenRgb_SendNaoBloqueiaECoalesceUltimoQuadro()
    {
        var written = new System.Collections.Concurrent.ConcurrentQueue<byte>();
        using var firstEntered = new ManualResetEventSlim();
        using var releaseFirst = new ManualResetEventSlim();
        int calls = 0;
        var backend = new OpenRgbBackend((dev, type, payload) =>
        {
            if (Interlocked.Increment(ref calls) == 1)
            {
                firstEntered.Set();
                releaseFirst.Wait(TimeSpan.FromSeconds(60));
            }
            written.Enqueue(payload[6]); // R do primeiro LED
        });
        backend.RegisterDevice("0:Teste", 0);
        var d = Dev(backend, "0:Teste");
        Assert.Equal(0, backend.Send(d, new (byte, byte, byte)[] { (1, 0, 0) }));
        Assert.True(firstEntered.Wait(TimeSpan.FromSeconds(30)));
        // Escrita travada no worker: Send volta na hora e o quadro do
        // meio é sobrescrito pelo último (coalescência).
        Assert.Equal(0, backend.Send(d, new (byte, byte, byte)[] { (2, 0, 0) }));
        Assert.Equal(0, backend.Send(d, new (byte, byte, byte)[] { (3, 0, 0) }));
        releaseFirst.Set();
        Assert.True(WaitFor(() => written.Count >= 2));
        Assert.Equal(new byte[] { 1, 3 }, written.ToArray());
    }

    [Fact]
    public void OpenRgb_ReleaseDescartaPendenteENaoRepinta()
    {
        var types = new System.Collections.Concurrent.ConcurrentQueue<uint>();
        using var firstEntered = new ManualResetEventSlim();
        using var releaseFirst = new ManualResetEventSlim();
        int calls = 0;
        var backend = new OpenRgbBackend((dev, type, payload) =>
        {
            if (Interlocked.Increment(ref calls) == 1)
            {
                firstEntered.Set();
                releaseFirst.Wait(TimeSpan.FromSeconds(60));
            }
            types.Enqueue(type);
        });
        backend.RegisterDevice("0:Teste", 0, activeMode: 0, modeBytes: new byte[] { 9 });
        var d = Dev(backend, "0:Teste");
        Assert.Equal(0, backend.Send(d, new (byte, byte, byte)[] { (1, 0, 0) }));
        Assert.True(firstEntered.Wait(TimeSpan.FromSeconds(30)));
        Assert.Equal(0, backend.Send(d, new (byte, byte, byte)[] { (2, 0, 0) }));
        // Release em outra thread: espera o quadro em voo (gate),
        // restaura o modo e o pendente é descartado pela geração.
        // Só libera o quadro em voo depois que a invalidação aconteceu
        // (senão o worker escreve o pendente antes do Release rodar).
        long generation = backend.CurrentGeneration;
        var releasing = Task.Run(() => backend.Release(d));
        Assert.True(WaitFor(() => backend.CurrentGeneration != generation));
        releaseFirst.Set();
        Assert.True(WaitFor(() => releasing.IsCompleted));
        Thread.Sleep(100);
        Assert.Equal(new uint[] { 1050, 1101 }, types.ToArray());
    }

    [Fact]
    public void OpenRgb_ErroNoWorkerNaoMataAFila()
    {
        int calls = 0;
        using var secondWritten = new ManualResetEventSlim();
        var backend = new OpenRgbBackend((dev, type, payload) =>
        {
            if (Interlocked.Increment(ref calls) == 1)
                throw new IOException("servidor caiu");
            secondWritten.Set();
        });
        backend.RegisterDevice("0:Teste", 0);
        var d = Dev(backend, "0:Teste");
        Assert.Equal(0, backend.Send(d, new (byte, byte, byte)[] { (1, 0, 0) }));
        Assert.True(WaitFor(() => backend.SendErrors == 1));
        Assert.Equal(0, backend.Send(d, new (byte, byte, byte)[] { (2, 0, 0) }));
        Assert.True(secondWritten.Wait(TimeSpan.FromSeconds(30)));
    }

    [Fact]
    public void OpenRgb_SemConexaoOuDesconhecidoRetorna1()
    {
        var backend = new OpenRgbBackend();
        var d = Dev(backend, "0:Nada");
        Assert.Equal(1, backend.Send(d, new (byte, byte, byte)[] { (1, 0, 0) }));
        var comCostura = new OpenRgbBackend((dev, type, payload) => { });
        var desconhecido = Dev(comCostura, "9:Nada");
        Assert.Equal(1, comCostura.Send(desconhecido,
            new (byte, byte, byte)[] { (1, 0, 0) }));
        // Quadro vazio preserva o comportamento: aceito, payload mínimo.
        comCostura.RegisterDevice("0:Teste", 0);
        Assert.Equal(0, comCostura.Send(Dev(comCostura, "0:Teste"),
            ReadOnlySpan<(byte, byte, byte)>.Empty));
    }

    [Fact]
    public void OpenRgb_ShutdownLimpaRegistroEDesconhecidoNaoLanca()
    {
        var backend = new OpenRgbBackend((dev, type, payload) => { });
        backend.RegisterDevice("0:Teste", 0, activeMode: 0,
            modeBytes: new byte[] { 9 });
        var d = Dev(backend, "0:Teste");
        Assert.Equal(0, backend.Send(d, new (byte, byte, byte)[] { (1, 0, 0) }));
        backend.Shutdown();
        // Id da sessão anterior não envia nem libera depois do shutdown.
        Assert.Equal(1, backend.Send(d, new (byte, byte, byte)[] { (1, 0, 0) }));
        Assert.Equal(1, backend.Acquire(d, exclusive: false));
        backend.Release(d); // sem lançar
        backend.Shutdown(); // idempotente
    }

    [Fact]
    public void OpenRgb_RegistroEnvioEshutdownConcorrentesSemExcecao()
    {
        var backend = new OpenRgbBackend((dev, type, payload) => { });
        var d = Dev(backend, "0:Teste");
        Parallel.For(0, 200, i =>
        {
            backend.RegisterDevice("0:Teste", 0);
            backend.Send(d, new (byte, byte, byte)[] { (1, 0, 0) });
            backend.Acquire(d, exclusive: false);
            if (i % 10 == 0) backend.Shutdown();
        });
    }

    private static LightDevice CorsairDev(CorsairBackend b) =>
        new() { Backend = b, Id = "cue1", LedX = new[] { 0.0 },
                Native = new CorsairDevice { Id = "cue1" } };

    [Fact]
    public void Corsair_SendNaoBloqueiaECoalesceUltimoQuadro()
    {
        var written = new System.Collections.Concurrent.ConcurrentQueue<byte>();
        using var firstEntered = new ManualResetEventSlim();
        using var releaseFirst = new ManualResetEventSlim();
        int calls = 0;
        var backend = new CorsairBackend((dev, colors) =>
        {
            if (Interlocked.Increment(ref calls) == 1)
            {
                firstEntered.Set();
                releaseFirst.Wait(TimeSpan.FromSeconds(60));
            }
            written.Enqueue(colors[0].R);
            return 0;
        });
        var d = CorsairDev(backend);
        Assert.Equal(0, backend.Send(d, new (byte, byte, byte)[] { (1, 0, 0) }));
        Assert.True(firstEntered.Wait(TimeSpan.FromSeconds(30)));
        // SDK travado no worker: Send volta na hora e o quadro do meio
        // é sobrescrito pelo último (coalescência).
        Assert.Equal(0, backend.Send(d, new (byte, byte, byte)[] { (2, 0, 0) }));
        Assert.Equal(0, backend.Send(d, new (byte, byte, byte)[] { (3, 0, 0) }));
        releaseFirst.Set();
        Assert.True(WaitFor(() => written.Count >= 2));
        Assert.Equal(new byte[] { 1, 3 }, written.ToArray());
    }

    [Fact]
    public void Corsair_ReleaseDescartaPendenteENaoRepinta()
    {
        var events = new System.Collections.Concurrent.ConcurrentQueue<string>();
        using var firstEntered = new ManualResetEventSlim();
        using var releaseFirst = new ManualResetEventSlim();
        int calls = 0;
        var backend = new CorsairBackend(
            (dev, colors) =>
            {
                if (Interlocked.Increment(ref calls) == 1)
                {
                    firstEntered.Set();
                    releaseFirst.Wait(TimeSpan.FromSeconds(60));
                }
                events.Enqueue("cor" + colors[0].R);
                return 0;
            },
            releaseOverride: dev => { events.Enqueue("release"); return 0; });
        var d = CorsairDev(backend);
        Assert.Equal(0, backend.Send(d, new (byte, byte, byte)[] { (1, 0, 0) }));
        Assert.True(firstEntered.Wait(TimeSpan.FromSeconds(30)));
        Assert.Equal(0, backend.Send(d, new (byte, byte, byte)[] { (2, 0, 0) }));
        long generation = backend.CurrentGeneration;
        var releasing = Task.Run(() => backend.Release(d));
        Assert.True(WaitFor(() => backend.CurrentGeneration != generation));
        releaseFirst.Set();
        Assert.True(WaitFor(() => releasing.IsCompleted));
        Thread.Sleep(100);
        Assert.Equal(new[] { "cor1", "release" }, events.ToArray());
        // Sem dispositivo nativo, nada é enfileirado nem chamado.
        var semNative = new LightDevice { Backend = backend, Id = "x" };
        Assert.Equal(1, backend.Send(semNative, new (byte, byte, byte)[] { (9, 0, 0) }));
        Assert.Equal(1, backend.Acquire(semNative, exclusive: false));
    }

    [Fact]
    public void Corsair_ErroNoWorkerNaoMataAFila()
    {
        int calls = 0;
        using var secondWritten = new ManualResetEventSlim();
        var backend = new CorsairBackend((dev, colors) =>
        {
            if (Interlocked.Increment(ref calls) == 1) return 1;
            secondWritten.Set();
            return 0;
        });
        var d = CorsairDev(backend);
        Assert.Equal(0, backend.Send(d, new (byte, byte, byte)[] { (1, 0, 0) }));
        Assert.True(WaitFor(() => backend.SendErrors == 1));
        Assert.Equal(0, backend.Send(d, new (byte, byte, byte)[] { (2, 0, 0) }));
        Assert.True(secondWritten.Wait(TimeSpan.FromSeconds(30)));
    }

    [Fact]
    public void OpenRgb_PrazoTotalDaConversa()
    {
        long now = System.Diagnostics.Stopwatch.GetTimestamp();
        long freq = System.Diagnostics.Stopwatch.Frequency;
        Assert.Equal(3000, OpenRgbBackend.RemainingMs(0, now));
        Assert.Equal(3000, OpenRgbBackend.RemainingMs(now + 15 * freq, now));
        int almost = OpenRgbBackend.RemainingMs(now + freq / 2, now);
        Assert.InRange(almost, 1, 500);
        Assert.Equal(0, OpenRgbBackend.RemainingMs(now - freq, now));
    }
}

/// <summary>
/// MF-LIGHTBACKENDS-OBSERVACAO: o worker de envio de cada backend roda em
/// Task.Run solto; uma falha FORA do try interno de cada quadro (montar a
/// lista de pendentes, por exemplo) nao pode morrer em silencio — o try
/// externo de cada Drain precisa de catch com registro no log.
/// </summary>
public sealed class LightBackendsObservacaoGuardTests
{
    private static string FonteLightBackends() =>
        File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "LightBackends.cs"))
            .Replace("\r\n", "\n");

    [Fact]
    public void WorkerIcueRegistraFalhaForaDoQuadro()
    {
        Assert.Contains(
            "Falha no worker de envio de cores ao iCUE.",
            FonteLightBackends());
    }

    [Fact]
    public void WorkerOpenRgbRegistraFalhaForaDoQuadro()
    {
        Assert.Contains(
            "Falha no worker de envio de cores ao OpenRGB.",
            FonteLightBackends());
    }

    [Fact]
    public void WorkerRazerRegistraFalhaForaDoQuadro()
    {
        Assert.Contains(
            "Falha no worker de envio de cores ao Razer Chroma.",
            FonteLightBackends());
    }
}
