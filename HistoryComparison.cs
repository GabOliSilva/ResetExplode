namespace ResetExplode;

/// <summary>
/// Comparação antes/depois de uma métrica de desempenho do histórico:
/// medição mais recente contra a mediana das anteriores comparáveis.
/// </summary>
public sealed record MetricComparison(
    string Key,
    string Title,
    double Current,
    double Previous,
    double MedianPrevious,
    int PreviousSamples,
    DateTimeOffset TimestampUtc)
{
    /// <summary>Variação percentual contra a mediana anterior (negativa = queda).</summary>
    public double DeltaPercent =>
        MedianPrevious > 0 ? (Current - MedianPrevious) / MedianPrevious * 100.0 : 0;
}

/// <summary>
/// Compara somente métricas de desempenho com a mesma chave. Benchmarks
/// gravam "score:&lt;teste&gt;" (ray tracing inclui preset e resolução na
/// chave do teste, logo presets diferentes nunca se misturam) e o render de
/// CPU grava "multi"/"single". Outras métricas (ex.: ajustes restaurados)
/// não são desempenho e ficam fora. Sem UI e sem hardware: só eventos.
/// </summary>
public static class HistoryComparison
{
    /// <summary>Queda mínima contra a mediana anterior para virar alerta.</summary>
    public const double RegressionThresholdPercent = 5.0;

    /// <summary>Medições anteriores usadas na mediana (as mais recentes).</summary>
    public const int MaxPreviousSamples = 5;

    /// <summary>
    /// Pior regressão recente: medição mais recente de cada chave dentro de
    /// 30 dias, com pelo menos 2 medições anteriores comparáveis, caindo
    /// pelo menos <see cref="RegressionThresholdPercent"/> contra a mediana
    /// delas. Eventos no futuro (relógio errado, arquivo editado) não contam.
    /// </summary>
    public static MetricComparison? WorstRegression(
        IReadOnlyList<HistoryEvent> events,
        DateTimeOffset nowUtc)
    {
        DateTimeOffset now = nowUtc.ToUniversalTime();
        var byKey = new Dictionary<string, List<(HistoryEvent Event, double Value)>>(
            StringComparer.OrdinalIgnoreCase);
        foreach (HistoryEvent e in events ?? Array.Empty<HistoryEvent>())
        {
            if (e == null || e.TimestampUtc > now.AddMinutes(5) || e.Metrics == null) continue;
            var seenInEvent = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach ((string key, double value) in e.Metrics)
            {
                // "Multi" e "multi" no mesmo evento são uma medição só.
                if (!seenInEvent.Add((key ?? "").Trim())) continue;
                if (!IsPerformanceKey(key) || !double.IsFinite(value) || value <= 0) continue;
                if (!byKey.TryGetValue(key, out var list))
                    byKey[key] = list = new List<(HistoryEvent, double)>();
                list.Add((e, value));
            }
        }

        MetricComparison? worst = null;
        foreach ((string key, var samples) in byKey)
        {
            var ordered = samples.OrderByDescending(s => s.Event.TimestampUtc).ToList();
            (HistoryEvent latest, double current) = ordered[0];
            if (latest.TimestampUtc < now.AddDays(-30)) continue;
            // Mediana de anos atrás não é base de regressão: anteriores
            // precisam estar a até 180 dias da medição atual.
            var previous = ordered.Skip(1)
                .Where(s => s.Event.TimestampUtc >= latest.TimestampUtc.AddDays(-180))
                .Take(MaxPreviousSamples)
                .Select(s => s.Value).ToList();
            if (previous.Count < 2) continue;
            double median = Median(previous);
            if (median <= 0) continue;
            var comparison = new MetricComparison(
                key, latest.Title ?? "", current, previous[0], median,
                previous.Count, latest.TimestampUtc);
            if (comparison.DeltaPercent > -RegressionThresholdPercent) continue;
            if (worst == null || comparison.DeltaPercent < worst.DeltaPercent)
                worst = comparison;
        }
        return worst;
    }

    /// <summary>Chave de métrica de desempenho comparável.</summary>
    internal static bool IsPerformanceKey(string? key)
    {
        string k = (key ?? "").Trim();
        return k.Equals("multi", StringComparison.OrdinalIgnoreCase)
               || k.Equals("single", StringComparison.OrdinalIgnoreCase)
               || (k.StartsWith("score:", StringComparison.OrdinalIgnoreCase) && k.Length > 6);
    }

    internal static double Median(IReadOnlyList<double>? values)
    {
        double[] sorted = (values ?? Array.Empty<double>())
            .Where(double.IsFinite).OrderBy(v => v).ToArray();
        if (sorted.Length == 0) return 0;
        int mid = sorted.Length / 2;
        // Metades separadas: (a+b)/2 transbordaria com valores enormes.
        return sorted.Length % 2 == 1
            ? sorted[mid]
            : sorted[mid - 1] / 2.0 + sorted[mid] / 2.0;
    }
}
