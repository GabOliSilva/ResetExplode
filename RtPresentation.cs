using System.Globalization;

namespace ResetExplode;

/// <summary>
/// Apresentação e configuração puras do benchmark de ray tracing.
/// Sem UI: a janela coleta as tags/resultados e atribui os textos.
/// </summary>
internal static class RtPresentation
{
    /// <summary>Configuração do bench a partir das tags da tela.</summary>
    internal sealed record Config(
        string Preset, bool Quick, TimeSpan Warmup, TimeSpan PassDuration, int Passes);

    /// <summary>Preset padrão "alta"; rápido = 5 s/10 s, normal = 20 s/30 s, 3 passadas.</summary>
    internal static Config FromTags(string? presetTag, string? modeTag)
    {
        bool quick = modeTag == "quick";
        return new Config(
            string.IsNullOrEmpty(presetTag) ? "alta" : presetTag,
            quick,
            TimeSpan.FromSeconds(quick ? 5 : 20),
            TimeSpan.FromSeconds(quick ? 10 : 30),
            3);
    }

    /// <summary>FPS atual do timer de progresso (— sem medição).</summary>
    internal static string FpsNow(double fps, CultureInfo culture) =>
        fps > 0 ? fps.ToString("0", culture) : "—";

    /// <summary>Fase atual do timer de progresso (— sem fase).</summary>
    internal static string PhaseText(string? phase) =>
        string.IsNullOrEmpty(phase) ? "—" : phase;

    /// <summary>Status enquanto o bench roda.</summary>
    internal static string RunningStatus(
        int width, int height, string preset, double progress, CultureInfo culture) =>
        $"Rodando · {width}x{height} · {BenchHistoryPresentation.RtPresetName(preset)} · " +
        progress.ToString("P0", culture);

    /// <summary>Status quando o bench não produz resultado.</summary>
    internal static string FailureText(bool cancelled, string? error) =>
        cancelled ? "Cancelado" : $"Falhou: {error}";

    /// <summary>Status de conclusão com adaptador e driver (se conhecido).</summary>
    internal static string CompletedText(string adapter, string? driver) =>
        $"Concluído · {adapter}" + (!string.IsNullOrEmpty(driver) ? $" · driver {driver}" : "");

    /// <summary>Veredito de confiabilidade (variação entre passadas vs 3%).</summary>
    internal static string Verdict(GpuRtResult r, CultureInfo culture) => r.Reliable
        ? $"✔ Resultado confiável: as 3 passadas variaram só {r.VariationPct.ToString("0.0", culture)}%."
        : $"⚠ Variação de {r.VariationPct.ToString("0.0", culture)}% entre as passadas (acima de 3%). Algo atrapalhou: programa em segundo plano, " +
          "temperatura ou limite de energia. Feche outros programas e rode de novo antes de comparar.";

    /// <summary>Linhas da tabela de resultado, incluindo cada passada.</summary>
    internal static List<KeyValuePair<string, string>> Rows(GpuRtResult r, CultureInfo culture)
    {
        var rows = new List<KeyValuePair<string, string>>
        {
            new("Nota", $"{r.Score.ToString("N0", culture)} pts"),
            new("FPS (mediana)", r.MedianFps.ToString("0.0", culture)),
            new("1% low (mediana)", r.MedianLow1.ToString("0.0", culture)),
            new("Variação entre passadas", $"{r.VariationPct.ToString("0.0", culture)}%"),
            new("Raios por segundo (estimado)", $"{r.GigaRaysPerSec.ToString("0.0", culture)} bilhões"),
            new("Preset · resolução",
                $"{BenchHistoryPresentation.RtPresetName(r.Preset)} · {r.Width}x{r.Height}"),
        };
        for (int i = 0; i < r.Passes.Count; i++)
            rows.Add(new($"Passada {i + 1}",
                $"{r.Passes[i].AvgFps.ToString("0.0", culture)} FPS · 1% low {r.Passes[i].Low1Fps.ToString("0.0", culture)}"));
        return rows;
    }

    /// <summary>Chave do histórico: comparável só no mesmo preset e resolução.</summary>
    internal static string HistoryKey(GpuRtResult r) => $"rt:{r.Preset}:{r.Height}";

    /// <summary>Resumo do resultado para o histórico.</summary>
    internal static string HistorySummary(GpuRtResult r, CultureInfo culture) =>
        $"{r.Score.ToString("N0", culture)} pts · {r.MedianFps.ToString("0", culture)} FPS · " +
        $"{BenchHistoryPresentation.RtPresetName(r.Preset)} {r.Height}p" + (r.Reliable ? "" : " · instável");
}
