using System.Globalization;

namespace ResetExplode;

/// <summary>
/// Apresentação pura do benchmark de CPU (render): progresso/ETA, razão
/// multi÷single, linhas ao vivo e textos de conclusão/histórico.
/// Sem UI: a janela coleta e atribui.
/// </summary>
internal static class BenchCpuPresentation
{
    /// <summary>Fração de blocos concluídos, sempre 0–1 (0 sem total).</summary>
    internal static double Fraction(int done, int total) =>
        total > 0 ? Math.Clamp((double)done / total, 0, 1) : 0;

    /// <summary>Fração saneada: não finito vira 0, fora de faixa limita.</summary>
    private static double SafeFraction(double fraction) =>
        double.IsFinite(fraction) ? Math.Clamp(fraction, 0, 1) : 0;

    /// <summary>Nota exibível: finita e não negativa.</summary>
    private static bool IsScore(double? value) =>
        value is double v && double.IsFinite(v) && v >= 0;

    /// <summary>
    /// Status da passada atual com ETA pela velocidade até agora; o ETA só
    /// aparece depois de 3% para não oscilar.
    /// </summary>
    internal static string StatusText(
        string phase, double fraction, TimeSpan phaseElapsed, CultureInfo culture)
    {
        double f = SafeFraction(fraction);
        double elapsed = double.IsFinite(phaseElapsed.TotalSeconds)
            ? Math.Max(0, phaseElapsed.TotalSeconds) : 0;
        string eta = f >= 0.03 && f < 1
            ? $" · faltam ~{FiniteText.MinutesSeconds(TimeSpan.FromSeconds(elapsed * (1 - f) / f))}"
            : "";
        return $"{phase} · {f.ToString("P0", culture)}{eta}";
    }

    /// <summary>Tom da pílula de estado do Render (S7): o status é
    /// texto livre do fluxo ("Concluído em…", "Falhou", "Cancelado",
    /// status de progresso com "·"); o tom sai do começo do texto,
    /// sem inventar estado que o fluxo não declarou.</summary>
    internal enum StatusKind { Ok, Warn, Error, Neutral }

    internal static StatusKind StatusKindFor(string? status) =>
        string.IsNullOrWhiteSpace(status) ? StatusKind.Neutral
        : status.StartsWith("Concluído", StringComparison.Ordinal) ? StatusKind.Ok
        : status.StartsWith("Falhou", StringComparison.Ordinal) ? StatusKind.Error
        : status.StartsWith("Cancelado", StringComparison.Ordinal) ? StatusKind.Warn
        : StatusKind.Neutral;

    /// <summary>Rótulo curto da pílula: o status de progresso é longo
    /// (fase + percentual + ETA) e vira "Rodando"; os terminais usam a
    /// primeira palavra do próprio status; vazio é o repouso.</summary>
    internal static string StatusPillText(string? status) =>
        StatusKindFor(status) switch
        {
            StatusKind.Ok => "Concluído",
            StatusKind.Error => "Falhou",
            StatusKind.Warn => "Cancelado",
            _ => string.IsNullOrWhiteSpace(status) || status == "Pronto" ? "Pronto" : "Rodando",
        };

    /// <summary>Tempo decorrido do bench (minutos totais:segundos).</summary>
    internal static string ElapsedText(TimeSpan elapsed, CultureInfo culture) =>
        FiniteText.MinutesSeconds(elapsed, padMinutes: true);

    /// <summary>Status de conclusão com a duração total.</summary>
    internal static string CompletedText(TimeSpan total, CultureInfo culture) =>
        $"Concluído em {FiniteText.MinutesSeconds(total)}";

    /// <summary>Nota formatada da passada.</summary>
    internal static string ScoreText(double score, CultureInfo culture) =>
        IsScore(score) ? score.ToString("N0", culture) : "—";

    /// <summary>
    /// Razão multi÷single com a referência de SMT; vazia sem as duas notas
    /// ou com single não positivo (não exibe infinito).
    /// </summary>
    internal static string RatioText(
        double? multi, double? single, int threads, int processorCount, CultureInfo culture) =>
        IsScore(multi) && IsScore(single) && single is double s && s > 0 &&
        multi is double m && double.IsFinite(m / s)
            ? $"Vários núcleos ÷ um núcleo só: {(m / s).ToString("0.0", culture)}x com {threads} tarefas" +
              // Sem saber os núcleos físicos, não inventar SMT: CPU
              // 8c/8t lia "4 núcleos com SMT rendem 8–12x".
              (processorCount > 0
                  ? $" (o teto teórico com {processorCount} tarefas é ~{processorCount}x; na prática rende menos)."
                  : ".")
            : "";

    /// <summary>Valor do evento do painel: multi, senão single, senão vazio.</summary>
    internal static string EventValue(double? multi, double? single, CultureInfo culture) =>
        IsScore(multi) && multi is double m ? $"{m.ToString("N0", culture)} pts"
        : IsScore(single) && single is double s ? $"{s.ToString("N0", culture)} pts"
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
        new("Tarefas", processorCount.ToString(culture)),
        new("Temperatura", temperature is float t && float.IsFinite(t) ? $"{t.ToString("0.#", culture)} °C" : "—"),
        new("Clock (núcleos ativos)", clockActive is float ca && float.IsFinite(ca) && ca >= 0 ? $"{ca.ToString("0", culture)} MHz" : "—"),
        new("Consumo", power is float p && float.IsFinite(p) && p >= 0 ? $"{p.ToString("0.#", culture)} W" : "—"),
        new("Carga", load is float l && float.IsFinite(l) ? $"{Math.Clamp(l, 0f, 100f).ToString("0", culture)} %" : "—"),
    };
}
