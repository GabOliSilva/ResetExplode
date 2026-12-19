using System.Globalization;

namespace ResetExplode;

/// <summary>Recomendação acionável derivada somente de dados locais já registrados.</summary>
public sealed record Recommendation(
    int Priority,
    string Title,
    string Detail,
    string ActionLabel,
    string PageTag)
{
    /// <summary>
    /// Nome falado do botão de ação: o rótulo visível se repete entre
    /// recomendações ("Abrir checklist de energia" aparece várias
    /// vezes), então o leitor de tela ouve também o título do item.
    /// </summary>
    public string AccessibleActionLabel =>
        string.IsNullOrWhiteSpace(Title) ? ActionLabel
        : $"{ActionLabel}: {Title}";

    public string PriorityLabel => Priority switch
    {
        >= 90 => "URGENTE",
        >= 70 => "IMPORTANTE",
        >= 40 => "RECOMENDADO",
        _ => "OPCIONAL",
    };
}

/// <summary>
/// Central de recomendações determinística e testável.
/// Não inventa diagnóstico: cada item nasce de um evento do histórico ou da ausência dele.
/// </summary>
public static class RecommendationEngine
{
    public static IReadOnlyList<Recommendation> Build(
        IReadOnlyList<HistoryEvent> events,
        DateTimeOffset? nowUtc = null,
        CultureInfo? culture = null,
        IReadOnlyList<PowerExperimentRun>? powerRuns = null,
        TimeSpan? medianIntervalBefore = null)
    {
        DateTimeOffset now = (nowUtc ?? DateTimeOffset.UtcNow).ToUniversalTime();
        CultureInfo fmt = culture ?? CultureInfo.CurrentCulture;
        var result = new List<Recommendation>();

        // Janela fechada: evento no futuro (relógio errado, arquivo editado
        // à mão) não é "recente" nem cobre lacuna; tolerância de 5 min para
        // pequena diferença de relógio.
        bool Recent(HistoryEvent e, int days) =>
            e.TimestampUtc >= now.AddDays(-days) && e.TimestampUtc <= now.AddMinutes(5);

        // Experimento datado no futuro (relógio errado, histórico
        // importado) não suprime recomendação urgente: mesmo teto
        // de tolerância dos eventos recentes.
        bool ExperimentAfter(DateTimeOffset moment, bool strictly) => events.Any(e =>
            e.TimestampUtc <= now.AddMinutes(5)
            && (strictly ? e.TimestampUtc > moment : e.TimestampUtc >= moment)
            && e.Title.StartsWith("Experimento de energia:", StringComparison.Ordinal));

        var errors = events
            .Where(e => string.Equals(e.Severity, "erro", StringComparison.OrdinalIgnoreCase)
                        && Recent(e, 7))
            .OrderByDescending(e => e.TimestampUtc)
            .ToList();
        HistoryEvent? recentError = errors.FirstOrDefault();
        if (recentError != null)
        {
            string repeat = errors.Count > 1
                ? $"{errors.Count} erros nos últimos 7 dias. Mais recente: "
                : "";
            result.Add(new Recommendation(
                95,
                "Investigar erro recente",
                $"{repeat}{recentError.Title}: {recentError.Summary}",
                "Abrir diagnóstico",
                PageFor(recentError.Category)));
        }

        // Regressão de desempenho: última medição comparável bem abaixo da
        // mediana das anteriores. É heurística de comparação, sem causa
        // inventada: o texto manda medir de novo antes de concluir.
        // Rajada de desligamentos sem experimento registrado depois do
        // diagnóstico: o próximo passo é o checklist experimental, não
        // trocar peça no escuro.
        HistoryEvent? shutdownDiagnosis = events
            .Where(e => e.Title.Equals(GuidedDiagnosis.HistoryTitle, StringComparison.Ordinal)
                        && Recent(e, 30)
                        && ((e.Metrics.TryGetValue("max24h", out double max24) && max24 >= 3)
                            || (e.Metrics.TryGetValue("episodios", out double episodios)
                                && episodios >= 3)))
            .OrderByDescending(e => e.TimestampUtc)
            .FirstOrDefault();
        if (shutdownDiagnosis != null
            && !ExperimentAfter(shutdownDiagnosis.TimestampUtc, strictly: false))
        {
            result.Add(new Recommendation(
                90,
                "Começar o checklist experimental de energia",
                "O diagnóstico guiado registrou desligamentos abruptos repetidos e ainda " +
                "não há experimento registrado depois dele. Mude uma variável por vez " +
                "(backup, conectores, tomada, ventoinhas, cabo PCIe) e registre o desfecho " +
                "antes de trocar qualquer peça.",
                "Abrir checklist de energia",
                "PageOc"));
        }

        // Janela de observação do checklist: vencida pede o desfecho;
        // em andamento só lembra o prazo, sem concluir nada.
        ObservationState? observation = powerRuns == null
            ? null : ObservationWindow.Current(powerRuns, now, medianIntervalBefore);
        if (observation is { Due: true })
        {
            result.Add(new Recommendation(
                85,
                "Registrar o desfecho do passo em observação",
                $"O passo '{observation.Step.Title}' está em teste desde " +
                $"{observation.StartedAt.ToLocalTime().ToString("dd/MM HH:mm", fmt)} e a janela " +
                "mínima de observação venceu. Rode o diagnóstico guiado e registre o " +
                "desfecho no checklist: sem corte no período é indício de melhora, " +
                "não prova de causa.",
                "Abrir checklist de energia",
                "PageOc"));
        }
        else if (observation != null)
        {
            result.Add(new Recommendation(
                35,
                "Passo do checklist em observação",
                $"O passo '{observation.Step.Title}' está em teste; faltam " +
                // Teto na casa exibida: faltando 2,4 min não exibe
                // "faltam 0 h" com a janela ainda não vencida.
                $"{(Math.Ceiling(observation.Remaining.TotalHours * 10) / 10).ToString("0.#", fmt)} h para a janela " +
                "mínima. Use o PC normalmente, sem forçar carga para confirmar, e " +
                "registre se cortar.",
                "Abrir checklist de energia",
                "PageOc"));
        }

        MetricComparison? regression = HistoryComparison.WorstRegression(events, now);
        if (regression != null)
        {
            result.Add(new Recommendation(
                80,
                "Desempenho caiu desde as medições anteriores",
                $"{regression.Title}: {regression.Current.ToString("N0", fmt)} agora, " +
                $"mediana de {regression.MedianPrevious.ToString("N0", fmt)} nas " +
                $"{regression.PreviousSamples} medições anteriores comparáveis " +
                $"({regression.DeltaPercent.ToString("0.#", fmt)}%). Pode ser variação, " +
                "temperatura ou programa em segundo plano: rode o mesmo benchmark de novo, " +
                "nas mesmas condições, antes de concluir que algo piorou.",
                "Abrir Benchmark",
                "PageBench"));
        }

        // Sessão interrompida recuperada: o próximo passo é ver/exportar
        // a assinatura no Histórico (não a página de Gargalo genérica),
        // e só some quando um experimento é registrado depois dela.
        HistoryEvent? interruptedSession = events
            .Where(e => e.Title.Equals(
                        "Sessão de sensores interrompida recuperada",
                        StringComparison.Ordinal)
                        && Recent(e, 7))
            .OrderByDescending(e => e.TimestampUtc)
            .FirstOrDefault();
        if (interruptedSession != null
            && !ExperimentAfter(interruptedSession.TimestampUtc, strictly: true))
        {
            result.Add(new Recommendation(
                88,
                "Examinar a sessão interrompida recuperada",
                "Uma gravação de sensores foi interrompida (corte ou travamento) " +
                "e recuperada da caixa-preta. Abra o Histórico para ver a " +
                "assinatura do episódio, exportar o CSV e, se ainda não fez, " +
                "registrar o próximo passo no checklist experimental de energia.",
                "Abrir Histórico",
                "PageHistory"));
        }

        var warnings = events
            .Where(e => string.Equals(e.Severity, "aviso", StringComparison.OrdinalIgnoreCase)
                        && Recent(e, 14))
            .OrderByDescending(e => e.TimestampUtc)
            .ToList();
        // Aviso da mesma área do erro já está coberto por ele; o aviso
        // avaliado é o mais recente de OUTRA área (antes só o primeiro da
        // lista era olhado e, sendo da área do erro, um segundo aviso de
        // outra área nunca virava recomendação). O aviso que é a própria
        // sessão interrompida também é pulado: ele já tem recomendação
        // própria acima.
        HistoryEvent? recentWarning = warnings.FirstOrDefault(w =>
            !(interruptedSession != null
              && w.TimestampUtc == interruptedSession.TimestampUtc
              && w.Title == interruptedSession.Title)
            && (recentError == null
                || !string.Equals(w.Category, recentError.Category,
                    StringComparison.OrdinalIgnoreCase)));
        if (recentWarning != null)
        {
            string repeat = warnings.Count > 1
                ? $"{warnings.Count} avisos nos últimos 14 dias. Mais recente: "
                : "";
            result.Add(new Recommendation(
                75,
                "Revisar aviso recente",
                $"{repeat}{recentWarning.Title}: {recentWarning.Summary}",
                "Ver área relacionada",
                PageFor(recentWarning.Category)));
        }

        if (!events.Any(e => string.Equals(e.Category, "benchmark", StringComparison.OrdinalIgnoreCase)
                             && Recent(e, 30)))
        {
            result.Add(new Recommendation(
                55,
                "Criar uma linha de base de desempenho",
                "Nenhum benchmark foi registrado nos últimos 30 dias. Uma medição atual facilita comparar antes/depois de ajustes e upgrades.",
                "Abrir Benchmark",
                "PageBench"));
        }

        if (!events.Any(e => string.Equals(e.Category, "relatorio", StringComparison.OrdinalIgnoreCase)
                             && Recent(e, 30)))
        {
            result.Add(new Recommendation(
                45,
                "Exportar um relatório anonimizado",
                "Nenhum relatório foi registrado nos últimos 30 dias. O relatório ajuda a comparar o PC ao longo do tempo sem expor nome da máquina ou séries.",
                "Abrir Discos e relatório",
                "PageComponents"));
        }

        if (!events.Any(e => string.Equals(e.Category, "diagnostico", StringComparison.OrdinalIgnoreCase)
                             && Recent(e, 14)))
        {
            result.Add(new Recommendation(
                40,
                "Rodar um diagnóstico periódico",
                "Nenhum diagnóstico foi registrado nos últimos 14 dias. Verifique gargalo, discos e estabilidade para manter o histórico útil.",
                "Abrir Gargalo",
                "PageBottleneck"));
        }

        if (result.Count == 0)
        {
            result.Add(new Recommendation(
                10,
                "Nada pendente pelo histórico",
                "Os registros recentes não indicam erro, aviso ou lacuna importante. Continue usando o PC e o histórico seguirá aprendendo com eventos reais.",
                "Voltar à visão geral",
                "PageDash"));
        }

        return result
            .OrderByDescending(r => r.Priority)
            .ThenBy(r => r.Title, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    private static string PageFor(string? category) => (category ?? "").ToLowerInvariant() switch
    {
        "benchmark" => "PageBench",
        "jogo" => "PageBottleneck",
        "otimizacao" => "PageOptimize",
        "relatorio" => "PageComponents",
        "diagnostico" => "PageBottleneck",
        _ => "PageDash",
    };
}

