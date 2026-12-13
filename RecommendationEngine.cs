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
        CultureInfo? culture = null)
    {
        DateTimeOffset now = (nowUtc ?? DateTimeOffset.UtcNow).ToUniversalTime();
        CultureInfo fmt = culture ?? CultureInfo.CurrentCulture;
        var result = new List<Recommendation>();

        // Janela fechada: evento no futuro (relógio errado, arquivo editado
        // à mão) não é "recente" nem cobre lacuna; tolerância de 5 min para
        // pequena diferença de relógio.
        bool Recent(HistoryEvent e, int days) =>
            e.TimestampUtc >= now.AddDays(-days) && e.TimestampUtc <= now.AddMinutes(5);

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

        var warnings = events
            .Where(e => string.Equals(e.Severity, "aviso", StringComparison.OrdinalIgnoreCase)
                        && Recent(e, 14))
            .OrderByDescending(e => e.TimestampUtc)
            .ToList();
        HistoryEvent? recentWarning = warnings.FirstOrDefault();
        // Aviso da mesma área do erro já está coberto por ele; aviso de outra
        // área continua visível.
        if (recentWarning != null
            && (recentError == null
                || !string.Equals(recentWarning.Category, recentError.Category,
                    StringComparison.OrdinalIgnoreCase)))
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
                "PageDisks"));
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
        "relatorio" => "PageDisks",
        "diagnostico" => "PageBottleneck",
        _ => "PageDash",
    };
}

