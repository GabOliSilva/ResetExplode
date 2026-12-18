using System.Globalization;

namespace ResetExplode;

/// <summary>
/// Apresentação pura dos benchmarks de jogo (GPU, simulação e memória):
/// subtítulos, linhas de resultado e resumos do histórico. Sem UI.
/// </summary>
internal static class BenchResultPresentation
{
    /// <summary>Número exibível: finito e não negativo, senão "—".</summary>
    private static string Num(double value, string format, CultureInfo culture) =>
        double.IsFinite(value) && value >= 0 ? value.ToString(format, culture) : "—";

    /// <summary>Nota/FPS/1% low: zero é sem leitura, não medição.</summary>
    private static string Pos(double value, string format, CultureInfo culture) =>
        FiniteText.Positive(value, format, culture);

    /// <summary>Progresso saneado 0–1 (não finito vira 0).</summary>
    private static double SafeProgress(double progress) =>
        double.IsFinite(progress) ? Math.Clamp(progress, 0, 1) : 0;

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
        double.IsFinite(fps) && fps > 0 ? fps.ToString("0", culture) : "—";

    /// <summary>Status enquanto a cena de GPU roda.</summary>
    internal static string GpuRunning(int width, int height, double progress, CultureInfo culture) =>
        $"Rodando · {width}x{height} · {SafeProgress(progress).ToString("P0", culture)}";

    /// <summary>Status quando a cena de GPU não produz resultado.</summary>
    internal static string FailureText(bool cancelled, string? error) =>
        cancelled ? "Cancelado" : $"Falhou: {error}";

    /// <summary>Linhas do resultado da cena de GPU.</summary>
    internal static List<KeyValuePair<string, string>> GpuRows(GpuGameResult r, CultureInfo culture) => new()
    {
        new("Nota", $"{Pos(r.Score, "N0", culture)} pts"),
        new("FPS médio", Pos(r.AvgFps, "0.0", culture)),
        new("Mínimos (1% low)", Pos(r.Low1Fps, "0.0", culture)),
        new("Resolução", $"{r.Width}x{r.Height}"),
        new("Quadros", Num(r.Frames, "N0", culture)),
    };

    /// <summary>Resumo da cena de GPU para o histórico.</summary>
    /// <summary>Chave do histórico da cena de jogo: comparável só na
    /// mesma resolução (4K depois de 1080p não é regressão).</summary>
    internal static string GpuHistoryKey(GpuGameResult r) => $"gpu:{r.Height}";

    internal static string GpuSummary(GpuGameResult r, CultureInfo culture) =>
        $"{Pos(r.Score, "N0", culture)} pts · {Pos(r.AvgFps, "0", culture)} FPS · {r.Height}p";

    /// <summary>Status de conclusão da simulação.</summary>
    internal static string SimCompleted(GameSimResult r, CultureInfo culture) =>
        $"Concluído · {Num(r.Frames, "N0", culture)} quadros em {Num(r.Seconds, "0", culture)} s";

    /// <summary>Linhas do resultado da simulação.</summary>
    internal static List<KeyValuePair<string, string>> SimRows(
        GameSimResult r, int entities, CultureInfo culture) => new()
    {
        new("FPS médio (nota)", Pos(r.AvgFps, "0", culture)),
        new("Mínimos (1% low)", Pos(r.Low1Fps, "0", culture)),
        new("Tarefa principal", $"{Num(r.MainThreadMs, "0.00", culture)} ms/quadro"),
        new("Física + IA (paralelo)", $"{Num(r.ParallelMs, "0.00", culture)} ms/quadro"),
        new("Unidades", Num(entities, "N0", culture)),
    };

    /// <summary>Resumo da simulação para o histórico.</summary>
    internal static string SimSummary(GameSimResult r, CultureInfo culture) =>
        $"{Pos(r.AvgFps, "0", culture)} FPS · mínimos {Pos(r.Low1Fps, "0", culture)}";

    /// <summary>Linha de latência da RAM.</summary>
    internal static (string Label, string Value, string Hint) MemLatencyRow(
        double latencyNs, CultureInfo culture) =>
        ("Latência da RAM", $"{Num(latencyNs, "0.0", culture)} ns",
         "Acesso aleatório. Menor é melhor; pesa muito em jogos competitivos.");

    /// <summary>Linhas de banda da RAM.</summary>
    internal static List<(string Label, string Value, string Hint)> MemBandwidthRows(
        double read, double copy, CultureInfo culture) => new()
    {
        ("Banda de leitura da RAM", $"{Num(read, "0.0", culture)} GB/s",
            "Todas as tarefas lendo em sequência."),
        ("Banda de cópia da RAM", $"{Num(copy, "0.0", culture)} GB/s", "Leitura + escrita."),
    };

    /// <summary>Linhas de carregamento (disco/assets/mapa).</summary>
    internal static List<(string Label, string Value, string Hint)> MemLoadingRows(
        LoadResult load, CultureInfo culture) => new()
    {
        ($"SSD {load.Drive} · leitura sequencial",
            $"{Num(load.SeqReadMBs, "N0", culture)} MB/s", "Pacote de 512 MB, sem cache do Windows."),
        ("Assets pequenos", $"{Num(load.FilesPerSec, "N0", culture)} arq/s",
            $"Mil arquivos de 64 KB com 8 tarefas ({Num(load.SmallFilesMBs, "N0", culture)} MB/s), como engines modernas."),
        ("Carregamento do mapa", $"{Num(load.MapLoadSeconds, "0.00", culture)} s",
            "Pacote + assets: quanto menor, mais rápido o jogo carrega."),
    };

    /// <summary>Progresso da etapa de carregamento dentro do teste de memória.</summary>
    internal static double LoadingFraction(double fraction) =>
        0.35 + SafeProgress(fraction) * 0.6;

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
        $"{Num(latencyNs, "0", culture)} ns · {Num(readBandwidth, "0", culture)} GB/s · " +
        $"mapa {Num(mapLoadSeconds, "0.00", culture)} s";
}

