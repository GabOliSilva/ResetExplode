using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Text.Json;
using LibreHardwareMonitor.Hardware;

namespace ResetExplode;

/// <summary>
/// Transporte dos lotes de sensores pelo pipe nomeado (serviço de
/// sensores, fatia 2 — desenho em servico-sensores/MAPA.md §2.1):
/// quem lê é o serviço leitor (SYSTEM); o app só CONSOME. O canal é
/// somente-leitura de leituras por desenho: nenhuma API de comando,
/// controle ou publicação mora aqui — publicar é escrever o payload
/// de <see cref="SensorPipeCodec.Serialize"/> numa conexão e fechar.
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

    /// <summary>Serializa o lote para o payload da conexão.</summary>
    public static string Serialize(SensorBatch batch) =>
        JsonSerializer.Serialize(batch);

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
        SensorBatch? lido;
        try
        {
            lido = JsonSerializer.Deserialize<SensorBatch>(payload);
        }
        catch (Exception)
        {
            return false;
        }
        if (lido is null) return false;
        batch = new SensorBatch(
            lido.Sequence,
            lido.CollectedAtTimestamp,
            lido.Readings.Select(r =>
                r.HardwareType == HardwareType.Cpu
                && (r.Type == SensorType.Temperature || r.Type == SensorType.Power)
                && r.Value is { } v && !(v > 0)
                    ? r with { Value = null }
                    : r),
            lido.Groups);
        return true;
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
