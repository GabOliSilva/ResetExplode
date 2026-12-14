namespace ResetExplode;

/// <summary>Desfecho registrado de um passo do checklist experimental.</summary>
public enum ExperimentOutcome
{
    NaoTestado,
    EmTeste,
    Cortou,
    Estavel,
    Inconclusivo,
    BloqueadoSeguranca,
}

/// <summary>
/// Passo do checklist: muda uma única variável, declara quando parar e
/// se envolve carga. A ordem é a de menor risco primeiro.
/// </summary>
internal sealed record PowerExperimentStep(
    string Id, string Title, string Instruction, string StopCondition,
    bool RequiresLoad, int Order);

/// <summary>Registro de um teste feito (persistido nas configurações).</summary>
public sealed record PowerExperimentRun(
    string StepId, DateTimeOffset StartedAt, DateTimeOffset? EndedAt,
    ExperimentOutcome Outcome, string Note, int EpisodesBefore);

/// <summary>
/// Checklist experimental de energia para PC desligando/travando: o
/// diagnóstico guiado diz o que olhar; isto registra o que foi mudado,
/// uma variável por vez, e o que aconteceu depois. Regras: passo com
/// carga só depois dos passos sem carga registrados, bloqueio de
/// segurança trava tudo que envolve carga, e nenhum texto afirma causa
/// nem manda insistir sob carga com sinal de perigo.
/// </summary>
internal static class PowerExperiment
{
    internal const int MaxRuns = 50;
    internal const int MaxNoteChars = 200;

    internal static readonly IReadOnlyList<PowerExperimentStep> Steps = new[]
    {
        new PowerExperimentStep("backup", "Backup confirmado",
            "Confirme que os arquivos importantes têm cópia fora deste PC antes de qualquer teste.",
            "Sem backup, não avance para passo com carga.", false, 1),
        new PowerExperimentStep("conectores", "Inspeção dos conectores de energia",
            "Com o PC desligado e fora da tomada, confira o encaixe dos cabos de 24 pinos, do CPU e do PCIe da placa de vídeo. Conector com sinal de dano ou mau contato não deve ser reutilizado: troque o cabo inteiro, não só o conector da ponta.",
            "Cheiro de queimado, conector derretido ou marca de arco: pare e não religue sob carga.", false, 2),
        new PowerExperimentStep("tomada", "Outra tomada, sem filtro ou régua",
            "Ligue o PC direto em outra tomada da parede, sem filtro de linha, régua ou estabilizador, e use normalmente. Só esta variável muda.",
            "Se o disjuntor desarmar ou houver cheiro/faísca, desligue e não repita.", false, 3),
        new PowerExperimentStep("ventoinhas", "Ventoinhas girando e poeira",
            "Confira se todas as ventoinhas giram (CPU, placa de vídeo e exaustora do gabinete) e remova poeira acumulada com o PC desligado.",
            "Ventoinha parada com o PC ligado: desligue e resolva antes de carga.", false, 4),
        new PowerExperimentStep("cabo-pcie", "Outro cabo PCIe inteiro",
            "Se a fonte for modular, troque o cabo PCIe inteiro por outro cabo da própria fonte (nunca cabo de outra fonte) e use normalmente. Só esta variável muda.",
            "Clique repetido da fonte ou corte imediato: pare de insistir sob carga.", false, 5),
        new PowerExperimentStep("carga-leve", "Carga leve com gravação de sessão",
            "Arme a gravação de sessão de sensores na página de Histórico e use o PC em carga leve por um período definido, anotando marcadores.",
            "Cortou: registre o desfecho e não repita a carga para confirmar.", true, 6),
        new PowerExperimentStep("carga-gpu", "Carga de GPU curta e cronometrada",
            "Com a gravação de sessão armada, rode carga de GPU curta e cronometrada uma única vez, observando temperatura e ventoinha da placa.",
            "Clique da fonte, cheiro, tela apagando ou corte: pare na hora e registre; não repita.", true, 7),
        new PowerExperimentStep("fonte-conhecida", "Fonte conhecida boa (se houver)",
            "Se houver uma fonte conhecida boa e compatível, teste com ela mantendo todo o resto igual. Só esta variável muda. Sem fonte reserva, registre como inconclusivo.",
            "Não abra a fonte nem improvise ligação: troca só com PC fora da tomada.", true, 8),
    };

    internal static PowerExperimentStep? StepById(string? id) =>
        Steps.FirstOrDefault(s => s.Id.Equals(id, StringComparison.Ordinal));

    /// <summary>Último registro de cada passo, por id.</summary>
    internal static Dictionary<string, PowerExperimentRun> LatestByStep(
        IEnumerable<PowerExperimentRun> runs)
    {
        var latest = new Dictionary<string, PowerExperimentRun>(StringComparer.Ordinal);
        foreach (PowerExperimentRun run in runs.OrderBy(r => r.StartedAt))
            if (StepById(run.StepId) != null) latest[run.StepId] = run;
        return latest;
    }

    internal static bool HasSafetyBlock(IEnumerable<PowerExperimentRun> runs) =>
        LatestByStep(runs).Values.Any(r => r.Outcome == ExperimentOutcome.BloqueadoSeguranca);

    /// <summary>
    /// Próximo passo seguro: o primeiro ainda sem desfecho conclusivo
    /// (estável/cortou), respeitando que carga exige os passos sem carga
    /// anteriores registrados e nenhum bloqueio de segurança ativo.
    /// Null quando não há passo seguro agora.
    /// </summary>
    internal static PowerExperimentStep? NextStep(IEnumerable<PowerExperimentRun> runs)
    {
        var list = runs.ToList();
        var latest = LatestByStep(list);
        bool blocked = HasSafetyBlock(list);
        foreach (PowerExperimentStep step in Steps.OrderBy(s => s.Order))
        {
            if (latest.TryGetValue(step.Id, out PowerExperimentRun? run)
                && run.Outcome is ExperimentOutcome.Estavel or ExperimentOutcome.Cortou
                    or ExperimentOutcome.Inconclusivo
                    or ExperimentOutcome.BloqueadoSeguranca)
                continue;
            if (step.RequiresLoad)
            {
                if (blocked) return null;
                bool pendingNoLoad = Steps
                    .Where(s => !s.RequiresLoad && s.Order < step.Order)
                    .Any(s => !latest.TryGetValue(s.Id, out PowerExperimentRun? r)
                              || r.Outcome is ExperimentOutcome.NaoTestado
                                  or ExperimentOutcome.EmTeste);
                if (pendingNoLoad) return null;
            }
            return step;
        }
        return null;
    }

    /// <summary>
    /// Saneia registros vindos do arquivo de configurações (editável à
    /// mão): passo fora do catálogo cai, nota é truncada e sem caminho
    /// local, datas futuras ou invertidas são corrigidas/recusadas e o
    /// teto mantém os mais recentes.
    /// </summary>
    internal static List<PowerExperimentRun> Sanitize(
        IEnumerable<PowerExperimentRun>? runs, DateTimeOffset now)
    {
        if (runs == null) return new List<PowerExperimentRun>();
        return runs
            .Where(r => r != null && StepById(r.StepId) != null)
            .Where(r => r.StartedAt <= now.AddMinutes(5)
                        && r.StartedAt > now.AddYears(-5))
            .Select(r => r with
            {
                Outcome = Enum.IsDefined(r.Outcome)
                    ? r.Outcome : ExperimentOutcome.Inconclusivo,
                EndedAt = r.EndedAt is { } end && end >= r.StartedAt && end <= now.AddMinutes(5)
                    ? end : null,
                Note = SanitizeNote(r.Note),
                // -1 = leitura do registro falhou (desconhecido, não zero).
                EpisodesBefore = Math.Clamp(r.EpisodesBefore, -1, 10_000),
            })
            .OrderBy(r => r.StartedAt)
            .TakeLast(MaxRuns)
            .ToList();
    }

    internal static string SanitizeNote(string? note)
    {
        if (string.IsNullOrWhiteSpace(note)) return "";
        var chars = note.Trim()
            .Select(c => c is ';' or ',' or '\n' or '\r' or '"' ? ' ' : c)
            .ToArray();
        string text = new string(chars).Trim();
        if (ReportBuilder.HasSensitiveValue(text)) return "";
        return text.Length <= MaxNoteChars ? text.TrimEnd() : text[..MaxNoteChars].TrimEnd();
    }

    internal static string OutcomeText(ExperimentOutcome outcome) => outcome switch
    {
        ExperimentOutcome.EmTeste => "em teste",
        ExperimentOutcome.Cortou => "cortou durante/depois do teste",
        ExperimentOutcome.Estavel => "ficou estável no período observado",
        ExperimentOutcome.Inconclusivo => "inconclusivo",
        ExperimentOutcome.BloqueadoSeguranca => "bloqueado por segurança",
        _ => "não testado",
    };
}
