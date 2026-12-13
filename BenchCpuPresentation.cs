using System.Globalization;

namespace ResetExplode;

/// <summary>
/// Apresentação pura do benchmark de CPU (render): progresso/ETA, razão
/// multi÷single, linhas ao vivo e textos de conclusão/histórico.
/// Sem UI: a janela coleta e atribui.
/// </summary>
internal static class BenchCpuPresentation
{
    /// <summary>Fração de blocos concluídos (0 sem total conhecido).</summary>
    internal static double Fraction(int done, int total) =>
        total > 0 ? (double)done / total : 0;

    /// <summary>
    /// Status da passada atual com ETA pela velocidade até agora; o ETA só
    /// aparece depois de 3% para não oscilar.
    /// </summary>
    internal static string StatusText(
        string phase, double fraction, TimeSpan phaseElapsed, CultureInfo culture)
    {
        string eta = fraction >= 0.03
            ? $" · faltam ~{TimeSpan.FromSeconds(phaseElapsed.TotalSeconds * (1 - fraction) / fraction).ToString(@"m\:ss", culture)}"
            : "";
        return $"{phase} · {fraction.ToString("P0", culture)}{eta}";
    }

    /// <summary>Tempo decorrido do bench (mm:ss).</summary>
    internal static string ElapsedText(TimeSpan elapsed, CultureInfo culture) =>
        elapsed.ToString(@"mm\:ss", culture);

    /// <summary>Status de conclusão com a duração total.</summary>
    internal static string CompletedText(TimeSpan total, CultureInfo culture) =>
        $"Concluído em {total.ToString(@"m\:ss", culture)}";

    /// <summary>Nota formatada da passada.</summary>
    internal static string ScoreText(double score, CultureInfo culture) =>
        score.ToString("N0", culture);

    /// <summary>
    /// Razão multi÷single com a referência de SMT; vazia sem as duas notas
    /// ou com single não positivo (não exibe infinito).
    /// </summary>
    internal static string RatioText(
        double? multi, double? single, int threads, int processorCount, CultureInfo culture) =>
        multi is double m && single is double s && s > 0
            ? $"Multi ÷ single: {(m / s).ToString("0.0", culture)}x com {threads} threads " +
              $"({processorCount / 2} núcleos com SMT costumam render 8–12x)."
            : "";

    /// <summary>Valor do evento do painel: multi, senão single, senão vazio.</summary>
    internal static string EventValue(double? multi, double? single, CultureInfo culture) =>
        multi is double m ? $"{m.ToString("N0", culture)} pts"
        : single is double s ? $"{s.ToString("N0", culture)} pts"
        : "";

    /// <summary>Detalhe do histórico do render de CPU.</summary>
    internal static string HistoryDetail(bool sustained) =>
        sustained ? "Teste sustentado concluído." : "Benchmark concluído.";

    /// <summary>Linhas ao vivo da CPU durante o bench (— sem leitura).</summary>
    internal static List<KeyValuePair<string, string>> LiveRows(
        string cpuShortName, int processorCount,
        float? temperature, float? clockActive, float? power, float? load,
        CultureInfo culture) => new()
    {
        new("CPU", cpuShortName),
        new("Threads", processorCount.ToString(culture)),
        new("Temperatura", temperature is float t ? $"{t.ToString("0.#", culture)} °C" : "—"),
        new("Clock (núcleos ativos)", clockActive is float ca ? $"{ca.ToString("0", culture)} MHz" : "—"),
        new("Consumo", power is float p ? $"{p.ToString("0.#", culture)} W" : "—"),
        new("Carga", load is float l ? $"{l.ToString("0", culture)} %" : "—"),
    };
}
