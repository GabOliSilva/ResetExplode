using System.Globalization;
using System.Text;

namespace ResetExplode;

/// <summary>
/// Pacote de suporte do episódio em texto único e anonimizado: achados
/// do diagnóstico, padrão temporal, experimentos registrados e
/// assinatura da sessão, para anexar num pedido de ajuda sem juntar
/// CSV, resumo headless e cópia da tela. Nota livre do usuário só entra
/// saneada; sem dado, a seção diz que não há em vez de inventar.
/// </summary>
internal static class EpisodeSupportPack
{
    internal static string Build(
        IReadOnlyList<DiagnosisFinding> findings,
        ShutdownPatternResult pattern,
        IReadOnlyList<PowerExperimentRun> runs,
        EpisodeAnalysis? episode,
        DateTimeOffset now)
    {
        var sb = new StringBuilder();
        sb.AppendLine("RESET EXPLODE - resumo do episódio de desligamento/travamento");
        sb.AppendLine(string.Create(CultureInfo.InvariantCulture,
            $"Gerado em {now.UtcDateTime:yyyy-MM-dd HH:mm} UTC. Sem nome da máquina, série ou caminho local."));
        sb.AppendLine();
        sb.AppendLine("Diagnóstico guiado (indícios, não causa afirmada):");
        if (findings.Count == 0)
            sb.AppendLine("- " + GuidedDiagnosis.NoEvidenceText());
        foreach (DiagnosisFinding f in findings)
        {
            sb.AppendLine(string.Create(CultureInfo.InvariantCulture, $"- {f.Title}: {f.Evidence}"));
            sb.AppendLine(string.Create(CultureInfo.InvariantCulture, $"  Próximo passo seguro: {f.NextStep}"));
        }
        sb.AppendLine();
        string medianText = pattern.MedianInterval is { } median
            ? ", intervalo mediano de " +
              median.TotalHours.ToString("0.#", CultureInfo.InvariantCulture) + " h."
            : ".";
        sb.AppendLine(string.Create(CultureInfo.InvariantCulture,
            $"Padrão temporal: {pattern.EpisodeCount} episódio(s) em {GuidedDiagnosis.DefaultWindowDays} dias, até {pattern.MaxIn24Hours} em 24 h, {pattern.Last7Days} nos últimos 7 dias, {pattern.SoonAfterBoot} logo após ligar/acordar{medianText}"));
        sb.AppendLine();
        sb.AppendLine("Checklist experimental de energia (uma variável por vez):");
        var latest = PowerExperiment.LatestByStep(runs);
        if (latest.Count == 0)
            sb.AppendLine("- Nenhum passo registrado ainda.");
        foreach (PowerExperimentStep step in PowerExperiment.Steps.OrderBy(s => s.Order))
        {
            if (!latest.TryGetValue(step.Id, out PowerExperimentRun? run)) continue;
            string note = PowerExperiment.SanitizeNote(run.Note);
            string noteText = note.Length == 0 ? "." : ". Nota: " + note;
            sb.AppendLine(string.Create(CultureInfo.InvariantCulture,
                $"- {step.Title}: {PowerExperiment.OutcomeText(run.Outcome)} em {run.StartedAt.UtcDateTime:yyyy-MM-dd HH:mm} UTC{noteText}"));
        }
        sb.AppendLine();
        sb.AppendLine("Assinatura da sessão de sensores:");
        sb.AppendLine(episode == null || episode.SampleCount == 0
            ? "- Sem sessão gravada/recuperada para analisar."
            : "- " + SessionEpisodeAnalysis.Describe(episode));
        return sb.ToString();
    }
}
