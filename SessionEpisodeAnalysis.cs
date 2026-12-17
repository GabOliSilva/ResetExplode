namespace ResetExplode;

/// <summary>Assinatura dos últimos minutos de uma sessão de sensores.</summary>
internal sealed record EpisodeAnalysis(
    int SampleCount,
    double? GpuLoadP95LastMinute,
    double? GpuPowerMaxLastMinute,
    double? GpuTemperatureMaxLastFiveMinutes,
    double? CpuTemperatureMaxLastFiveMinutes,
    double SecondsGpuLoadAtLeast90LastFiveMinutes,
    double? GpuTemperatureSlopePerMinute,
    double? LargestGpuPowerJumpInTenSeconds,
    int GapCount,
    IReadOnlyList<string> Hints,
    int ClockJumpCount = 0,
    double LargestClockJumpSeconds = 0);

/// <summary>
/// Lê a assinatura do fim da sessão (últimos 60 s e 5 min) para distinguir
/// indícios opostos: corte logo após salto de carga/potência sem
/// aquecimento prévio (entrega de energia) × aquecimento prolongado
/// (térmica). Só indícios rotulados com os números ao lado, nunca causa
/// afirmada. Função pura sobre amostras já gravadas; valor não finito ou
/// implausível é ausência, lacuna de amostragem é contada, não inventada.
/// </summary>
internal static class SessionEpisodeAnalysis
{
    private static readonly string[] SemAmostras = { "Sem amostras para analisar o episódio." };

    internal static EpisodeAnalysis Analyze(IReadOnlyList<SensorSample> samples)
    {
        // Salto de relógio na ordem de gravação (antes de ordenar, que
        // esconderia o salto para trás): para trás qualquer, para frente
        // mais de 60 s (suspensão/correção de hora). Lacuna comum de
        // amostragem continua lacuna. CSV fora de ordem também cai aqui
        // e a redação cobre isso.
        int clockJumps = 0;
        double largestClockJump = 0;
        var recorded = samples.Where(s => s.At != default).ToList();
        for (int i = 1; i < recorded.Count; i++)
        {
            double delta = (recorded[i].At - recorded[i - 1].At).TotalSeconds;
            if (delta < 0 || delta > 60)
            {
                clockJumps++;
                if (Math.Abs(delta) > Math.Abs(largestClockJump))
                    largestClockJump = delta;
            }
        }
        var ordered = samples
            .Where(s => s.At != default)
            .OrderBy(s => s.At)
            .ToList();
        if (ordered.Count == 0)
            return new EpisodeAnalysis(0, null, null, null, null, 0, null, null, 0,
                SemAmostras);

        DateTimeOffset end = ordered[^1].At;
        var lastMinute = ordered.Where(s => s.At > end.AddSeconds(-60)).ToList();
        var lastFive = ordered.Where(s => s.At > end.AddMinutes(-5)).ToList();

        double? gpuLoadP95 = Percentile95(lastMinute.Select(s => Plausible(s.GpuLoad, 0, 100)));
        double? gpuPowerMax = Max(lastMinute.Select(s => Plausible(s.GpuPower, 0, 2000)));
        double? gpuTempMax = Max(lastFive.Select(s => Plausible(s.GpuTemperature, 0, 130)));
        double? cpuTempMax = Max(lastFive.Select(s => Plausible(s.CpuTemperature, 0, 130)));
        double secondsHighLoad = SecondsAtLeast(lastFive, s => Plausible(s.GpuLoad, 0, 100), 90);
        double? slope = SlopePerMinute(lastFive, s => Plausible(s.GpuTemperature, 0, 130));
        double? jump = LargestJump(lastFive, s => Plausible(s.GpuPower, 0, 2000), TimeSpan.FromSeconds(10));
        int gaps = 0;
        for (int i = 1; i < ordered.Count; i++)
        {
            TimeSpan delta = ordered[i].At - ordered[i - 1].At;
            // Salto de relógio/suspensão não é lacuna de amostragem.
            if (delta > TimeSpan.FromSeconds(3) && delta <= TimeSpan.FromSeconds(60))
                gaps++;
        }

        var hints = new List<string>();
        bool hot = gpuTempMax is >= 83 || cpuTempMax is >= 90;
        bool rising = slope is >= 2;
        bool suddenLoad = gpuLoadP95 is >= 90 && jump is >= 40;
        if (ordered.Count < 30)
            hints.Add("Sessão curta demais para assinatura confiável do episódio.");
        else if (suddenLoad && !hot && !rising
                 && gpuTempMax != null && cpuTempMax != null)
            hints.Add("Indício: fim logo após salto de carga/potência da GPU, " +
                      "sem aquecimento prévio — compatível com entrega de energia " +
                      "(fonte, cabo, conector, placa), sem afirmar causa.");
        else if (suddenLoad && !hot && !rising)
            hints.Add("Indício: fim logo após salto de carga/potência da GPU; " +
                      "temperatura de CPU/GPU sem leitura completa, então não " +
                      "dá para afirmar ausência de aquecimento nem separar " +
                      "entrega de energia de limite térmico.");
        else if (hot && rising)
            hints.Add("Indício: aquecimento prolongado e ainda subindo no fim " +
                      "da sessão — compatível com limite térmico, sem afirmar causa.");
        else if (hot)
            hints.Add("Indício: temperatura alta nos últimos 5 minutos, sem " +
                      "subida clara no fim — verificar ventilação e poeira.");
        else if (secondsHighLoad >= 120)
            hints.Add("Indício: carga alta sustentada da GPU sem temperatura " +
                      "extrema registrada no fim da sessão.");
        else
            hints.Add("Sem assinatura clara no fim da sessão: nem salto de " +
                      "carga nem aquecimento prolongado registrados.");
        // Sessão v2: ventoinha e RAM só viram indício quando sustentados
        // e com contexto (0 rpm em repouso é semi-passivo legítimo).
        double gpuFanStopped = SecondsWhere(lastFive, s =>
            Plausible(s.GpuFanRpm, 0, 30000) is 0
            && ((Plausible(s.GpuFanCommandPct, 0, 100) ?? 0) >= FanAlertTracker.MinCommandPercent
                || ((Plausible(s.GpuLoad, 0, 100) ?? 0) >= FanAlertTracker.MinLoadPercent
                    && (Plausible(s.GpuTemperature, 0, 130) ?? 0) >= FanAlertTracker.MinTemperature)));
        if (gpuFanStopped >= 30)
            hints.Add($"Indício: ventoinha da GPU a 0 rpm sob comando/carga por " +
                      $"cerca de {gpuFanStopped:0} s nos últimos 5 minutos — " +
                      "verificar se gira, poeira e conector, sem afirmar causa.");
        // Header vazio lê 0 rpm a sessão inteira: só vira indício a
        // ventoinha que já girou nesta sessão e depois parou (mesma
        // regra do alerta ao vivo). Nunca girou = pode ser header vazio.
        double BoardFanStoppedAfterSpinning(
            Func<SensorSample, double?> select)
        {
            if (!ordered.Any(x => Plausible(select(x), 0, 30000) is > 0))
                return 0;
            return SecondsWhere(lastFive,
                x => Plausible(select(x), 0, 30000) is 0);
        }
        double boardFanStopped = Math.Max(
            BoardFanStoppedAfterSpinning(s => s.BoardFan1Rpm),
            BoardFanStoppedAfterSpinning(s => s.BoardFan2Rpm));
        bool boardFanNeverSpun =
            (ordered.Any(s => Plausible(s.BoardFan1Rpm, 0, 30000) != null)
                && !ordered.Any(s => Plausible(s.BoardFan1Rpm, 0, 30000) is > 0))
            || (ordered.Any(s => Plausible(s.BoardFan2Rpm, 0, 30000) != null)
                && !ordered.Any(s => Plausible(s.BoardFan2Rpm, 0, 30000) is > 0));
        if (boardFanStopped >= 60)
            hints.Add($"Indício: uma ventoinha da placa-mãe que girava ficou a 0 rpm por " +
                      $"cerca de {boardFanStopped:0} s nos últimos 5 minutos — " +
                      "verificar qual é (CPU/exaustora), conector e poeira; " +
                      "o programa não sabe qual ventoinha é qual.");
        else if (boardFanNeverSpun)
            hints.Add("Uma ventoinha da placa-mãe nunca girou nesta sessão: " +
                      "pode ser header vazio (sem ventoinha ligada) ou " +
                      "ventoinha parada — conferir no gabinete antes de concluir.");
        double ramFull = SecondsAtLeast(lastFive,
            s => Plausible(s.RamLoadPct, 0, 100), 95);
        if (ramFull >= 60)
            hints.Add($"Indício: RAM acima de 95% por cerca de {ramFull:0} s " +
                      "nos últimos 5 minutos — pressão de memória pode travar " +
                      "o sistema, sem afirmar que causou o episódio.");
        if (clockJumps > 0)
            hints.Add($"O relógio saltou {PluralText.Count(clockJumps, "vez", "vezes")} durante a sessão " +
                      $"(maior salto de {Math.Abs(largestClockJump) / 60:0.#} min" +
                      (largestClockJump < 0 ? " para trás" : " para frente") +
                      "; suspensão, " +
                      "correção de hora ou arquivo fora de ordem) — a assinatura " +
                      "antes/depois do salto não é comparável.");
        if (gaps > 0)
            hints.Add($"Houve {PluralText.Count(gaps, "lacuna", "lacunas")} de amostragem {PluralText.Word(gaps, "maior", "maiores")} que 3 s; " +
                      "o que aconteceu nelas não foi registrado.");

        return new EpisodeAnalysis(
            ordered.Count, gpuLoadP95, gpuPowerMax, gpuTempMax, cpuTempMax,
            secondsHighLoad, slope, jump, gaps, hints,
            clockJumps, largestClockJump);
    }

    /// <summary>Texto curto para tela e histórico, com os números.</summary>
    internal static string Describe(EpisodeAnalysis analysis)
    {
        var parts = new List<string>();
        if (analysis.GpuLoadP95LastMinute is { } load)
            parts.Add($"carga da GPU (p95 do último minuto) {load:0}%");
        if (analysis.GpuPowerMaxLastMinute is { } power)
            parts.Add($"potência máxima da GPU no último minuto {power:0} W");
        if (analysis.GpuTemperatureMaxLastFiveMinutes is { } gpuTemp)
            parts.Add($"GPU até {gpuTemp:0} °C nos últimos 5 min");
        if (analysis.CpuTemperatureMaxLastFiveMinutes is { } cpuTemp)
            parts.Add($"CPU até {cpuTemp:0} °C nos últimos 5 min");
        // Só subida é "salto" de potência; sessão em que a potência
        // só caiu não publica salto negativo como se fosse pico.
        if (analysis.LargestGpuPowerJumpInTenSeconds is { } jump && jump > 0)
            parts.Add($"maior salto de potência da GPU em 10 s: {jump:0} W");
        string numbers = parts.Count > 0 ? string.Join(", ", parts) + ". " : "";
        return "Assinatura do episódio: " + numbers + string.Join(" ", analysis.Hints);
    }

    private static double? Plausible(double? value, double min, double max) =>
        value is double v && double.IsFinite(v) && v >= min && v <= max ? v : null;

    private static double? Max(IEnumerable<double?> values)
    {
        var present = values.Where(v => v.HasValue).Select(v => v!.Value).ToList();
        return present.Count == 0 ? null : present.Max();
    }

    private static double? Percentile95(IEnumerable<double?> values)
    {
        var present = values.Where(v => v.HasValue).Select(v => v!.Value)
            .OrderBy(v => v).ToList();
        if (present.Count == 0) return null;
        int index = (int)Math.Ceiling(0.95 * present.Count) - 1;
        return present[Math.Clamp(index, 0, present.Count - 1)];
    }

    private static double SecondsAtLeast(
        IReadOnlyList<SensorSample> samples,
        Func<SensorSample, double?> select, double threshold)
    {
        double seconds = 0;
        for (int i = 0; i < samples.Count; i++)
        {
            if (select(samples[i]) is not double value || value < threshold) continue;
            double step = i + 1 < samples.Count
                ? (samples[i + 1].At - samples[i].At).TotalSeconds
                : 1;
            seconds += Math.Clamp(step, 0, 3);
        }
        return seconds;
    }

    private static double SecondsWhere(
        IReadOnlyList<SensorSample> samples, Func<SensorSample, bool> match)
    {
        double seconds = 0;
        for (int i = 0; i < samples.Count; i++)
        {
            if (!match(samples[i])) continue;
            double step = i + 1 < samples.Count
                ? (samples[i + 1].At - samples[i].At).TotalSeconds : 1;
            seconds += Math.Clamp(step, 0, 3);
        }
        return seconds;
    }

    private static double? SlopePerMinute(
        IReadOnlyList<SensorSample> samples,
        Func<SensorSample, double?> select)
    {
        var points = samples
            .Select(s => (s.At, Value: select(s)))
            .Where(p => p.Value.HasValue)
            .Select(p => (p.At, Value: p.Value!.Value))
            .ToList();
        if (points.Count < 10) return null;
        DateTimeOffset mid = points[0].At + (points[^1].At - points[0].At) / 2;
        double? first = Median(points.Where(p => p.At <= mid).Select(p => p.Value));
        double? second = Median(points.Where(p => p.At > mid).Select(p => p.Value));
        double minutes = (points[^1].At - points[0].At).TotalMinutes;
        if (first == null || second == null || minutes < 1) return null;
        // Medianas das metades distam ~metade da janela.
        return (second.Value - first.Value) / (minutes / 2);
    }

    private static double? Median(IEnumerable<double> values)
    {
        var sorted = values.OrderBy(v => v).ToList();
        if (sorted.Count == 0) return null;
        return sorted.Count % 2 == 1
            ? sorted[sorted.Count / 2]
            : (sorted[sorted.Count / 2 - 1] + sorted[sorted.Count / 2]) / 2;
    }

    private static double? LargestJump(
        IReadOnlyList<SensorSample> samples,
        Func<SensorSample, double?> select, TimeSpan window)
    {
        double? largest = null;
        for (int i = 0; i < samples.Count; i++)
        {
            if (select(samples[i]) is not double current) continue;
            for (int j = i - 1; j >= 0 && samples[i].At - samples[j].At <= window; j--)
            {
                if (select(samples[j]) is not double before) continue;
                double jump = current - before;
                if (largest == null || jump > largest.Value) largest = jump;
            }
        }
        return largest;
    }
}
