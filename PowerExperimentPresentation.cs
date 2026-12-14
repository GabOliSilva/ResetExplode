namespace ResetExplode;

/// <summary>Linha do checklist experimental para a tela.</summary>
internal sealed record PowerExperimentRow(
    string Title, string State, string Instruction, string StopCondition, bool IsNext);

/// <summary>Apresentação pura do checklist: estado por passo e próximo sugerido.</summary>
internal static class PowerExperimentPresentation
{
    internal static List<PowerExperimentRow> Rows(IReadOnlyList<PowerExperimentRun> runs)
    {
        var latest = PowerExperiment.LatestByStep(runs);
        PowerExperimentStep? next = PowerExperiment.NextStep(runs);
        return PowerExperiment.Steps.OrderBy(s => s.Order).Select(step =>
        {
            string state = latest.TryGetValue(step.Id, out PowerExperimentRun? run)
                ? $"{PowerExperiment.OutcomeText(run.Outcome)} em {run.StartedAt:dd/MM HH:mm}"
                    + (string.IsNullOrEmpty(run.Note) ? "" : $" · {run.Note}")
                : "não testado";
            if (next?.Id == step.Id) state = "PRÓXIMO PASSO · " + state;
            return new PowerExperimentRow(
                $"{step.Order}. {step.Title}", state,
                step.Instruction, "Pare se: " + step.StopCondition,
                next?.Id == step.Id);
        }).ToList();
    }

    internal static string Summary(IReadOnlyList<PowerExperimentRun> runs)
    {
        if (PowerExperiment.HasSafetyBlock(runs))
            return "Há um bloqueio de segurança registrado: passos com carga ficam travados " +
                   "até o problema ser resolvido e um novo registro substituir o bloqueio.";
        PowerExperimentStep? next = PowerExperiment.NextStep(runs);
        return next == null
            ? "Todos os passos têm desfecho registrado. Compare os episódios antes/depois " +
              "no diagnóstico guiado antes de concluir qualquer coisa."
            : $"Próximo passo sugerido: {next.Title}. Mude uma variável por vez e registre " +
              "o desfecho; sem registro, o próximo teste não prova nada.";
    }

    internal static string HistorySummary(PowerExperimentStep step, PowerExperimentRun run) =>
        $"Passo '{step.Title}': {PowerExperiment.OutcomeText(run.Outcome)}" +
        (string.IsNullOrEmpty(run.Note) ? "." : $". Nota: {run.Note}") +
        (run.EpisodesBefore < 0
            ? " Episódios anteriores desconhecidos: a leitura do registro do Windows falhou no registro. "
            : $" Episódios de desligamento nos 30 dias anteriores ao registro: {run.EpisodesBefore}. ") +
        "Desfecho registrado não afirma causa.";
}
