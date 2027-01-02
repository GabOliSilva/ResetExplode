using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Text.Json;
using LibreHardwareMonitor.Hardware;

namespace ResetExplode;

/// <summary>
/// Transporte dos lotes de sensores pelo pipe nomeado (serviço de
/// sensores, fatias 2 e 3A — desenho em servico-sensores/MAPA.md
/// §2.1): quem lê os sensores é o serviço leitor (SYSTEM), que
/// hospeda o pipe pelo <see cref="SensorPipePublisher"/>; o app só
/// CONSOME, pelo <see cref="SensorPipeClient"/>. O canal é
/// somente-leitura de leituras por desenho: nenhuma API de comando
/// ou controle mora aqui — publicar é escrever o payload de
/// <see cref="SensorPipeCodec.Serialize"/> numa conexão e fechar.
///
/// Protocolo v1: serialização em texto JSON (System.Text.Json, do
/// próprio framework — nenhum pacote novo) dos registros existentes
/// SensorReading/SensorGroupReading/SensorBatch; enquadramento de
/// uma conexão = um lote (o consumidor lê até o fim da conexão).
/// A versão mora no nome do pipe: app e serviço de versões
/// diferentes nem se encontram, e a ausência de lote cai para a
/// fonte Local pela regra da fatia 1 (SensorServiceRules).
/// </summary>
internal static class SensorPipeCodec
{
    /// <summary>Nome oficial do pipe da v1 do protocolo.</summary>
    public const string PipeName = "ResetExplode.Sensors.v1";

    // Espelhos de fio dos registros do lote, só para o JSON: os
    // registros de verdade (SensorBatch/SensorReading/
    // SensorGroupReading) são imutáveis e de construtor posicional,
    // feitos para a coleta local — quem amarra o formato do fio são
    // estes espelhos simples, e o codec traduz nos dois sentidos.
    private sealed class BatchData
    {
        public long Sequence { get; set; }
        public long CollectedAtTimestamp { get; set; }
        public List<ReadingData> Readings { get; set; } = new();
        public List<GroupData> Groups { get; set; } = new();
    }

    private sealed class ReadingData
    {
        public string Id { get; set; } = "";
        public string Hardware { get; set; } = "";
        public string Category { get; set; } = "";
        public string Name { get; set; } = "";
        public SensorType Type { get; set; }
        public HardwareType HardwareType { get; set; }
        public float? Value { get; set; }
        public float? Min { get; set; }
        public float? Max { get; set; }
    }

    private sealed class GroupData
    {
        public string Hardware { get; set; } = "";
        public List<float?> Values { get; set; } = new();
    }

    /// <summary>Serializa o lote para o payload da conexão.</summary>
    public static string Serialize(SensorBatch batch) =>
        JsonSerializer.Serialize(new BatchData
        {
            Sequence = batch.Sequence,
            CollectedAtTimestamp = batch.CollectedAtTimestamp,
            Readings = batch.Readings.Select(r => new ReadingData
            {
                Id = r.Id,
                Hardware = r.Hardware,
                Category = r.Category,
                Name = r.Name,
                Type = r.Type,
                HardwareType = r.HardwareType,
                Value = r.Value,
                Min = r.Min,
                Max = r.Max,
            }).ToList(),
            Groups = batch.Groups.Select(g => new GroupData
            {
                Hardware = g.Hardware,
                Values = g.Values.ToList(),
            }).ToList(),
        });

    /// <summary>
    /// Desserializa o payload de uma conexão. Payload nulo, vazio ou
    /// inválido ⇒ false + null, sem exceção e sem lote fabricado: é o
    /// "sem lote" que alimenta o DecideSource da fatia 1.
    ///
    /// Normalização aplicada aqui (risco 3 do MAPA): leitura de CPU
    /// (HardwareType.Cpu) de Temperature ou Power com Value que não
    /// passa na régua "> 0" de SensorRow.CleanValue/SensorMonitor.
    /// CpuPower chega como AUSÊNCIA (Value null) — sem acesso ao
    /// dispositivo PawnIO, a LHM devolve 0 em silêncio, e zero de CPU
    /// não é leitura. A régua é escopada à CPU: o zero legítimo de
    /// outro sensor (ex.: ventoinha parada) atravessa intacto, e lote
    /// sem CPU não ganha CPU fabricada.
    /// </summary>
    public static bool TryDeserialize(string? payload, out SensorBatch? batch)
    {
        batch = null;
        if (string.IsNullOrWhiteSpace(payload)) return false;
        try
        {
            BatchData? dados = JsonSerializer.Deserialize<BatchData>(payload);
            if (dados is null) return false;
            batch = new SensorBatch(
                dados.Sequence,
                dados.CollectedAtTimestamp,
                (dados.Readings ?? new List<ReadingData>()).Select(r =>
                    new SensorReading(
                        r.Id, r.Hardware, r.Category, r.Name,
                        r.Type, r.HardwareType,
                        r.HardwareType == HardwareType.Cpu
                        && (r.Type == SensorType.Temperature || r.Type == SensorType.Power)
                        && r.Value is { } v && !(v > 0)
                            ? null
                            : r.Value,
                        r.Min, r.Max)),
                (dados.Groups ?? new List<GroupData>()).Select(g =>
                    new SensorGroupReading(
                        g.Hardware,
                        (g.Values ?? new List<float?>()).ToArray())));
            return true;
        }
        catch (Exception)
        {
            batch = null;
            return false;
        }
    }
}

/// <summary>
/// Consumidor do pipe de sensores: lê o lote mais recente publicado
/// pelo serviço leitor. Uma leitura por chamada (abre o stream, lê
/// até o fim da conexão, fecha) — por isso não é IDisposable.
/// Nunca lança por pipe ausente, mudo ou com payload inválido:
/// devolve null ("sem lote") dentro do prazo, e é esse null que faz
/// o DecideSource da fatia 1 cair para a fonte Local.
/// </summary>
internal sealed class SensorPipeClient
{
    private readonly string _pipeName;

    /// <summary>Cliente do pipe oficial (SensorPipeCodec.PipeName).</summary>
    public SensorPipeClient() : this(SensorPipeCodec.PipeName) { }

    /// <summary>Cliente de um pipe específico (testes).</summary>
    public SensorPipeClient(string pipeName) => _pipeName = pipeName;

    /// <summary>
    /// Tenta ler o lote mais recente dentro do prazo. Pipe ausente
    /// (serviço parado/ausente), pipe mudo (conecta e nunca publica)
    /// ou payload inválido ⇒ null, sem exceção. O prazo cobre a
    /// conexão E a leitura: estourado o prazo, a leitura é
    /// abandonada e o resultado é "sem lote".
    /// </summary>
    public SensorBatch? TryReadLatest(TimeSpan timeout)
    {
        if (timeout < TimeSpan.Zero) timeout = TimeSpan.Zero;
        try
        {
            using var prazo = new CancellationTokenSource(timeout);
            using var client = new NamedPipeClientStream(
                ".", _pipeName, PipeDirection.In, PipeOptions.Asynchronous);
            client.ConnectAsync(prazo.Token).GetAwaiter().GetResult();
            using var memoria = new MemoryStream();
            var buffer = new byte[8192];
            int lidos;
            while ((lidos = client.ReadAsync(buffer, 0, buffer.Length, prazo.Token)
                       .GetAwaiter().GetResult()) > 0)
                memoria.Write(buffer, 0, lidos);
            string payload = Encoding.UTF8.GetString(memoria.ToArray());
            return SensorPipeCodec.TryDeserialize(payload, out SensorBatch? lote)
                ? lote
                : null;
        }
        catch (Exception)
        {
            return null;
        }
    }
}

/// <summary>
/// Publicador do pipe de sensores (fatia 3A): o lado SERVIDOR do
/// transporte, quem hospeda o pipe e publica os lotes que o
/// SensorPipeClient consome. Mora no serviço leitor; aqui é só o
/// mecanismo, testado em processo contra o cliente real.
///
/// Publicar é OFERTA, não empurrão: Publish só registra o lote como
/// o mais recente e devolve na hora — nunca bloqueia nem lança por
/// falta de cliente. Start hospeda em segundo plano; cada conexão
/// recebe exatamente os bytes de SensorPipeCodec.Serialize(lote
/// mais recente) e fecha ("uma conexão = um lote", o enquadramento
/// da fatia 2). Cliente que desconecta não derruba o publicador.
/// Stop para de hospedar; depois dele, o cliente devolve null — o
/// "sem lote" que alimenta o DecideSource da fatia 1. Como o
/// cliente, não é IDisposable: Stop é o mecanismo de parada.
///
/// Superfície declarada exata { Start, Publish, Stop }: nenhum
/// canal de comando de volta — pelo pipe só saem leituras.
/// </summary>
internal sealed class SensorPipePublisher
{
    private readonly string _pipeName;
    private readonly object _gate = new();
    private SensorBatch? _latest;
    private Hosting? _hosting;

    /// <summary>Publicador do pipe oficial (SensorPipeCodec.PipeName).</summary>
    public SensorPipePublisher() : this(SensorPipeCodec.PipeName) { }

    /// <summary>Publicador de um pipe específico (testes).</summary>
    public SensorPipePublisher(string pipeName) => _pipeName = pipeName;

    /// <summary>
    /// Começa a hospedar o pipe em segundo plano. Com a hospedagem
    /// já ativa, chamar de novo não faz nada.
    /// </summary>
    public void Start()
    {
        lock (_gate)
        {
            if (_hosting is not null) return;
            var hosting = new Hosting(this);
            _hosting = hosting;
            hosting.Begin();
        }
    }

    /// <summary>
    /// Registra o lote como a oferta mais recente para quem
    /// conectar. Devolve na hora: nunca bloqueia nem lança por
    /// falta de cliente.
    /// </summary>
    public void Publish(SensorBatch batch)
    {
        lock (_gate) { _latest = batch; }
    }

    /// <summary>Para de hospedar o pipe.</summary>
    public void Stop()
    {
        Hosting? hosting;
        lock (_gate)
        {
            hosting = _hosting;
            _hosting = null;
        }
        hosting?.Dispose();
    }

    // A hospedagem mora numa classe aninhada de propósito: o laço
    // do servidor (esperar a conexão, escrever o lote, desconectar)
    // tem os métodos dele aqui dentro, e a superfície declarada do
    // publicador continua exatamente { Start, Publish, Stop } — a
    // mesma régua que a fatia 2 aplicou ao cliente.
    private sealed class Hosting : IDisposable
    {
        private readonly SensorPipePublisher _owner;
        private readonly CancellationTokenSource _cancel = new();
        private NamedPipeServerStream? _server;

        internal Hosting(SensorPipePublisher owner) => _owner = owner;

        internal void Begin() => _ = Task.Run(LoopAsync);

        // Parar = descartar: cancela o laço, derruba o stream (o
        // nome do pipe some junto) e descarta a fonte do
        // cancelamento. O Stop do publicador chama isto uma vez
        // só (ele zera a referência antes), e qualquer exceção do
        // laço ao acordar no meio do descarte é absorvida pelo
        // catch geral dele.
        public void Dispose()
        {
            _cancel.Cancel();
            try { _server?.Dispose(); }
            catch (Exception) { /* parar é melhor-esforço */ }
            _cancel.Dispose();
        }

        private async Task LoopAsync()
        {
            try
            {
                // Uma instância só, reusada via Disconnect: o nome
                // do pipe existe sem janela entre uma conexão e a
                // próxima, e cada conexão entrega um lote e fecha.
                using var server = new NamedPipeServerStream(
                    _owner._pipeName, PipeDirection.Out,
                    1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
                _server = server;
                while (!_cancel.IsCancellationRequested)
                {
                    await server.WaitForConnectionAsync(_cancel.Token);
                    // Stop pode ter chegado junto da conexão: sem
                    // esta conferência, um lote sairia depois da
                    // parada.
                    if (_cancel.IsCancellationRequested) break;
                    try
                    {
                        SensorBatch? lote;
                        lock (_owner._gate) { lote = _owner._latest; }
                        if (lote is not null)
                        {
                            byte[] payload = Encoding.UTF8.GetBytes(
                                SensorPipeCodec.Serialize(lote));
                            await server.WriteAsync(
                                payload.AsMemory(), _cancel.Token);
                            await server.FlushAsync(_cancel.Token);
                            server.WaitForPipeDrain();
                        }
                    }
                    catch (Exception)
                    {
                        // Cliente que desconecta no meio não derruba
                        // o publicador: desconecta e segue o laço.
                    }
                    finally
                    {
                        try { server.Disconnect(); }
                        catch (Exception) { /* conexão já encerrada */ }
                    }
                }
            }
            catch (Exception)
            {
                // Stop (cancelamento/dispose) ou pipe indisponível:
                // a hospedagem termina em silêncio — quem consome
                // recebe "sem lote" e cai para a fonte Local.
            }
            finally
            {
                _server = null;
            }
        }
    }
}
