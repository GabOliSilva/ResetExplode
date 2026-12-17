using System.Globalization;

namespace ResetExplode;

/// <summary>Linha exibida na lista do histórico (pública para o binding da janela).</summary>
public sealed record HistoryRow(string When, string Category, string Title, string Summary, string Severity, string Metrics = "")
{
    public string Headline => $"{When} · {Category.ToUpperInvariant()} · {Severity.ToUpperInvariant()}";
}

/// <summary>Linha antes/depois exibida na página de histórico.</summary>
public sealed record ComparisonRow(string Title, string Detail, string Direction);

/// <summary>
/// Apresentação pura da página de histórico: filtro por categoria, texto de
/// resumo, linhas exibidas e nome do item de navegação de uma recomendação.
/// Sem UI: a janela só busca os eventos e aplica o resultado.
/// </summary>
internal static class HistoryPresentation
{
    /// <summary>Máximo de eventos exibidos de uma vez na página.</summary>
    internal const int MaxShown = 100;

    /// <summary>
    /// Eventos exibidos: todos (até <see cref="MaxShown"/>) ou só os da
    /// categoria pedida, sem diferenciar maiúsculas. Categoria vazia ou
    /// só com espaços equivale a "todas".
    /// </summary>
    internal static IReadOnlyList<HistoryEvent> Filter(IReadOnlyList<HistoryEvent> all, string? category)
    {
        if (string.IsNullOrWhiteSpace(category))
            return all.Take(MaxShown).ToList();
        string wanted = category.Trim();
        return all.Where(e => e.Category.Equals(wanted, StringComparison.OrdinalIgnoreCase))
                  .Take(MaxShown).ToList();
    }

    /// <summary>Rotulo legivel da categoria do filtro: a Tag interna
    /// dos botoes ("diagnostico", "otimizacao") nao e texto para a
    /// tela nem para o leitor de tela. Slug fora do mapa cai no
    /// generico, nunca no codigo cru.</summary>
    internal static string? CategoryLabel(string? category)
    {
        string raw = (category ?? "").Trim();
        if (raw.Length == 0) return null;
        // Categorias gravadas por eventos fora dos botoes (ex.: "rede")
        // ja sao palavra legivel e passam; so os slugs dos botoes,
        // sem acento e no singular, ganham o rotulo da tela.
        return raw.ToLowerInvariant() switch
        {
            "benchmark" => "benchmarks",
            "diagnostico" => "diagnósticos",
            "jogo" => "jogos",
            "relatorio" => "relatórios",
            "otimizacao" => "otimizações",
            "sistema" => "sistema",
            _ => raw
        };
    }

    /// <summary>Texto de resumo acima da lista, com aviso de leitura quando houver.</summary>
    internal static string Summary(int total, int shown, string? category, string? warning)
    {
        string text = total == 0
            ? "Nenhum evento registrado ainda. Benchmarks, relatórios, diagnósticos e verificações passarão a aparecer aqui."
            : shown == 0 && CategoryLabel(category) is { } vazioLabel
            ? $"Nenhum evento da categoria {vazioLabel} ainda. Escolha outra categoria para ver {PluralText.Count(total, "evento", "eventos")} do histórico."
            : shown == 0
            ? "Nenhum evento para mostrar com este filtro."
            : $"{PluralText.Count(total, "evento", "eventos")} no histórico local · mostrando {shown} {PluralText.Word(shown, "mais recente", "mais recentes")}" +
              (CategoryLabel(category) is { } label ? $" da categoria {label}." : ".");
        if (warning is { Length: > 0 })
            text += " " + warning;
        return text;
    }

    /// <summary>Converte eventos em linhas, com a data no fuso local.</summary>
    internal static List<HistoryRow> Rows(
        IReadOnlyList<HistoryEvent> events, CultureInfo? culture = null) =>
        events.Select(e => new HistoryRow(
            e.TimestampUtc.ToLocalTime().ToString("dd/MM/yyyy HH:mm", CultureInfo.CurrentCulture),
            e.Category,
            e.Title,
            e.Summary,
            e.Severity,
            MetricsText(e.Metrics, culture ?? CultureInfo.CurrentCulture))).ToList();

    /// <summary>
    /// Métricas do evento em uma linha ("multi: 12.345 · single: 678"),
    /// em ordem de chave; vazio quando não há métrica finita.
    /// </summary>
    internal static string MetricsText(
        IReadOnlyDictionary<string, double>? metrics, CultureInfo culture) =>
        metrics == null
            ? ""
            : string.Join(" · ", metrics
                .Where(m => !string.IsNullOrWhiteSpace(m.Key) && double.IsFinite(m.Value))
                .OrderBy(m => m.Key, StringComparer.OrdinalIgnoreCase)
                .Select(m => $"{m.Key}: {m.Value.ToString("N0", culture)}"));

    internal static List<ComparisonRow> ComparisonRows(
        IReadOnlyList<MetricComparison> comparisons, CultureInfo? culture = null)
    {
        CultureInfo c = culture ?? CultureInfo.CurrentCulture;
        return comparisons
            .Where(x => double.IsFinite(x.Current) && double.IsFinite(x.MedianPrevious))
            .Select(x =>
        {
            // Sem base percentual (mediana zero), o veredito sai dos
            // valores: 0 -> 50 em perda é "piorou", nunca "igual".
            string verdict = x.DeltaPercentOrNull is { } delta
                ? Math.Abs(Math.Round(delta, 1, MidpointRounding.AwayFromZero)) < 1
                    ? "praticamente igual"
                    : (delta > 0) != x.LowerIsBetter ? "melhorou" : "piorou"
                : x.Current == x.MedianPrevious ? "praticamente igual"
                : (x.Current > x.MedianPrevious) != x.LowerIsBetter
                    ? "melhorou" : "piorou";
            string detail =
                $"{x.Key} · atual {x.Current.ToString("N1", c)} em " +
                $"{x.TimestampUtc.ToLocalTime():dd/MM/yyyy} · mediana anterior " +
                $"{x.MedianPrevious.ToString("N1", c)} ({PluralText.Count(x.PreviousSamples, "amostra", "amostras")}, " +
                $"última em {x.PreviousTimestampUtc.ToLocalTime():dd/MM/yyyy})" +
                (x.DeltaPercentOrNull is { } d
                    ? $" · {FiniteText.SignedDelta(d, 1, "N1", c)}%"
                    : " · sem base percentual (mediana zero)");
            return new ComparisonRow(
                string.IsNullOrWhiteSpace(x.Title) ? x.Key : x.Title,
                detail,
                x.LowerIsBetter ? $"Menor é melhor · {verdict}" : $"Maior é melhor · {verdict}");
        }).ToList();
    }

    /// <summary>
    /// Nome do item de navegação ("Nav...") correspondente à página
    /// ("Page...") de uma recomendação; nulo quando a etiqueta não segue
    /// o padrão, para a janela ignorar em vez de quebrar.
    /// </summary>
    internal static string? NavNameFor(string? pageTag) =>
        pageTag is { Length: > 4 } && pageTag.StartsWith("Page", StringComparison.Ordinal)
            ? "Nav" + pageTag[4..]
            : null;
}
