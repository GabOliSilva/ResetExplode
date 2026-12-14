using System.Globalization;

namespace ResetExplode;

/// <summary>
/// Apresentação pura dos benchmarks de jogo (GPU, simulação e memória):
/// subtítulos, linhas de resultado e resumos do histórico. Sem UI.
/// </summary>
internal static class BenchResultPresentation
{
    /// <summary>Subtítulo da página conforme o teste escolhido.</summary>
    internal static string Subtitle(string? test) => test switch
    {
        "gpu" => "Cena de jogo em Direct3D 11 para medir a placa de vídeo, no estilo 3DMark / Unigine",
        "rt" => "Ray tracing por hardware (DXR 1.1, Direct3D 12): usa os núcleos de RT da placa, com 3 passadas e nota pela mediana",
        "sim" => "Quanto FPS a CPU aguenta numa simulação de jogo com milhares de unidades",
        "mem" => "Latência e banda da RAM e velocidade de carregamento do disco",
        "disk" => "Velocidade de leitura e escrita do disco: sequencial e acessos aleatórios de 4 KB, no estilo CrystalDiskMark",
        _ => "Benchmark de CPU por renderização 3D (path tracing), no mesmo princípio do Cinebench",
    };

    /// <summary>FPS atual (— sem medição).</summary>
    internal static string FpsNow(double fps, CultureInfo culture) =>
        fps > 0 ? fps.ToString("0", culture) : "—";

    /// <summary>Status enquanto a cena de GPU roda.</summary>
    internal static string GpuRunning(int width, int height, double progress, CultureInfo culture) =>
        $"Rodando · {width}x{height} · {progress.ToString("P0", culture)}";

    /// <summary>Status quando a cena de GPU não produz resultado.</summary>
    internal static string FailureText(bool cancelled, string? error) =>
        cancelled ? "Cancelado" : $"Falhou: {error}";

    /// <summary>Linhas do resultado da cena de GPU.</summary>
    internal static List<KeyValuePair<string, string>> GpuRows(GpuGameResult r, CultureInfo culture) => new()
    {
        new("Nota", $"{r.Score.ToString("N0", culture)} pts"),
        new("FPS médio", r.AvgFps.ToString("0.0", culture)),
        new("1% low", r.Low1Fps.ToString("0.0", culture)),
        new("Resolução", $"{r.Width}x{r.Height}"),
        new("Frames", r.Frames.ToString("N0", culture)),
    };

    /// <summary>Resumo da cena de GPU para o histórico.</summary>
    internal static string GpuSummary(GpuGameResult r, CultureInfo culture) =>
        $"{r.Score.ToString("N0", culture)} pts · {r.AvgFps.ToString("0", culture)} FPS · {r.Height}p";

    /// <summary>Status de conclusão da simulação.</summary>
    internal static string SimCompleted(GameSimResult r, CultureInfo culture) =>
        $"Concluído · {r.Frames.ToString("N0", culture)} frames em {r.Seconds.ToString("0", culture)} s";

    /// <summary>Linhas do resultado da simulação.</summary>
    internal static List<KeyValuePair<string, string>> SimRows(
        GameSimResult r, int entities, CultureInfo culture) => new()
    {
        new("FPS médio (nota)", r.AvgFps.ToString("0", culture)),
        new("1% low", r.Low1Fps.ToString("0", culture)),
        new("Thread principal", $"{r.MainThreadMs.ToString("0.00", culture)} ms/frame"),
        new("Física + IA (paralelo)", $"{r.ParallelMs.ToString("0.00", culture)} ms/frame"),
        new("Unidades", entities.ToString("N0", culture)),
    };

    /// <summary>Resumo da simulação para o histórico.</summary>
    internal static string SimSummary(GameSimResult r, CultureInfo culture) =>
        $"{r.AvgFps.ToString("0", culture)} FPS · 1% low {r.Low1Fps.ToString("0", culture)}";

    /// <summary>Linha de latência da RAM.</summary>
    internal static (string Label, string Value, string Hint) MemLatencyRow(
        double latencyNs, CultureInfo culture) =>
        ("Latência da RAM", $"{latencyNs.ToString("0.0", culture)} ns",
         "Acesso aleatório. Menor é melhor; pesa muito em jogos competitivos.");

    /// <summary>Linhas de banda da RAM.</summary>
    internal static List<(string Label, string Value, string Hint)> MemBandwidthRows(
        double read, double copy, CultureInfo culture) => new()
    {
        ("Banda de leitura da RAM", $"{read.ToString("0.0", culture)} GB/s",
            "Todas as threads lendo em sequência."),
        ("Banda de cópia da RAM", $"{copy.ToString("0.0", culture)} GB/s", "Leitura + escrita."),
    };

    /// <summary>Linhas de carregamento (disco/assets/mapa).</summary>
    internal static List<(string Label, string Value, string Hint)> MemLoadingRows(
        LoadResult load, CultureInfo culture) => new()
    {
        ($"SSD {load.Drive} · leitura sequencial",
            $"{load.SeqReadMBs.ToString("N0", culture)} MB/s", "Pacote de 512 MB, sem cache do Windows."),
        ("Assets pequenos", $"{load.FilesPerSec.ToString("N0", culture)} arq/s",
            $"Mil arquivos de 64 KB com 8 threads ({load.SmallFilesMBs.ToString("N0", culture)} MB/s), como engines modernas."),
        ("Carregamento do mapa", $"{load.MapLoadSeconds.ToString("0.00", culture)} s",
            "Pacote + assets: quanto menor, mais rápido o jogo carrega."),
    };

    /// <summary>Progresso da etapa de carregamento dentro do teste de memória.</summary>
    internal static double LoadingFraction(double fraction) => 0.35 + fraction * 0.6;

    /// <summary>
    /// Nota segura para gravar: finita e na mesma faixa que o saneamento
    /// das configurações aceita na leitura (0 a 10 milhões). Score
    /// infinito/NaN em memória fazia todo Save seguinte falhar no JSON.
    /// </summary>
    internal static double SafeScore(double score) =>
        double.IsFinite(score) ? Math.Clamp(score, 0, 10_000_000) : 0;

    /// <summary>
    /// Nota do teste de memória para o histórico: inverso da latência ×
    /// velocidade de carga. Medição degenerada (epsilon) não gera
    /// infinito: o resultado passa por SafeScore.
    /// </summary>
    internal static double MemScore(double latencyNs, double mapLoadSeconds) =>
        SafeScore((latencyNs > 0 ? 1000 / latencyNs : 0) +
                  (mapLoadSeconds > 0 ? 10 / mapLoadSeconds : 0));

    /// <summary>Resumo do teste de memória para o histórico.</summary>
    internal static string MemSummary(
        double latencyNs, double readBandwidth, double mapLoadSeconds, CultureInfo culture) =>
        $"{latencyNs.ToString("0", culture)} ns · {readBandwidth.ToString("0", culture)} GB/s · " +
        $"mapa {mapLoadSeconds.ToString("0.00", culture)} s";
}
