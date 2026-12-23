namespace ResetExplode;

/// <summary>Um tipo de arquivo que a página Relatório sabe exportar.</summary>
internal enum ReportExportKind
{
    MainReport,
    HistoryJson,
    SessionSensorsCsv,
    BottleneckCsv,
    EpisodeSummary,
    Preferences,
    NotebookSummary,
    DiagnosticPack,
}

/// <summary>Item do catálogo da página Relatório.</summary>
internal sealed record ReportExportItem(
    ReportExportKind Kind, string Title, string Description, string BundleFileName);

/// <summary>
/// Página Relatório (pedido de Gabriel em 2026-12-17 21:58, a partir
/// do retorno do usuário leigo da v0.17.89): um lugar só para
/// exportar, em vez de caçar o botão de cada aba. Este módulo é o
/// mapa puro da página: os textos em linguagem simples, o catálogo
/// dos exports que já existem nas abas de origem (que continuam lá)
/// e o plano do pacote "exportar tudo de uma vez" — quais arquivos
/// entram, com que nome, e o resumo honesto do que entrou e do que
/// ficou de fora por ainda não existir. A janela só executa o plano.
/// Nada aqui coleta dado novo: o relatório segue anonimizado, como
/// nas exportações de origem.
/// </summary>
internal static class ReportPage
{
    internal const string PageTitle = "Relatório";

    /// <summary>Instrução simples logo abaixo do título.</summary>
    internal const string Instruction =
        "Salve o relatório do seu PC e envie o arquivo para quem está " +
        "te ajudando. Ele não tem dado pessoal.";

    internal const string MainButtonText = "Exportar relatório";
    internal const string BundleButtonText = "Exportar tudo de uma vez";
    internal const string DiagnosticButtonText = "Exportar diagnóstico";

    /// <summary>Explicação curta do pacote de diagnóstico.</summary>
    internal const string DiagnosticHint =
        "Um arquivo só com a versão do programa, as falhas recentes " +
        "e os registros do programa — para enviar a quem está te " +
        "ajudando a resolver um problema.";

    /// <summary>Explicação curta do pacote único.</summary>
    internal const string BundleHint =
        "Junta tudo o que já existe em um arquivo só, para mandar " +
        "sem procurar aba por aba.";

    internal const string IndividualTitle = "Exportar um por um";

    /// <summary>Catálogo dos exports, na ordem em que aparecem na
    /// página e dentro do pacote.</summary>
    internal static readonly ReportExportItem[] Catalog =
    {
        new(ReportExportKind.MainReport, "Relatório do PC",
            "O relatório completo: peças, temperaturas e saúde do PC.",
            "relatorio.html"),
        new(ReportExportKind.HistoryJson, "Histórico",
            "O que o programa já registrou: testes, alertas e mudanças.",
            "historico.json"),
        new(ReportExportKind.SessionSensorsCsv, "Sessão de sensores",
            "A gravação de temperaturas e leituras, se você gravou uma.",
            "sessao-sensores.csv"),
        new(ReportExportKind.BottleneckCsv, "Sessão de jogo (gargalo)",
            "A última análise de jogo concluída, se houver.",
            "sessao-gargalo.csv"),
        new(ReportExportKind.EpisodeSummary, "Resumo do episódio",
            "O pacote de suporte de desligamentos e travamentos.",
            "resumo-episodio.txt"),
        new(ReportExportKind.Preferences, "Preferências",
            "As suas escolhas no programa (sem chave de API).",
            "preferencias.json"),
        new(ReportExportKind.NotebookSummary, "Resumo do notebook",
            "O resumo da página Meu notebook, se foi gerado.",
            "meu-notebook.txt"),
        new(ReportExportKind.DiagnosticPack, "Pacote de diagnóstico",
            "Versão do programa, falhas recentes e registros — para pedir ajuda.",
            "diagnostico.txt"),
    };

    /// <summary>Nome do arquivo do pacote, com data e hora locais.</summary>
    internal static string BundleFileName(DateTime when) =>
        FormattableString.Invariant(
            $"reset-explode-relatorios-{when:yyyy-MM-dd-HHmm}.zip");

    /// <summary>
    /// Plano do pacote: os itens disponíveis, na ordem do catálogo.
    /// Item sem conteúdo ainda (sessão não gravada, análise não
    /// concluída) fica de fora e é nomeado no resumo — nunca entra
    /// arquivo vazio fingindo ser export.
    /// </summary>
    internal static IReadOnlyList<ReportExportItem> BundlePlan(
        IReadOnlyDictionary<ReportExportKind, bool>? available)
    {
        var plan = new List<ReportExportItem>();
        foreach (ReportExportItem item in Catalog)
            if (available != null &&
                available.TryGetValue(item.Kind, out bool ok) && ok)
                plan.Add(item);
        return plan;
    }

    /// <summary>Itens do catálogo que ficaram fora do pacote.</summary>
    internal static IReadOnlyList<ReportExportItem> BundleSkipped(
        IReadOnlyDictionary<ReportExportKind, bool>? available)
    {
        var skipped = new List<ReportExportItem>();
        foreach (ReportExportItem item in Catalog)
            if (available == null ||
                !available.TryGetValue(item.Kind, out bool ok) || !ok)
                skipped.Add(item);
        return skipped;
    }

    /// <summary>
    /// Resumo honesto depois de exportar o pacote: quantos arquivos
    /// entraram e, havendo, quais ficaram de fora e por quê.
    /// </summary>
    internal static string BundleSummary(
        IReadOnlyList<ReportExportItem> included,
        IReadOnlyList<ReportExportItem> skipped)
    {
        if (included.Count == 0)
            return "Nada para juntar ainda: use primeiro as páginas do " +
                   "programa e volte aqui.";
        string text = included.Count == 1
            ? "Pacote salvo com 1 arquivo."
            : $"Pacote salvo com {included.Count} arquivos.";
        if (skipped.Count > 0)
            text += " Ficou de fora (ainda não existe): " +
                    string.Join(", ", skipped.Select(i => i.Title)) + ".";
        return text;
    }

    /// <summary>O export aparece no modo Low? Sessao de jogo e
    /// resumo do episodio apontam para paginas fora do mapa do Low
    /// (gargalo e overclock): no Low, o item individual nao navega
    /// para fora e o pacote nao inclui esses arquivos.</summary>
    internal static bool ExportVisibleInLow(ReportExportKind kind) => kind switch
    {
        ReportExportKind.BottleneckCsv => LowMode.IsPageVisible("PageBottleneck"),
        ReportExportKind.EpisodeSummary => LowMode.IsPageVisible("PageOc"),
        _ => true,
    };

    /// <summary>O export entra no pacote "exportar tudo"? Precisa
    /// existir conteudo e, so no modo Low, ser visivel nele. Fora do
    /// Low, sessao de jogo e resumo do episodio entram quando existem
    /// (a correcao do C-19 condicionava ao Low sem querer e os dois
    /// nunca entravam, nem no modo completo).</summary>
    internal static bool ExportIncludedInBundle(
        ReportExportKind kind, bool lowModeEnabled, bool contentAvailable) =>
        contentAvailable &&
        (!lowModeEnabled || ExportVisibleInLow(kind));

    /// <summary>Texto de estado de um export individual na lista.</summary>
    internal static string ItemStateText(bool available) =>
        available ? "" : "Ainda não existe — use a página dele primeiro.";
}


