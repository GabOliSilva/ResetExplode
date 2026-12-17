namespace ResetExplode;

/// <summary>
/// Um evento do registro do Windows já reduzido ao que o diagnóstico usa.
/// BugcheckCode/SleepInProgress vêm do Kernel-Power 41 quando legíveis.
/// </summary>
internal sealed record WindowsEventSample(
    DateTimeOffset When, string Provider, int Id,
    long? BugcheckCode = null, int? SleepInProgress = null,
    double? ClockDeltaSeconds = null,
    WakeSourceCategory WakeSource = WakeSourceCategory.Desconhecida);

/// <summary>Indício ordenado: o que foi visto e o próximo passo seguro.</summary>
internal sealed record DiagnosisFinding(string Title, string Evidence, string NextStep, int Priority);

/// <summary>
/// Diagnóstico guiado por sintoma ("desligando / travando / lento") a partir
/// do registro de eventos do Windows. Regra de ouro: isto levanta indícios
/// ordenados e próximos passos seguros e reversíveis — nunca afirma a
/// causa. Sem evidência, diz que não há evidência em vez de concluir.
/// </summary>
internal static class GuidedDiagnosis
{
    internal const int DefaultWindowDays = 30;

    /// <summary>Desligamento abrupto sem tela azul: Kernel-Power 41 com BugcheckCode 0 fora de suspensão.</summary>
    internal static bool IsAbruptShutdown(WindowsEventSample e) =>
        e.Provider == "Microsoft-Windows-Kernel-Power" && e.Id == 41
        && e.BugcheckCode == 0 && e.SleepInProgress == 0;

    /// <summary>Tela azul registrada: Kernel-Power 41 com código ou WER 1001.</summary>
    internal static bool IsBugcheck(WindowsEventSample e) =>
        (e.Provider == "Microsoft-Windows-Kernel-Power" && e.Id == 41
            && (e.BugcheckCode ?? 0) != 0)
        || (e.Provider == "Microsoft-Windows-WER-SystemErrorReporting" && e.Id == 1001);

    /// <summary>Janela em que WER 1001 e Kernel-Power 41 com código são o mesmo episódio.</summary>
    internal static readonly TimeSpan BugcheckPairWindow = TimeSpan.FromMinutes(15);

    /// <summary>
    /// Episódios de tela azul sem contagem dupla: o Windows grava
    /// Kernel-Power 41 (com código) e WER 1001 para o mesmo episódio,
    /// minutos apartados na reinicialização. Funde o WER ao 41 próximo
    /// (mantendo o código); WER isolado continua contando.
    /// </summary>
    internal static List<WindowsEventSample> BugcheckEpisodes(
        IReadOnlyList<WindowsEventSample> events)
    {
        var bugchecks = events.Where(IsBugcheck)
            .OrderByDescending(e => e.When).ToList();
        var kernel = bugchecks.Where(e => e.Id == 41).ToList();
        // Uso por índice, não por igualdade do record: dois Kernel 41
        // idênticos (mesmo segundo do log) constavam os dois como
        // usados após o primeiro pareamento e o segundo WER entrava
        // como episódio próprio, inflando a contagem.
        var usedKernel = new HashSet<int>();
        var result = new List<WindowsEventSample>();
        foreach (WindowsEventSample e in bugchecks)
        {
            if (e.Id == 1001)
            {
                int pair = -1;
                for (int i = 0; i < kernel.Count; i++)
                {
                    if (!usedKernel.Contains(i)
                        && (kernel[i].When - e.When).Duration() <= BugcheckPairWindow)
                    { pair = i; break; }
                }
                if (pair >= 0) { usedKernel.Add(pair); continue; }
            }
            result.Add(e);
        }
        return result;
    }

    /// <summary>Kernel-Power 41 sem campos legíveis: não dá para separar
    /// corte, tela azul ou suspensão interrompida. Campo ausente não é
    /// zero — antes virava "corte sem tela azul" com indício de energia.</summary>
    internal static bool IsUnreadableKernelPower(WindowsEventSample e) =>
        e.Provider == "Microsoft-Windows-Kernel-Power" && e.Id == 41
        && (e.BugcheckCode ?? 0) == 0
        && (e.BugcheckCode == null || e.SleepInProgress == null);

    internal static bool IsUnexpectedShutdown(WindowsEventSample e) =>
        e.Provider == "EventLog" && e.Id == 6008;

    /// <summary>Desligamento limpo registrado (EventLog 6006).</summary>
    internal static bool IsCleanShutdown(WindowsEventSample e) =>
        e.Provider == "EventLog" && e.Id == 6006;

    /// <summary>
    /// Suspensão interrompida: Kernel-Power 41 durante suspensão/retomada
    /// sem código de tela azul. Não é corte abrupto, mas repetido é
    /// indício próprio. O valor fino de SleepInProgress não é decodificado.
    /// </summary>
    internal static bool IsInterruptedSleep(WindowsEventSample e) =>
        e.Provider == "Microsoft-Windows-Kernel-Power" && e.Id == 41
        && e.BugcheckCode == 0 && e.SleepInProgress > 0;

    internal static bool IsWhea(WindowsEventSample e) =>
        e.Provider == "Microsoft-Windows-WHEA-Logger";

    internal static bool IsDisplayReset(WindowsEventSample e) =>
        (e.Provider == "Display" && e.Id == 4101)
        || (e.Provider == "nvlddmkm" && e.Id is 13 or 153)
        || e.Provider == "amdkmdag";

    /// <summary>
    /// Analisa os eventos da janela e devolve indícios ordenados por
    /// prioridade (menor = olhar primeiro). Lista vazia significa sem
    /// evidência no registro, não "PC saudável".
    /// </summary>
    internal static List<DiagnosisFinding> Analyze(
        IReadOnlyList<WindowsEventSample> events,
        DateTimeOffset now,
        int windowDays = DefaultWindowDays,
        bool criticalCapped = false,
        bool noisyCapped = false)
    {
        DateTimeOffset since = now.AddDays(-Math.Max(1, windowDays));
        var window = events
            .Where(e => e.When >= since && e.When <= now.AddMinutes(5))
            .OrderByDescending(e => e.When)
            .ToList();
        var findings = new List<DiagnosisFinding>();

        ShutdownPatternResult pattern = ShutdownPattern.Analyze(window, now);
        if (pattern.MaxIn24Hours >= 3 || pattern.Accelerating)
        {
            string evidence =
                $"{PluralText.Count(pattern.EpisodeCount, "episódio", "episódios")} de desligamento abrupto em {windowDays} dias, " +
                $"com até {pattern.MaxIn24Hours} em 24 horas" +
                (pattern.MedianInterval is { } median
                    ? $"; intervalo mediano entre cortes de {median.TotalHours:0.#} h" : "") +
                (pattern.Accelerating
                    ? $"; acelerando ({pattern.Last7Days} nos últimos 7 dias contra {pattern.Previous23Days} nos 23 anteriores)" : "") +
                (pattern.SoonAfterBoot > 0
                    ? $"; {PluralText.Count(pattern.SoonAfterBoot, "corte registrado", "cortes registrados")} logo após ligar" : "") +
                (pattern.SoonAfterWake > 0
                    ? $"; {PluralText.Count(pattern.SoonAfterWake, "corte registrado", "cortes registrados")} logo após acordar de suspensão" : "") +
                ". Rajada e aceleração apontam para defeito presente agora, não evento isolado.";
            findings.Add(new DiagnosisFinding(
                "Rajada de desligamentos abruptos",
                evidence,
                "Faça backup já e pare de insistir em carga pesada até investigar: confira cabos e conectores (24 pinos, CPU e PCIe da placa de vídeo, sem reutilizar conector suspeito), outra tomada sem filtro/régua, ventoinhas girando e poeira. Se houver cheiro de queimado, conector danificado ou cliques repetidos da fonte, desligue e não religue sob carga. Não atualize BIOS nem troque bateria CMOS com a energia instável.",
                0));
        }

        var abrupt = window.Where(IsAbruptShutdown).ToList();
        if (abrupt.Count > 0)
        {
            bool repeated = abrupt.Count >= 3;
            findings.Add(new DiagnosisFinding(
                "Desligamentos abruptos sem tela azul",
                $"{PluralText.CountCapped(abrupt.Count, criticalCapped, "corte", "cortes")} de energia sem código de erro nos últimos {windowDays} dias; o mais recente em {abrupt[0].When:dd/MM HH:mm}. Sem tela azul nem despejo, o Windows não teve chance de registrar um defeito de software.",
                repeated
                    ? "Indício forte de entrega de energia ou proteção térmica. Antes de trocar peça: faça backup, confira cabos e conectores (24 pinos, CPU e PCIe da placa de vídeo, sem reutilizar conector suspeito), teste em outra tomada sem filtro/régua e observe se corta só sob carga de GPU/CPU. Não atualize BIOS nem troque bateria CMOS com a energia instável."
                    : "Confira cabos e conectores de energia e observe se repete sob carga. Se repetir, trate como entrega de energia/proteção térmica e faça backup antes de qualquer troca.",
                1));
        }

        var bugchecks = BugcheckEpisodes(window);
        if (bugchecks.Count > 0)
        {
            var codes = bugchecks.Select(e => e.BugcheckCode).ToList();
            string described = BugcheckCatalog.Describe(codes);
            string? step = BugcheckCatalog.DominantNextStep(codes);
            findings.Add(new DiagnosisFinding(
                "Telas azuis registradas",
                $"{PluralText.CountCapped(bugchecks.Count, criticalCapped, "tela azul", "telas azuis")} nos últimos {windowDays} dias; a mais recente em {bugchecks[0].When:dd/MM HH:mm}." +
                    (bugchecks.Any(e => (e.SleepInProgress ?? 0) > 0)
                        ? " Pelo menos uma foi registrada durante suspensão/retomada." : "") +
                    (described.Length > 0 ? " " + char.ToUpperInvariant(described[0]) + described[1..] : ""),
                "Guarde o código da tela azul e o arquivo de despejo (Minidump) antes de mudar driver ou ajuste: o código separa driver, memória e hardware. " +
                    (step ?? "Desfaça o último ajuste/driver alterado e teste de novo."),
                2));
        }

        var whea = window.Where(IsWhea).ToList();
        if (whea.Count > 0)
            findings.Add(new DiagnosisFinding(
                "Erros de hardware (WHEA)",
                $"{PluralText.CountCapped(whea.Count, noisyCapped, "erro", "erros")} WHEA de CPU/RAM/PCIe nos últimos {windowDays} dias; o mais recente em {whea[0].When:dd/MM HH:mm}.",
                "Volte clocks e tensões ao padrão (sem overclock/undervolt) e teste a memória. Se o WHEA some no padrão, o ajuste estava instável; se continua, investigue RAM, encaixe e temperatura.",
                3));

        var display = window.Where(IsDisplayReset).ToList();
        if (display.Count > 0)
            findings.Add(new DiagnosisFinding(
                "Reinícios do driver de vídeo",
                $"{PluralText.CountCapped(display.Count, noisyCapped, "reinício", "reinícios")} do driver de vídeo nos últimos {windowDays} dias; o mais recente em {display[0].When:dd/MM HH:mm}.",
                "Confira temperatura da GPU sob carga e o conector PCIe de alimentação. Depois, reinstale o driver oficial da placa (limpo) antes de suspeitar da placa em si.",
                4));

        var unexpected = window.Where(IsUnexpectedShutdown).ToList();
        if (unexpected.Count > 0 && abrupt.Count == 0 && bugchecks.Count == 0)
            findings.Add(new DiagnosisFinding(
                "Desligamentos inesperados sem detalhe",
                $"{PluralText.CountCapped(unexpected.Count, criticalCapped, "registro", "registros")} de desligamento inesperado (EventLog 6008) nos últimos {windowDays} dias, sem Kernel-Power 41 correspondente na janela.",
                "Pode ser corte de energia, botão segurado ou falha ao suspender/retomar. Observe o padrão (sob carga? ao acordar?) e confira as opções de energia e a Inicialização Rápida.",
                5));

        var interruptedSleeps = window.Where(IsInterruptedSleep).ToList();
        // Repetido, ou único sinal da janela: vira indício. Um isolado
        // ao lado de corte/tela azul fica só no contexto, sem poluir.
        if (interruptedSleeps.Count >= 2
            || (interruptedSleeps.Count == 1 && findings.Count == 0))
            findings.Add(new DiagnosisFinding(
                "Suspensões interrompidas",
                $"{PluralText.Count(interruptedSleeps.Count, "registro", "registros")} de falha ao suspender/retomar " +
                $"(Kernel-Power 41 durante suspensão) nos últimos {windowDays} dias; " +
                $"o mais recente em {interruptedSleeps[0].When:dd/MM HH:mm}. " +
                "Não contam como corte abrupto: o PC falhou no caminho de dormir ou acordar.",
                "Observe se acontece ao suspender ou ao acordar e teste, como variável única do checklist, desligar a Inicialização Rápida. Confira também drivers de vídeo/rede e dispositivos que acordam o PC. Não atualize BIOS nem troque bateria CMOS com a energia instável.",
                6));

        var unreadable = window.Where(IsUnreadableKernelPower).ToList();
        if (unreadable.Count > 0)
            findings.Add(new DiagnosisFinding(
                "Desligamentos sem campos legíveis",
                $"{PluralText.CountCapped(unreadable.Count, criticalCapped, "registro", "registros")} Kernel-Power 41 sem código de erro/suspensão legíveis nos últimos {windowDays} dias; o mais recente em {unreadable[0].When:dd/MM HH:mm}. Sem esses campos não dá para separar corte de energia, tela azul ou suspensão interrompida, então não contam como corte.",
                "Observe o padrão (sob carga? ao acordar? com tela azul visível?) e anote o horário; se repetir, faça backup e confira cabos e conectores de energia antes de trocar peça.",
                6));

        ClockIntegrityResult clock = ClockIntegrity.Analyze(window, now);
        // Eventos futuros foram filtrados da janela acima; conta nos
        // eventos crus para citar como evidência sem entrar nas contas.
        int futureDated = events.Count(e => e.When > now.AddMinutes(5));
        if (ClockIntegrity.ShouldWarn(clock) || futureDated > 0)
            findings.Add(new DiagnosisFinding(
                "Relógio do sistema saltou",
                (ClockIntegrity.ShouldWarn(clock)
                    ? $"{PluralText.Count(clock.UnexplainedJumps, "salto", "saltos")} de relógio sem explicação " +
                      $"de despertar/boot nos últimos {windowDays} dias" +
                      (clock.LargestUnexplainedJump is { } jump
                          ? $", maior de {Math.Abs(jump.TotalMinutes):0} min" +
                            (jump < TimeSpan.Zero ? " para trás" : " para frente")
                          : "") + ". "
                    : "") +
                (futureDated > 0
                    ? $"{PluralText.Count(futureDated, "registro datado", "registros datados")} no futuro — o relógio " +
                      "pode ter estado errado; eles não entraram nas contas. "
                    : "") +
                "Idades e intervalos deste diagnóstico podem estar distorcidos.",
                "Confira a sincronização de hora do Windows. Só com energia estável e backup feito, investigue RTC/bateria CMOS — não troque nada com o PC desligando sozinho.",
                7));

        return findings.OrderBy(f => f.Priority).ToList();
    }

    internal const string HistoryTitle = "Diagnóstico guiado de desligamentos";

    /// <summary>
    /// Grava no histórico só quando o quadro muda ou passou um dia:
    /// rodar a análise várias vezes no mesmo dia não pode expulsar o
    /// restante do histórico (teto de 1.000 eventos).
    /// </summary>
    internal static bool ShouldRecordHistory(
        IReadOnlyList<HistoryEvent> history, string summary, DateTimeOffset now)
    {
        HistoryEvent? last = history
            .Where(e => e.Title.Equals(HistoryTitle, StringComparison.Ordinal))
            .OrderByDescending(e => e.TimestampUtc)
            .FirstOrDefault();
        if (last == null) return true;
        if (!last.Summary.Equals(summary, StringComparison.Ordinal)) return true;
        return now - last.TimestampUtc >= TimeSpan.FromHours(24);
    }

    internal static string HistorySummary(
        IReadOnlyList<DiagnosisFinding> findings, ShutdownPatternResult pattern) =>
        findings.Count == 0
            ? $"Sem indícios em {DefaultWindowDays} dias; {PluralText.Count(pattern.EpisodeCount, "episódio", "episódios")} de desligamento abrupto."
            : $"{findings[0].Title}. {PluralText.Count(pattern.EpisodeCount, "episódio", "episódios")} em {DefaultWindowDays} dias, " +
              $"até {pattern.MaxIn24Hours} em 24 h, {pattern.Last7Days} nos últimos 7 dias. " +
              "Indício não é causa afirmada; próximo passo no checklist experimental de energia.";

    /// <summary>Texto quando não há evidência: honesto, sem concluir saúde.</summary>
    internal static string NoEvidenceText(int windowDays = DefaultWindowDays) =>
        $"Nenhum indício no registro do Windows nos últimos {windowDays} dias. " +
        "Isso não prova que está tudo bem: corte de energia e travamento sem " +
        "registro não deixam rastro. Se o sintoma continua, anote quando " +
        "acontece (sob carga, ao acordar, em um jogo específico) e compare " +
        "com temperatura e consumo na página de sensores.";
}
