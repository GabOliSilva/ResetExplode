using System.Diagnostics;
using System.Globalization;

namespace ResetExplode;

/// <summary>
/// MF-LEVEZA-MEDIDOR-LOCAL (E2-02): medidor local do consumo do
/// proprio programa — CPU e memoria do processo atual, amostrados
/// com intervalo minimo e guardados num anel com teto, para o pacote
/// de diagnostico mostrar numero em vez de adjetivo. Sem tela nova,
/// sem rede, sem envio: quem le e a pessoa, no arquivo que ela salva.
/// O observador nao pode custar mais que o orcamento que mede:
/// amostragem no maximo a cada <see cref="MinSampleInterval"/> e
/// no maximo <see cref="MaxSamples"/> amostras vivas.
/// A idade da leitura de sensores ficou fora desta frente: nao ha
/// carimbo global da ultima leitura exposto fora do SensorMonitor,
/// e criar um mexeria no coracao da coleta — frente propria.
/// </summary>
internal static class SelfConsumption
{
    /// <summary>Intervalo minimo entre amostras.</summary>
    internal static readonly TimeSpan MinSampleInterval =
        TimeSpan.FromSeconds(30);

    /// <summary>Teto de amostras vivas no anel (1 h na cadencia
    /// minima). Amostra nova alem do teto descarta a mais antiga.</summary>
    internal const int MaxSamples = 120;

    /// <summary>Uma amostra do processo: instante, CPU do processo
    /// em % da maquina inteira (nulo na primeira amostra ou quando
    /// a janela de tempo nao permite calcular), memoria privada e
    /// conjunto de trabalho, em bytes.</summary>
    internal sealed record Sample(
        DateTimeOffset At, double? CpuPercent,
        long PrivateBytes, long WorkingSetBytes);

    /// <summary>Hora de amostrar? Sem amostra anterior, sim; com
    /// relogio regressivo, nao; antes do intervalo minimo, nao.</summary>
    internal static bool ShouldSample(
        DateTimeOffset? lastAt, DateTimeOffset now) =>
        lastAt is not { } last || now >= last &&
            now - last >= MinSampleInterval;

    /// <summary>
    /// CPU do processo entre duas medicoes do tempo total de CPU:
    /// delta de CPU / (delta de relogio x nucleos), em %, travado
    /// em 0..100. Janela vazia/regressiva, delta negativo, nucleos
    /// invalidos ou valor nao finito devolvem nulo (sem leitura),
    /// nunca numero inventado.
    /// </summary>
    internal static double? CpuPercent(
        TimeSpan previousCpu, DateTimeOffset previousAt,
        TimeSpan currentCpu, DateTimeOffset currentAt,
        int processorCount)
    {
        if (processorCount <= 0) return null;
        TimeSpan wall = currentAt - previousAt;
        if (wall <= TimeSpan.Zero) return null;
        TimeSpan cpu = currentCpu - previousCpu;
        if (cpu < TimeSpan.Zero) return null;
        double pct = cpu.TotalMilliseconds /
            (wall.TotalMilliseconds * processorCount) * 100.0;
        if (!double.IsFinite(pct)) return null;
        return Math.Clamp(pct, 0.0, 100.0);
    }

    /// <summary>Acrescenta a amostra ao anel respeitando o teto:
    /// devolve lista nova com no maximo <see cref="MaxSamples"/>
    /// itens, descartando os mais antigos. Amostra com instante
    /// regressivo em relacao a ultima e recusada (anel intacto).</summary>
    internal static IReadOnlyList<Sample> Append(
        IReadOnlyList<Sample> ring, Sample sample)
    {
        if (ring.Count > 0 && sample.At < ring[^1].At) return ring;
        var next = new List<Sample>(ring) { sample };
        while (next.Count > MaxSamples)
            next.RemoveAt(0);
        return next;
    }

    private static string Mb(long bytes) =>
        string.Create(CultureInfo.InvariantCulture,
            $"{bytes / 1048576.0:0.0} MB");

    /// <summary>
    /// Linhas da secao do pacote de diagnostico. Sem amostra, a
    /// linha diz que ainda nao ha — nada inventado. Com amostras:
    /// CPU da ultima (ou "ainda sem leitura" quando a primeira nao
    /// tem janela), memoria privada atual e maior da sessao, e a
    /// janela coberta (contagem e duracao).
    /// </summary>
    internal static IReadOnlyList<string> SummaryLines(
        IReadOnlyList<Sample> samples)
    {
        if (samples.Count == 0)
            return new[]
            {
                "- Ainda sem amostras nesta sessão (a primeira sai " +
                "ao montar o pacote; a próxima, após 30 s).",
            };
        Sample last = samples[^1];
        long maxPrivate = samples.Max(s => s.PrivateBytes);
        string cpu = last.CpuPercent is double c
            ? string.Create(CultureInfo.InvariantCulture, $"{c:0.0} %")
            : "ainda sem leitura (primeira amostra da sessão)";
        TimeSpan window = last.At - samples[0].At;
        string janela = samples.Count == 1
            ? "1 amostra nesta sessão"
            : string.Create(CultureInfo.InvariantCulture,
                $"{samples.Count} amostras em {window.TotalMinutes:0} min desta sessão");
        return new[]
        {
            "- CPU do programa: " + cpu,
            "- Memória privada: " + Mb(last.PrivateBytes) +
                " (maior da sessão: " + Mb(maxPrivate) + ")",
            "- Conjunto de trabalho: " + Mb(last.WorkingSetBytes),
            "- Amostragem: " + janela + ".",
        };
    }
}

/// <summary>
/// Captura viva do <see cref="SelfConsumption"/>: le o processo
/// atual no maximo na cadencia minima e mantem o anel em memoria.
/// Falha de leitura devolve as linhas do que ja ha (ou a linha de
/// ausencia) — montar o pacote nunca quebra por causa do medidor.
/// </summary>
internal static class SelfMeter
{
    private static readonly object Gate = new();
    private static IReadOnlyList<SelfConsumption.Sample> _ring =
        Array.Empty<SelfConsumption.Sample>();
    private static TimeSpan _lastCpu;
    private static DateTimeOffset _lastAt;
    private static bool _hasLast;

    internal static IReadOnlyList<string> SnapshotLines()
    {
        lock (Gate)
        {
            try
            {
                DateTimeOffset now = DateTimeOffset.Now;
                DateTimeOffset? lastAt = _hasLast ? _lastAt : null;
                if (SelfConsumption.ShouldSample(lastAt, now))
                {
                    using var proc = Process.GetCurrentProcess();
                    TimeSpan cpu = proc.TotalProcessorTime;
                    double? pct = _hasLast
                        ? SelfConsumption.CpuPercent(
                            _lastCpu, _lastAt, cpu, now,
                            Environment.ProcessorCount)
                        : null;
                    var sample = new SelfConsumption.Sample(
                        now, pct, proc.PrivateMemorySize64,
                        proc.WorkingSet64);
                    _ring = SelfConsumption.Append(_ring, sample);
                    _lastCpu = cpu;
                    _lastAt = now;
                    _hasLast = true;
                }
            }
            catch (Exception ex)
            {
                AppLog.Warn("diagnostico",
                    "Falha ao amostrar o consumo do próprio programa.", ex);
            }
            return SelfConsumption.SummaryLines(_ring);
        }
    }
}
