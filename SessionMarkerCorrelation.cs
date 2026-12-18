namespace ResetExplode;

/// <summary>
/// Correlação de um marcador com as amostras de 30 s antes e 30 s depois
/// dele (janelas meio-abertas: a amostra no instante do marcador conta
/// "depois", sem dupla contagem). Delta só com amostras suficientes dos
/// dois lados; sem isso é ausência, nunca estimativa.
/// </summary>
internal sealed record MarkerCorrelation(
    SessionMarker Marker,
    int SamplesBefore,
    int SamplesAfter,
    double? GpuLoadAverageBefore,
    double? GpuLoadAverageAfter,
    double? GpuLoadDelta,
    double? GpuPowerMaxBefore,
    double? GpuPowerMaxAfter,
    double? GpuPowerMaxDelta,
    double? GpuTemperatureMaxBefore,
    double? GpuTemperatureMaxAfter,
    double? CpuTemperatureMaxBefore,
    double? CpuTemperatureMaxAfter,
    double SecondsToSessionEnd,
    bool HasGap);

/// <summary>
/// Lê o que as amostras mostram em volta de cada marcador manual, para
/// distinguir "travou logo após o salto de carga" de "já estava quente
/// havia tempo". Só números e indícios rotulados, nunca causa afirmada.
/// Função pura: valor implausível ou não finito é ausência, lacuna de
/// amostragem é declarada, marcador fora do intervalo tem janela vazia
/// honesta. O rótulo livre do marcador não entra no texto (pode conter
/// nome ou caminho); só o tipo, de lista fechada.
/// </summary>
internal static class SessionMarkerCorrelation
{
    internal const int WindowSeconds = 30;
    internal const int MinSamplesForDelta = 5;

    internal static IReadOnlyList<MarkerCorrelation> Correlate(
        IReadOnlyList<SensorSample> samples,
        IReadOnlyList<SessionMarker> markers)
    {
        var ordered = samples
            .Where(s => s.At != default)
            .OrderBy(s => s.At)
            .ToList();
        DateTimeOffset? end = ordered.Count > 0 ? ordered[^1].At : null;
        return markers
            .Take(SensorSessionRecorder.MaxMarkers)
            .OrderBy(m => m.At)
            .Select(marker => CorrelateOne(ordered, marker, end))
            .ToList();
    }

    /// <summary>
    /// Resumo para tela e histórico: contagem por tipo e a correlação do
    /// último marcador de sintoma (travamento, tela apagou, clique).
    /// Sem marcadores, texto vazio para não poluir os fluxos atuais.
    /// </summary>
    internal static string DescribeSummary(
        IReadOnlyList<MarkerCorrelation> correlations)
    {
        if (correlations.Count == 0) return "";
        string counts = string.Join(", ", correlations
            .GroupBy(c => SessionMarkerKinds.Normalize(c.Marker.Kind))
            .OrderBy(g => (int)g.Key)
            .Select(g => $"{SessionMarkerKinds.Display(g.Key)}: {g.Count()}"));
        string text = $"Marcadores por tipo: {counts}.";
        MarkerCorrelation? symptom = correlations.LastOrDefault(c =>
            SessionMarkerKinds.Normalize(c.Marker.Kind) is
                SessionMarkerKind.Travamento or
                SessionMarkerKind.TelaApagou or
                SessionMarkerKind.CliqueBarulho);
        if (symptom != null) text += " " + Describe(symptom);
        return text;
    }

    /// <summary>Texto de um marcador, com os números dos dois lados.</summary>
    internal static string Describe(
        MarkerCorrelation correlation, bool latest = true)
    {
        string kind = SessionMarkerKinds.Display(
            SessionMarkerKinds.Normalize(correlation.Marker.Kind));
        string when = correlation.SecondsToSessionEnd >= 0
            ? $"{correlation.SecondsToSessionEnd:0} s antes do fim da sessão"
            : $"{-correlation.SecondsToSessionEnd:0} s depois do fim da sessão";
        var parts = new List<string>();
        if (correlation.GpuLoadAverageBefore is { } loadBefore &&
            correlation.GpuLoadAverageAfter is { } loadAfter)
            parts.Add($"carga média da GPU {loadBefore:0}% nos 30 s antes " +
                      $"e {loadAfter:0}% nos 30 s depois");
        if (correlation.GpuPowerMaxBefore is { } powerBefore &&
            correlation.GpuPowerMaxAfter is { } powerAfter)
            parts.Add($"potência máxima da GPU {powerBefore:0} W antes " +
                      $"e {powerAfter:0} W depois");
        if (correlation.GpuTemperatureMaxBefore is { } gpuBefore &&
            correlation.GpuTemperatureMaxAfter is { } gpuAfter)
            parts.Add($"GPU até {gpuBefore:0} °C antes e {gpuAfter:0} °C depois");
        if (correlation.CpuTemperatureMaxBefore is { } cpuBefore &&
            correlation.CpuTemperatureMaxAfter is { } cpuAfter)
            parts.Add($"CPU até {cpuBefore:0} °C antes e {cpuAfter:0} °C depois");
        string numbers = parts.Count > 0
            ? string.Join(", ", parts) + "."
            : "amostras insuficientes antes/depois para comparar.";
        string gap = correlation.HasGap
            ? " Houve lacuna de amostragem maior que 3 s na janela do marcador."
            : "";
        string title = latest
            ? "Último marcador de sintoma" : "Marcador de sintoma";
        return $"{title} ({kind}, {when}; " +
               $"n={correlation.SamplesBefore} antes, " +
               $"n={correlation.SamplesAfter} depois): {numbers}{gap}";
    }

    private static MarkerCorrelation CorrelateOne(
        IReadOnlyList<SensorSample> ordered, SessionMarker marker,
        DateTimeOffset? end)
    {
        DateTimeOffset from = marker.At.AddSeconds(-WindowSeconds);
        DateTimeOffset until = marker.At.AddSeconds(WindowSeconds);
        var before = ordered.Where(s => s.At >= from && s.At < marker.At).ToList();
        var after = ordered.Where(s => s.At >= marker.At && s.At < until).ToList();
        var window = ordered.Where(s => s.At >= from && s.At < until).ToList();
        bool hasGap = false;
        for (int i = 1; i < window.Count; i++)
            if (window[i].At - window[i - 1].At > TimeSpan.FromSeconds(3))
                hasGap = true;

        double? loadBefore = Average(before.Select(s => Plausible(s.GpuLoad, 0, 100)));
        double? loadAfter = Average(after.Select(s => Plausible(s.GpuLoad, 0, 100)));
        double? powerBefore = Max(before.Select(s => Plausible(s.GpuPower, 0, 2000)));
        double? powerAfter = Max(after.Select(s => Plausible(s.GpuPower, 0, 2000)));
        // A suficiência é por métrica e conta leituras válidas, não linhas:
        // uma linha sustentada por outra leitura (ex.: temperatura da CPU)
        // com carga/potência da GPU ausentes não é amostra dessa métrica.
        int loadBeforeN = before.Count(s => Plausible(s.GpuLoad, 0, 100) != null);
        int loadAfterN = after.Count(s => Plausible(s.GpuLoad, 0, 100) != null);
        int powerBeforeN = before.Count(s => Plausible(s.GpuPower, 0, 2000) != null);
        int powerAfterN = after.Count(s => Plausible(s.GpuPower, 0, 2000) != null);
        bool enoughLoad = loadBeforeN >= MinSamplesForDelta &&
                          loadAfterN >= MinSamplesForDelta;
        bool enoughPower = powerBeforeN >= MinSamplesForDelta &&
                           powerAfterN >= MinSamplesForDelta;
        return new MarkerCorrelation(
            marker, before.Count, after.Count,
            loadBefore, loadAfter,
            enoughLoad && loadBefore != null && loadAfter != null
                ? loadAfter.Value - loadBefore.Value : null,
            powerBefore, powerAfter,
            enoughPower && powerBefore != null && powerAfter != null
                ? powerAfter.Value - powerBefore.Value : null,
            Max(before.Select(s => Plausible(s.GpuTemperature, 0, 130))),
            Max(after.Select(s => Plausible(s.GpuTemperature, 0, 130))),
            Max(before.Select(s => Plausible(s.CpuTemperature, 0, 130))),
            Max(after.Select(s => Plausible(s.CpuTemperature, 0, 130))),
            end is { } last ? (last - marker.At).TotalSeconds : 0,
            hasGap);
    }

    private static double? Plausible(double? value, double min, double max) =>
        value is double v && double.IsFinite(v) && v >= min && v <= max ? v : null;

    private static double? Average(IEnumerable<double?> values)
    {
        var present = values.Where(v => v.HasValue).Select(v => v!.Value).ToList();
        return present.Count == 0 ? null : present.Average();
    }

    private static double? Max(IEnumerable<double?> values)
    {
        var present = values.Where(v => v.HasValue).Select(v => v!.Value).ToList();
        return present.Count == 0 ? null : present.Max();
    }
}
