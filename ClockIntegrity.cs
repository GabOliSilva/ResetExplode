namespace ResetExplode;

/// <summary>Resumo puro de integridade do relógio a partir dos eventos já lidos.</summary>
internal sealed record ClockIntegrityResult(
    int UnexplainedJumps,
    TimeSpan? LargestUnexplainedJump,
    int FutureDatedEvents);

/// <summary>
/// Saltos de relógio (Kernel-General 1, só o delta novo−antigo quando
/// legível; processo/caminho nunca são guardados). Salto para frente
/// logo após despertar/boot é a sincronização normal com o relógio de
/// hardware e não vira indício. Gera indício: salto para trás maior
/// que 5 min, salto para frente maior que 1 h sem despertar/boot
/// próximo, ou 3+ saltos inexplicados maiores que 5 min. Eventos
/// datados no futuro (além da tolerância de 5 min) são contados como
/// evidência e continuam fora das contas. Sem afirmar causa: RTC,
/// bateria CMOS e sincronização são hipóteses a conferir, não fato.
/// </summary>
internal static class ClockIntegrity
{
    internal static bool IsClockChange(WindowsEventSample e) =>
        e.Provider == "Microsoft-Windows-Kernel-General" && e.Id == 1;

    /// <summary>
    /// Delta (novo − antigo) das propriedades do Kernel-General 1.
    /// No esquema do evento a ordem é NewTime, OldTime (depois Reason,
    /// processo etc.): a primeira data é a NOVA. Inverter o sinal
    /// transformava a sincronização normal ao despertar (salto para
    /// frente) em salto para trás inexplicado, e escondia o salto
    /// para trás de verdade. Sem duas datas legíveis, sem delta.
    /// </summary>
    internal static double? DeltaFromEventProperties(
        IEnumerable<object?> propertyValues)
    {
        var dates = propertyValues.OfType<DateTime>().Take(2).ToList();
        return dates.Count == 2
            ? (dates[0] - dates[1]).TotalSeconds
            : null;
    }

    internal static ClockIntegrityResult Analyze(
        IReadOnlyList<WindowsEventSample> events, DateTimeOffset now)
    {
        int future = events.Count(e => e.When > now.AddMinutes(5));
        // Evento datado no futuro (alem da tolerancia de 5 min) e
        // contado como evidencia acima, mas fica fora das contas de
        // salto: mesma regua de ShutdownPattern/SleepWakeForensics.
        // Sem isto, um salto futuro de -2 h gerava indicio de relogio
        // por um registro que ainda nem aconteceu.
        var valid = events.Where(e => e.When <= now.AddMinutes(5)).ToList();
        var wakesAndBoots = valid
            .Where(e => SleepWakeForensics.IsWake(e) || ShutdownPattern.IsBoot(e))
            .Select(e => e.When)
            .ToList();
        int unexplained = 0;
        TimeSpan? largest = null;
        foreach (WindowsEventSample e in valid.Where(IsClockChange))
        {
            if (e.ClockDeltaSeconds is not double seconds
                || !double.IsFinite(seconds))
                continue;
            TimeSpan delta = TimeSpan.FromSeconds(seconds);
            bool explained = delta > TimeSpan.Zero && wakesAndBoots.Any(t =>
                e.When >= t && e.When - t <= TimeSpan.FromMinutes(10));
            bool bad = delta < TimeSpan.FromMinutes(-5)
                || (delta > TimeSpan.FromHours(1) && !explained)
                || (delta > TimeSpan.FromMinutes(5) && !explained);
            if (!bad) continue;
            unexplained++;
            if (largest == null || delta.Duration() > largest.Value.Duration())
                largest = delta;
        }
        // Um salto isolado pequeno não vira indício sozinho: a regra de
        // disparo fica em ShouldWarn; aqui só a contagem honesta.
        return new ClockIntegrityResult(unexplained, largest, future);
    }

    /// <summary>Dispara indício: salto grande ou repetição inexplicada.</summary>
    internal static bool ShouldWarn(ClockIntegrityResult result) =>
        result.LargestUnexplainedJump is { } jump
        && (jump < TimeSpan.FromMinutes(-5)
            || jump > TimeSpan.FromHours(1)
            || result.UnexplainedJumps >= 3);
}
