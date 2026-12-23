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
            "atualizacao" => "atualizações",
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
    /// Métricas do evento em uma linha, em ordem de chave, com o
    /// RÓTULO humano da métrica ("Benchmark de CPU — vários núcleos:
    /// 12.345 pontos"): a chave crua nunca é texto de tela (Frente P,
    /// padrão P-H1a do Antes/Depois) — métrica sem rótulo fechado em
    /// <see cref="TryMetricLabel"/> não gera trecho, some da linha;
    /// vazio quando não há métrica finita com rótulo.
    /// </summary>
    internal static string MetricsText(
        IReadOnlyDictionary<string, double>? metrics, CultureInfo culture)
    {
        if (metrics == null) return "";
        var parts = new List<string>();
        foreach (var m in metrics
            .Where(m => !string.IsNullOrWhiteSpace(m.Key) && double.IsFinite(m.Value))
            .OrderBy(m => m.Key, StringComparer.OrdinalIgnoreCase))
        {
            if (!TryMetricLabel(m.Key, out string label, out string unit)) continue;
            // Valor e unidade inseparaveis na quebra de linha (U+00A0):
            // o espaco comum deixava "279,8" / "Mbps" em linhas
            // separadas na tela (rodizio de 2026-12-22, 23:57).
            parts.Add($"{label}: {m.Value.ToString("N0", culture)}\u00A0{unit}");
        }
        return string.Join(" · ", parts);
    }

    /// <summary>
    /// Mapa chave comparável -> (rótulo, unidade) da linha do
    /// Antes/Depois (spec da Onda Refação, Blocos H-A/H-B): a chave
    /// crua NUNCA é texto de tela — chave comparável fora do mapa não
    /// gera linha, e sem unidade na tabela também não (R3). A lista de
    /// unidades é fechada: ms, %, Mbps, MB/s, µs, °C, FPS, pontos,
    /// IOPS (A3). Padrões de disco por sufixo (A6: disco:*:&lt;sufixo&gt;,
    /// IOPS no fim da chave, sem ":"); o prefixo da unidade de disco
    /// nunca é exibido. Os três IOPS têm rótulos distintos (A2).
    /// </summary>
    internal static bool TryMetricLabel(string? key, out string label, out string unit)
    {
        label = ""; unit = "";
        string k = (key ?? "").Trim().ToLowerInvariant();
        switch (k)
        {
            case "rede:pingroteadorms": label = "Ping até o roteador"; unit = "ms"; return true;
            case "rede:jitterroteadorms": label = "Variação do ping (roteador)"; unit = "ms"; return true;
            case "rede:perdaroteadorpct": label = "Perda de pacotes (roteador)"; unit = "%"; return true;
            case "rede:pinginternetms": label = "Ping até a internet"; unit = "ms"; return true;
            case "rede:jitterinternetms": label = "Variação do ping (internet)"; unit = "ms"; return true;
            case "rede:perdainternetpct": label = "Perda de pacotes (internet)"; unit = "%"; return true;
            case "rede:dnsms": label = "Tempo de resposta do DNS"; unit = "ms"; return true;
            case "rede:downloadmbps": label = "Velocidade de download"; unit = "Mbps"; return true;
            case "rede:uploadmbps": label = "Velocidade de envio"; unit = "Mbps"; return true;
            case "rede:latenciasobcargams": label = "Latência sob carga"; unit = "ms"; return true;
            case "jogo:fpsmedio": label = "FPS médio do jogo"; unit = "FPS"; return true;
            case "jogo:fpsminimo": label = "FPS mínimo do jogo"; unit = "FPS"; return true;
            case "jogo:tempmaxgpuc": label = "Temperatura máxima da GPU no jogo"; unit = "°C"; return true;
            case "jogo:tempmaxcpuc": label = "Temperatura máxima da CPU no jogo"; unit = "°C"; return true;
            case "multi": label = "Benchmark de CPU — vários núcleos"; unit = "pontos"; return true;
            case "single": label = "Benchmark de CPU — um núcleo"; unit = "pontos"; return true;
        }
        if (k.StartsWith("disco:", StringComparison.Ordinal))
        {
            if (k.EndsWith(":seqleiturambs", StringComparison.Ordinal)) { label = "Leitura sequencial do disco"; unit = "MB/s"; return true; }
            if (k.EndsWith(":seqescritambs", StringComparison.Ordinal)) { label = "Escrita sequencial do disco"; unit = "MB/s"; return true; }
            if (k.EndsWith(":leitura4kq1iops", StringComparison.Ordinal)) { label = "Operações por segundo — leitura 4K (fila 1)"; unit = "IOPS"; return true; }
            if (k.EndsWith(":escrita4kq1iops", StringComparison.Ordinal)) { label = "Operações por segundo — escrita 4K (fila 1)"; unit = "IOPS"; return true; }
            if (k.EndsWith(":leitura4kq8iops", StringComparison.Ordinal)) { label = "Operações por segundo — leitura 4K (fila 8)"; unit = "IOPS"; return true; }
            if (k.EndsWith(":latencialeituraus", StringComparison.Ordinal)) { label = "Latência de leitura do disco"; unit = "µs"; return true; }
            if (k.EndsWith(":latenciaescritaus", StringComparison.Ordinal)) { label = "Latência de escrita do disco"; unit = "µs"; return true; }
            return false;
        }
        if (k.StartsWith("score:", StringComparison.Ordinal))
        {
            unit = "pontos";
            string resto = k["score:".Length..];
            switch (resto)
            {
                case "gpu": label = "Benchmark — Cena de jogo (GPU)"; return true;
                case "sim": label = "Benchmark — Simulação de jogo"; return true;
                case "mem": label = "Benchmark — Memória e carregamento"; return true;
                case "oc": label = "Benchmark — Verificação de estabilidade"; return true;
                case "disk": label = "Benchmark de disco"; return true;
            }
            string[] partes = resto.Split(':');
            // score:gpu:<altura> — a altura entra como "<altura>p".
            if (partes.Length == 2 && partes[0] == "gpu" && EhAltura(partes[1]))
            { label = $"Benchmark — Cena de jogo (GPU) {partes[1]}p"; return true; }
            // score:disk:<letra> — a letra da unidade não é exibida.
            if (partes.Length == 2 && partes[0] == "disk" && partes[1].Length == 1)
            { label = "Benchmark de disco"; return true; }
            // score:rt:<preset>:<altura> — preset SOMENTE conhecido
            // (normal/alta/extrema, os nomes de RtPresetName); preset
            // fora da lista não ganha rótulo derivado nem emprestado
            // (P-H2: RtPresetName segue intocado nesta frente).
            if (partes.Length == 3 && partes[0] == "rt" && EhAltura(partes[2]) &&
                (partes[1] is "normal" or "alta" or "extrema"))
            { label = $"Benchmark — Ray tracing {BenchHistoryPresentation.RtPresetName(partes[1])} {partes[2]}p"; return true; }
            return false;
        }
        return false;
    }

    /// <summary>Altura de benchmark ("1080", "2160"): só dígitos.</summary>
    private static bool EhAltura(string texto) =>
        texto.Length > 0 && texto.All(char.IsDigit);

    internal static List<ComparisonRow> ComparisonRows(
        IReadOnlyList<MetricComparison> comparisons, CultureInfo? culture = null)
    {
        CultureInfo c = culture ?? CultureInfo.CurrentCulture;
        var rows = new List<ComparisonRow>();
        foreach (var x in comparisons)
        {
            if (!double.IsFinite(x.Current) || !double.IsFinite(x.MedianPrevious)) continue;
            // Sem rótulo no mapa, chave COMPARÁVEL não gera linha
            // (A7): a chave crua nunca vira título nem detalhe, nem
            // com o título do evento vazio — o fallback "? x.Key" foi
            // eliminado. Chave NÃO comparável não chega aqui em
            // produção (ComparisonRows só recebe a saída de
            // CompareAll, que só emite comparáveis); para ela a linha
            // segue com o título do evento e sem unidade — é o que
            // mantém verde e intocado o teste do veredito (G-H7),
            // que usa chaves sintéticas fora do conjunto comparável.
            string unit = "";
            if (!TryMetricLabel(x.Key, out string label, out string mappedUnit))
            {
                if (HistoryComparison.IsComparableKey(x.Key)) continue;
                if (string.IsNullOrWhiteSpace(x.Title)) continue;
                label = x.Title;
            }
            else unit = mappedUnit;
            // Sem base percentual (mediana zero), o veredito sai dos
            // valores: 0 -> 50 em perda é "piorou", nunca "igual".
            // Régua preservada (H7): a de ComparisonRows +
            // LowerIsBetter, com o terceiro estado "praticamente
            // igual" — NÃO é a régua do alerta de regressão (H7).
            string verdict = x.DeltaPercentOrNull is { } delta
                ? Math.Abs(Math.Round(delta, 1, MidpointRounding.AwayFromZero)) < 1
                    ? "praticamente igual"
                    : (delta > 0) != x.LowerIsBetter ? "melhorou" : "piorou"
                : x.Current == x.MedianPrevious ? "praticamente igual"
                : (x.Current > x.MedianPrevious) != x.LowerIsBetter
                    ? "melhorou" : "piorou";
            // Valor e unidade inseparaveis na quebra de linha (U+00A0),
            // como em MetricsText: sem isso o Antes/Depois quebrava
            // "279,8" / "Mbps" em linhas separadas.
            string atual = unit.Length > 0
                ? $"{x.Current.ToString("N1", c)}\u00A0{unit}" : x.Current.ToString("N1", c);
            string anterior = unit.Length > 0
                ? $"{x.MedianPrevious.ToString("N1", c)}\u00A0{unit}" : x.MedianPrevious.ToString("N1", c);
            // R1: base de 1 amostra é "valor anterior", nunca
            // "mediana", e não tem delta % — só os valores absolutos
            // com unidade (R3). Delta % só com 2+ amostras.
            bool umaAmostra = x.PreviousSamples <= 1;
            string detail =
                $"atual {atual} em {x.TimestampUtc.ToLocalTime():dd/MM/yyyy} · " +
                (umaAmostra
                    ? $"valor anterior {anterior} ({PluralText.Count(x.PreviousSamples, "amostra", "amostras")}, " +
                      $"última em {x.PreviousTimestampUtc.ToLocalTime():dd/MM/yyyy})"
                    : $"mediana anterior {anterior} ({PluralText.Count(x.PreviousSamples, "amostra", "amostras")}, " +
                      $"última em {x.PreviousTimestampUtc.ToLocalTime():dd/MM/yyyy})");
            if (!umaAmostra)
            {
                // R2/A5: delta gigante (|delta| > 999%) ou sem base
                // percentual (mediana zero) vira valores absolutos
                // "de X para Y" com unidade — sem % e sem o texto
                // "sem base percentual (mediana zero)".
                if (x.DeltaPercentOrNull is { } d && Math.Abs(d) <= 999)
                    detail += $" · {FiniteText.SignedDelta(d, 1, "N1", c)}%";
                else
                    detail += $" · de {anterior} para {atual}";
            }
            rows.Add(new ComparisonRow(
                label,
                detail,
                x.LowerIsBetter ? $"Menor é melhor · {verdict}" : $"Maior é melhor · {verdict}"));
        }
        return rows;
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

