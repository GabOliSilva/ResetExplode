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
    DateTimeOffset TimestampUtc,
    bool LowerIsBetter = false,
    DateTimeOffset PreviousTimestampUtc = default)
{
    /// <summary>
    /// Variação percentual contra a mediana anterior (negativa = queda).
    /// Métrica extrema importada (atual 1e308, mediana 1e-308) não pode
    /// transbordar para Infinity e derrubar JSON/alerta: o resultado é
    /// sempre finito, com teto de ±1.000.000%.
    /// </summary>
    public double DeltaPercent => DeltaPercentOrNull ?? 0;

    /// <summary>
    /// Variação percentual, ou nulo quando ela não existe: mediana
    /// anterior zero (perda 0% que vira 50%) não tem percentual — exibir
    /// "0%" ali seria fato falso. Quem mostra número usa esta forma.
    /// </summary>
    public double? DeltaPercentOrNull
    {
        get
        {
            if (!double.IsFinite(Current) || !double.IsFinite(MedianPrevious) ||
                MedianPrevious <= 0)
                return null;
            double delta = (Current - MedianPrevious) / MedianPrevious * 100.0;
            if (double.IsNaN(delta)) return null;
            return Math.Clamp(delta, -1_000_000, 1_000_000);
        }
    }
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
                string metricKey = (key ?? "").Trim();
                if (!seenInEvent.Add(metricKey)) continue;
                if (!IsPerformanceKey(metricKey) || !double.IsFinite(value) || value <= 0) continue;
                if (!byKey.TryGetValue(metricKey, out var list))
                    byKey[metricKey] = list = new List<(HistoryEvent, double)>();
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

    /// <summary>
    /// Antes/depois de todas as chaves comparáveis: medição mais recente
    /// (até 180 dias) contra a mediana de até 5 anteriores em 180 dias.
    /// Inclui rede/disco/jogo com direção explícita; o alerta de regressão
    /// continua restrito a desempenho. Ordena pela maior variação.
    /// </summary>
    public static IReadOnlyList<MetricComparison> CompareAll(
        IReadOnlyList<HistoryEvent> events,
        DateTimeOffset nowUtc,
        int take = 20)
    {
        if (take <= 0) return Array.Empty<MetricComparison>();
        DateTimeOffset now = nowUtc.ToUniversalTime();
        var result = new List<MetricComparison>();
        foreach ((string key, var samples) in Group(events, now, IsComparableKey))
        {
            var ordered = samples.OrderByDescending(s => s.Event.TimestampUtc).ToList();
            (HistoryEvent latest, double current) = ordered[0];
            if (latest.TimestampUtc < now.AddDays(-180)) continue;
            var previous = ordered.Skip(1)
                .Where(s => s.Event.TimestampUtc >= latest.TimestampUtc.AddDays(-180))
                .Take(MaxPreviousSamples)
                .ToList();
            if (previous.Count == 0) continue;
            double median = Median(previous.Select(s => s.Value).ToList());
            // Mediana zero com atual positivo é a piora mais clara
            // (perda 0% -> 50%): a linha aparece, sem percentual.
            if (median < 0 || (median == 0 && current <= 0)) continue;
            result.Add(new MetricComparison(
                key, latest.Title ?? "", current, previous[0].Value, median,
                previous.Count, latest.TimestampUtc,
                LowerIsBetter(key), previous[0].Event.TimestampUtc));
        }
        return result
            .OrderByDescending(c => c.DeltaPercentOrNull is { } d
                ? Math.Abs(d) : double.MaxValue)
            .ThenByDescending(c => c.TimestampUtc)
            .Take(take)
            .ToList();
    }

    /// <summary>
    /// Medição mais recente de cada chave comparável (até 180 dias), sem
    /// exigir amostra anterior: é o lado local da comparação com o
    /// relatório de outro PC, onde uma única medição já compara.
    /// PreviousSamples = 0 marca que não há antes/depois aqui.
    /// </summary>
    public static IReadOnlyList<MetricComparison> LatestByKey(
        IReadOnlyList<HistoryEvent> events,
        DateTimeOffset nowUtc,
        int take = 100)
    {
        if (take <= 0) return Array.Empty<MetricComparison>();
        DateTimeOffset now = nowUtc.ToUniversalTime();
        var result = new List<MetricComparison>();
        foreach ((string key, var samples) in Group(events, now, IsComparableKey))
        {
            (HistoryEvent latest, double current) =
                samples.OrderByDescending(s => s.Event.TimestampUtc).First();
            if (latest.TimestampUtc < now.AddDays(-180)) continue;
            result.Add(new MetricComparison(
                key, latest.Title ?? "", current, current, current,
                0, latest.TimestampUtc, LowerIsBetter(key), latest.TimestampUtc));
        }
        return result
            .OrderByDescending(c => c.TimestampUtc)
            .Take(take)
            .ToList();
    }

    private static Dictionary<string, List<(HistoryEvent Event, double Value)>> Group(
        IReadOnlyList<HistoryEvent> events,
        DateTimeOffset now,
        Func<string?, bool> include)
    {
        var byKey = new Dictionary<string, List<(HistoryEvent Event, double Value)>>(
            StringComparer.OrdinalIgnoreCase);
        foreach (HistoryEvent e in events ?? Array.Empty<HistoryEvent>())
        {
            if (e == null || e.TimestampUtc > now.AddMinutes(5) || e.Metrics == null) continue;
            var seenInEvent = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach ((string key, double value) in e.Metrics)
            {
                string metricKey = (key ?? "").Trim();
                if (!seenInEvent.Add(metricKey)) continue;
                // Zero legítimo (perda 0%, jitter 0 ms) é medição, não
                // ausência: descartar escondia justamente a melhora.
                // Nas demais chaves zero segue sendo sem leitura.
                if (!include(metricKey) || !double.IsFinite(value) ||
                    value < 0 || (value == 0 && !ZeroLegitimate(metricKey))) continue;
                if (!byKey.TryGetValue(metricKey, out var list))
                    byKey[metricKey] = list = new List<(HistoryEvent, double)>();
                list.Add((e, value));
            }
        }
        return byKey;
    }

    internal static bool IsComparableKey(string? key)
    {
        string k = (key ?? "").Trim().ToLowerInvariant();
        if (IsPerformanceKey(k)) return true;
        // Chaves exatamente como os produtores gravam (NetworkHistory,
        // DiskPresentation.BenchMetrics, SessionExport), em minúsculas:
        // inventar outra grafia aqui fazia rede/disco/jogo nunca casarem.
        if (k.StartsWith("rede:", StringComparison.Ordinal))
            return k is "rede:pingroteadorms" or "rede:jitterroteadorms" or
                "rede:perdaroteadorpct" or "rede:pinginternetms" or
                "rede:jitterinternetms" or "rede:perdainternetpct" or
                "rede:dnsms" or "rede:downloadmbps" or "rede:uploadmbps" or
                "rede:latenciasobcargams";
        if (k.StartsWith("disco:", StringComparison.Ordinal))
            return k.EndsWith(":seqleiturambs", StringComparison.Ordinal) ||
                k.EndsWith(":seqescritambs", StringComparison.Ordinal) ||
                k.EndsWith("iops", StringComparison.Ordinal) ||
                k.EndsWith(":latencialeituraus", StringComparison.Ordinal) ||
                k.EndsWith(":latenciaescritaus", StringComparison.Ordinal);
        return k is "jogo:fpsmedio" or "jogo:fpsminimo" or
            "jogo:tempmaxgpuc" or "jogo:tempmaxcpuc";
    }

    /// <summary>Chaves em que zero é resultado real, não sem leitura.</summary>
    internal static bool ZeroLegitimate(string? key)
    {
        string k = (key ?? "").Trim().ToLowerInvariant();
        return (k.Contains("perda", StringComparison.Ordinal) &&
                k.EndsWith("pct", StringComparison.Ordinal)) ||
               (k.Contains("jitter", StringComparison.Ordinal) &&
                k.EndsWith("ms", StringComparison.Ordinal));
    }

    internal static bool LowerIsBetter(string? key)
    {
        string k = (key ?? "").Trim().ToLowerInvariant();
        return k.Contains("ping", StringComparison.Ordinal) || k.Contains("jitter", StringComparison.Ordinal) || k.Contains("perda", StringComparison.Ordinal) ||
            k.Contains("dnsms", StringComparison.Ordinal) || k.Contains("latencia", StringComparison.Ordinal) || k.Contains("tempmax", StringComparison.Ordinal);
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
