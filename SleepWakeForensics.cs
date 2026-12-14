namespace ResetExplode;

/// <summary>Resumo puro de suspensão/despertar a partir dos eventos já lidos.</summary>
internal sealed record SleepWakeResult(
    int Sleeps,
    int Wakes,
    int WithoutWake,
    TimeSpan? MedianSleep,
    IReadOnlyList<DateTimeOffset> WakeTimes,
    IReadOnlyList<(DateTimeOffset At, TimeSpan? SleptFor, WakeSourceCategory Source)> WakeEntries,
    IReadOnlyList<DateTimeOffset> SleepTimes);

/// <summary>
/// Pareamento suspensão↔despertar por provedor/id/instante e categoria
/// fechada da fonte (texto bruto nunca entra, ver WakeSource):
/// Kernel-Power 42/506 abre, 107/507 e Power-Troubleshooter 1 fecham.
/// Despertar duplicado (107 + Power-Troubleshooter 1 do mesmo retorno)
/// conta uma vez. Suspensão seguida de boot/corte sem despertar é
/// categoria própria; suspensão aberta no fim da janela não é falha
/// (pode ser o sono atual). 507 também ocorre em transição para
/// hibernação/desligamento: o texto diz "retorno de baixo consumo",
/// sem afirmar quem acordou o PC nem causa alguma.
/// </summary>
internal static class SleepWakeForensics
{
    internal static readonly TimeSpan DuplicateWakeWindow = TimeSpan.FromMinutes(5);

    internal static bool IsSleepStart(WindowsEventSample e) =>
        e.Provider == "Microsoft-Windows-Kernel-Power" && e.Id is 42 or 506;

    internal static bool IsWake(WindowsEventSample e) =>
        (e.Provider == "Microsoft-Windows-Kernel-Power" && e.Id is 107 or 507)
        || (e.Provider == "Microsoft-Windows-Power-Troubleshooter" && e.Id == 1);

    internal static SleepWakeResult Analyze(
        IReadOnlyList<WindowsEventSample> events, DateTimeOffset now)
    {
        var ordered = events
            .Where(e => e.When <= now.AddMinutes(5))
            .OrderBy(e => e.When)
            .ToList();
        var sleepTimes = new List<DateTimeOffset>();
        var wakeEntries = new List<(DateTimeOffset, TimeSpan?, WakeSourceCategory)>();
        var durations = new List<TimeSpan>();
        DateTimeOffset? open = null;
        int withoutWake = 0;

        foreach (WindowsEventSample e in ordered)
        {
            if (IsSleepStart(e))
            {
                if (open == null)
                {
                    open = e.When;
                    sleepTimes.Add(e.When);
                }
                continue;
            }
            if (IsWake(e))
            {
                bool duplicate = open == null && wakeEntries.Count > 0
                    && e.When - wakeEntries[^1].Item1 <= DuplicateWakeWindow;
                if (duplicate)
                {
                    // O duplicado (Power-Troubleshooter 1) pode trazer a
                    // categoria que o 107 não tinha: aproveita sem contar 2x.
                    if (wakeEntries[^1].Item3 == WakeSourceCategory.Desconhecida &&
                        e.WakeSource != WakeSourceCategory.Desconhecida)
                        wakeEntries[^1] = (wakeEntries[^1].Item1,
                            wakeEntries[^1].Item2, e.WakeSource);
                    continue;
                }
                TimeSpan? slept = open is { } start && e.When >= start
                    ? e.When - start : null;
                if (slept is { } d) durations.Add(d);
                wakeEntries.Add((e.When, slept, e.WakeSource));
                open = null;
                continue;
            }
            // Boot/corte com suspensão aberta e nenhum despertar entre:
            // a suspensão não terminou em retorno registrado.
            if (open is { } opened && e.When > opened
                && (ShutdownPattern.IsBoot(e)
                    || GuidedDiagnosis.IsAbruptShutdown(e)
                    || GuidedDiagnosis.IsUnexpectedShutdown(e)))
            {
                withoutWake++;
                open = null;
            }
        }

        TimeSpan? median = durations.Count == 0 ? null
            : durations.OrderBy(d => d).ElementAt(durations.Count / 2);
        return new SleepWakeResult(
            sleepTimes.Count, wakeEntries.Count, withoutWake, median,
            wakeEntries.Select(w => w.Item1).ToList(), wakeEntries, sleepTimes);
    }
}
