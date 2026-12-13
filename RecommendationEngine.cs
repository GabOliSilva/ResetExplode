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
        DateTimeOffset? nowUtc = null)
    {
        DateTimeOffset now = (nowUtc ?? DateTimeOffset.UtcNow).ToUniversalTime();
        var result = new List<Recommendation>();

        HistoryEvent? recentError = events
            .Where(e => string.Equals(e.Severity, "erro", StringComparison.OrdinalIgnoreCase)
                        && e.TimestampUtc >= now.AddDays(-7))
            .OrderByDescending(e => e.TimestampUtc)
            .FirstOrDefault();
        if (recentError != null)
        {
            result.Add(new Recommendation(
                95,
                "Investigar erro recente",
                $"{recentError.Title}: {recentError.Summary}",
                "Abrir diagnóstico",
                PageFor(recentError.Category)));
        }

        HistoryEvent? recentWarning = events
            .Where(e => string.Equals(e.Severity, "aviso", StringComparison.OrdinalIgnoreCase)
                        && e.TimestampUtc >= now.AddDays(-14))
            .OrderByDescending(e => e.TimestampUtc)
            .FirstOrDefault();
        if (recentWarning != null && recentError == null)
        {
            result.Add(new Recommendation(
                75,
                "Revisar aviso recente",
                $"{recentWarning.Title}: {recentWarning.Summary}",
                "Ver área relacionada",
                PageFor(recentWarning.Category)));
        }

        if (!events.Any(e => string.Equals(e.Category, "benchmark", StringComparison.OrdinalIgnoreCase)
                             && e.TimestampUtc >= now.AddDays(-30)))
        {
            result.Add(new Recommendation(
                55,
                "Criar uma linha de base de desempenho",
                "Nenhum benchmark foi registrado nos últimos 30 dias. Uma medição atual facilita comparar antes/depois de ajustes e upgrades.",
                "Abrir Benchmark",
                "PageBench"));
        }

        if (!events.Any(e => string.Equals(e.Category, "relatorio", StringComparison.OrdinalIgnoreCase)
                             && e.TimestampUtc >= now.AddDays(-30)))
        {
            result.Add(new Recommendation(
                45,
                "Exportar um relatório anonimizado",
                "Nenhum relatório foi registrado nos últimos 30 dias. O relatório ajuda a comparar o PC ao longo do tempo sem expor nome da máquina ou séries.",
                "Abrir Discos e relatório",
                "PageDisks"));
        }

        if (!events.Any(e => string.Equals(e.Category, "diagnostico", StringComparison.OrdinalIgnoreCase)
                             && e.TimestampUtc >= now.AddDays(-14)))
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

