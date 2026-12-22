namespace ResetExplode;

/// <summary>Padrão temporal dos episódios de desligamento abrupto.</summary>
internal sealed record ShutdownPatternResult(
    int EpisodeCount,
    int MaxIn24Hours,
    TimeSpan? MedianInterval,
    TimeSpan? MinInterval,
    int Last7Days,
    int Previous23Days,
    bool Accelerating,
    int SoonAfterBoot,
    IReadOnlyList<DateTimeOffset> Episodes,
    int SoonAfterWake = 0);

/// <summary>
/// Padrão temporal dos cortes: Kernel-Power 41 abrupto e EventLog 6008 do
/// mesmo episódio (registrados na mesma inicialização, a poucos minutos)
/// contam uma vez; 41s nunca fundem entre si, para rajada de cortes
/// minutos após religar continuar visível. Mede rajada em 24 h,
/// intervalos, aceleração (7 dias × 23 anteriores, só com base anterior)
/// e corte logo após ligar (EventLog 6005) ou após acordar de
/// suspensão (despertar real, que nunca gera 6005). Só interpretação
/// pura dos eventos já lidos, sem afirmar causa.
/// </summary>
internal static class ShutdownPattern
{
    internal static readonly TimeSpan PairWindow = TimeSpan.FromMinutes(5);
    internal static readonly TimeSpan SoonAfterBootWindow = TimeSpan.FromMinutes(30);

    internal static bool IsBoot(WindowsEventSample e) =>
        e.Provider == "EventLog" && e.Id == 6005;

    /// <summary>Mediana dos intervalos: quantidade ímpar é o
    /// elemento central; quantidade PAR é a média dos dois centrais
    /// (antes era o central superior — com intervalos de 60 e
    /// 90 min devolvia 90 em vez de 75). A média usa a forma
    /// a + (b − a)/2, sem soma de ticks que possa transbordar.
    /// Sem intervalos, não há mediana.</summary>
    internal static TimeSpan? MedianOf(IReadOnlyList<TimeSpan> intervals)
    {
        if (intervals.Count == 0) return null;
        var sorted = intervals.OrderBy(t => t).ToList();
        int mid = sorted.Count / 2;
        if (sorted.Count % 2 == 1) return sorted[mid];
        return sorted[mid - 1] + (sorted[mid] - sorted[mid - 1]) / 2;
    }

    internal static ShutdownPatternResult Analyze(
        IReadOnlyList<WindowsEventSample> events, DateTimeOffset now)
    {
        // Evento datado no futuro (relógio errado) não vira episódio:
        // mesma tolerância de 5 min do restante do diagnóstico.
        events = events.Where(e => e.When <= now.AddMinutes(5)).ToList();
        var abrupt = events.Where(GuidedDiagnosis.IsAbruptShutdown)
            .Select(e => e.When).OrderBy(t => t).ToList();
        var episodes = new List<DateTimeOffset>(abrupt);
        foreach (DateTimeOffset unexpected in events
                     .Where(GuidedDiagnosis.IsUnexpectedShutdown)
                     .Select(e => e.When).OrderBy(t => t))
        {
            bool paired = abrupt.Any(t =>
                Math.Abs((t - unexpected).TotalMinutes) <= PairWindow.TotalMinutes);
            if (!paired) episodes.Add(unexpected);
        }
        episodes.Sort();

        int maxIn24 = 0;
        for (int i = 0; i < episodes.Count; i++)
            maxIn24 = Math.Max(maxIn24,
                episodes.Count(t => t >= episodes[i] && t < episodes[i].AddHours(24)));

        var intervals = new List<TimeSpan>();
        for (int i = 1; i < episodes.Count; i++)
            intervals.Add(episodes[i] - episodes[i - 1]);
        TimeSpan? median = MedianOf(intervals);
        TimeSpan? min = intervals.Count == 0 ? null : intervals.Min();

        int last7 = episodes.Count(t => t > now.AddDays(-7) && t <= now.AddMinutes(5));
        int previous23 = episodes.Count(t =>
            t > now.AddDays(-30) && t <= now.AddDays(-7));
        // Aceleração só com base anterior: sem ela, tudo é "novo".
        bool accelerating = previous23 > 0 && last7 >= 3 &&
            last7 / 7.0 >= 2 * (previous23 / 23.0);

        var boots = events.Where(IsBoot).Select(e => e.When).OrderBy(t => t).ToList();
        int soonAfterBoot = episodes.Count(episode => boots.Any(boot =>
            episode >= boot && episode - boot <= SoonAfterBootWindow &&
            // O 6005 da inicialização que registrou o próprio corte fica
            // a segundos dele; só conta boot claramente anterior.
            episode - boot > PairWindow));

        // Despertar de verdade (pareado/deduplicado): episódio registrado
        // 5–30 min depois. Mesma ressalva do boot: o instante do 41/6008
        // é o do registro ao religar, não o do corte.
        var wakes = SleepWakeForensics.Analyze(events, now).WakeTimes;
        int soonAfterWake = episodes.Count(episode => wakes.Any(wake =>
            episode - wake > PairWindow && episode - wake <= SoonAfterBootWindow));

        return new ShutdownPatternResult(
            episodes.Count, maxIn24, median, min,
            last7, previous23, accelerating, soonAfterBoot, episodes,
            soonAfterWake);
    }
}
