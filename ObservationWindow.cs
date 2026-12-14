namespace ResetExplode;

/// <summary>Estado da janela de observação de um passo em teste.</summary>
internal sealed record ObservationState(
    PowerExperimentStep Step, DateTimeOffset StartedAt,
    DateTimeOffset DueAt, bool Due, TimeSpan Remaining);

/// <summary>
/// Janela de observação ativa do checklist: passo registrado como
/// "em teste" tem prazo mínimo (o mesmo do veredito pós-intervenção).
/// Quem trocou o cabo e ficou dias sem corte precisa ser avisado de
/// que a observação venceu e o desfecho pode ser registrado — sem
/// afirmar "resolvido": quem decide é o diagnóstico com os episódios.
/// Bloqueio de segurança suprime o aviso (carga travada manda).
/// </summary>
internal static class ObservationWindow
{
    internal static ObservationState? Current(
        IReadOnlyList<PowerExperimentRun> runs, DateTimeOffset now,
        TimeSpan? medianIntervalBefore = null)
    {
        if (PowerExperiment.HasSafetyBlock(runs)) return null;
        PowerExperimentRun? testing = PowerExperiment.LatestByStep(runs).Values
            .Where(r => r.Outcome == ExperimentOutcome.EmTeste)
            .OrderByDescending(r => r.StartedAt)
            .FirstOrDefault();
        if (testing == null) return null;
        PowerExperimentStep? step = PowerExperiment.StepById(testing.StepId);
        if (step == null) return null;
        DateTimeOffset due = testing.StartedAt
            + ExperimentOutcomeEvaluator.RequiredObservation(medianIntervalBefore);
        TimeSpan remaining = due > now ? due - now : TimeSpan.Zero;
        return new ObservationState(step, testing.StartedAt, due, now >= due, remaining);
    }
}
