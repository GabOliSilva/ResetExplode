using System.Globalization;
using System.Text.Json;

namespace ResetExplode;

/// <summary>Uma métrica numérica lida de um relatório JSON importado.</summary>
internal sealed record ImportedMetric(string Key, string Title, double Value, bool LowerIsBetter);

/// <summary>
/// Relatório de outro PC (ou de antes de um upgrade) lido em modo somente
/// leitura para comparar lado a lado, sem mesclar nada no histórico local.
/// </summary>
internal sealed record ImportedReport(
    string GeneratedAt, string AppVersion, IReadOnlyList<ImportedMetric> Metrics);

/// <summary>Linha da comparação entre este PC e o relatório importado.</summary>
internal sealed record ReportCompareRow(
    string Key, string Title, double? Local, double? Other,
    double? DeltaPercent, string Verdict);

/// <summary>
/// Leitura defensiva do relatório JSON (esquema 1) e comparação pura das
/// métricas numéricas (<c>comparacoes</c>). Arquivo de fora é hostil até
/// prova em contrário: teto de tamanho e de itens, esquema exato, números
/// finitos e a mesma higienização de privacidade da exportação — título ou
/// valor com MAC/serial/IP local não entra nem para exibição.
/// </summary>
internal static class ReportComparison
{
    internal const int MaxJsonChars = 2_000_000;
    internal const int MaxMetrics = 200;
    internal const int MaxTextChars = 300;

    /// <summary>
    /// Lê o relatório importado; devolve null com o motivo em
    /// <paramref name="error"/> quando o arquivo não serve.
    /// </summary>
    internal static ImportedReport? Parse(string? json, out string error)
    {
        error = "";
        if (string.IsNullOrWhiteSpace(json)) { error = "O arquivo está vazio."; return null; }
        if (json.Length > MaxJsonChars) { error = "O arquivo é grande demais para um relatório."; return null; }
        JsonDocument doc;
        try { doc = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = 32 }); }
        catch (JsonException) { error = "O arquivo não é um relatório JSON válido."; return null; }
        using (doc)
        {
            JsonElement root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty("esquema", out JsonElement schema)
                || schema.ValueKind != JsonValueKind.Number
                || !schema.TryGetInt32(out int version) || version != 1)
            {
                error = "O arquivo não é um relatório do RESET EXPLODE (esquema 1).";
                return null;
            }
            // Metadados também são exibidos/anunciados: só entram no
            // formato exato que o próprio programa grava; caminho, MAC
            // ou e-mail disfarçados nesses campos viram ausência.
            string generatedAt = DateTime.TryParseExact(
                Text(root, "gerado_em"), "s", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out DateTime parsed)
                ? parsed.ToString("s", CultureInfo.InvariantCulture) : "";
            string rawVersion = Text(root, "versao_do_programa");
            string appVersion = System.Text.RegularExpressions.Regex.IsMatch(
                rawVersion, @"^\d+(\.\d+){1,3}$") ? rawVersion : "";
            var metrics = new List<ImportedMetric>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            if (root.TryGetProperty("comparacoes", out JsonElement list)
                && list.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement item in list.EnumerateArray())
                {
                    if (metrics.Count >= MaxMetrics) break;
                    if (item.ValueKind != JsonValueKind.Object) continue;
                    string key = Text(item, "chave");
                    string title = Text(item, "titulo");
                    if (key.Length == 0 || title.Length == 0) continue;
                    if (ReportBuilder.IsSensitiveTitle(key) || ReportBuilder.IsSensitiveTitle(title)
                        || ReportBuilder.HasSensitiveValue(key) || ReportBuilder.HasSensitiveValue(title))
                        continue;
                    if (!item.TryGetProperty("atual", out JsonElement current)
                        || current.ValueKind != JsonValueKind.Number
                        || !current.TryGetDouble(out double value) || !double.IsFinite(value)
                        // Métrica negativa não existe nas comparações que o
                        // programa produz; importada negativa virava
                        // veredito invertido (ping -50 = "outro PC melhor").
                        || value < 0)
                        continue;
                    bool lower = item.TryGetProperty("menor_e_melhor", out JsonElement flag)
                        && flag.ValueKind == JsonValueKind.True;
                    if (!seen.Add(key)) continue; // repetida: vale a primeira
                    metrics.Add(new ImportedMetric(key, title, value, lower));
                }
            }
            if (metrics.Count == 0)
            {
                error = "O relatório não traz métricas numéricas comparáveis.";
                return null;
            }
            return new ImportedReport(generatedAt, appVersion, metrics);
        }
    }

    private static string Text(JsonElement obj, string name)
    {
        if (!obj.TryGetProperty(name, out JsonElement el)
            || el.ValueKind != JsonValueKind.String) return "";
        return HistoryStore.Truncate(el.GetString(), MaxTextChars);
    }

    /// <summary>
    /// Compara as métricas locais (deste PC) com as do relatório importado.
    /// Só chave presente dos dois lados ganha variação; o resto aparece como
    /// "sem par" em vez de ser comparado com outra coisa. Variação é do
    /// outro PC em relação a este: positiva = outro maior.
    /// </summary>
    internal static List<ReportCompareRow> Compare(
        IReadOnlyList<MetricComparison> local, ImportedReport other)
    {
        var localByKey = new Dictionary<string, MetricComparison>(StringComparer.Ordinal);
        foreach (MetricComparison m in local)
            if (double.IsFinite(m.Current)) localByKey.TryAdd(m.Key, m);
        var rows = new List<ReportCompareRow>();
        var matched = new HashSet<string>(StringComparer.Ordinal);
        foreach (ImportedMetric metric in other.Metrics)
        {
            if (!localByKey.TryGetValue(metric.Key, out MetricComparison? here))
            {
                rows.Add(new ReportCompareRow(metric.Key, metric.Title, null, metric.Value, null, "sem par neste PC"));
                continue;
            }
            matched.Add(metric.Key);
            // Teto igual ao do HistoryComparison: importado extremo
            // (1e308) contra local pequeno gerava Infinity e a tela
            // mostrava "+∞% no outro PC".
            double? delta = here.Current != 0
                ? Math.Clamp(
                    (metric.Value - here.Current) / Math.Abs(here.Current) * 100.0,
                    -1_000_000, 1_000_000)
                : null;
            // A direcao e propriedade da metrica conhecida, nao do
            // arquivo importado: menor_e_melhor adulterado invertia o
            // veredito contra os numeros exibidos na mesma linha.
            bool lower = here.LowerIsBetter;
            // Sem percentual (local zero), o veredito sai dos valores:
            // 0% aqui contra 50% no outro não é "praticamente igual".
            string verdict = delta is { } d
                ? Math.Abs(Math.Round(d, 1, MidpointRounding.AwayFromZero)) < 0.05
                    ? "praticamente igual"
                    : (d > 0) != lower ? "outro PC melhor" : "este PC melhor"
                : metric.Value == here.Current ? "praticamente igual"
                : (metric.Value > here.Current) != lower
                    ? "outro PC melhor" : "este PC melhor";
            rows.Add(new ReportCompareRow(metric.Key, here.Title, here.Current, metric.Value, delta, verdict));
        }
        foreach (MetricComparison m in local)
            if (!matched.Contains(m.Key) && double.IsFinite(m.Current)
                && rows.All(r => r.Key != m.Key))
                rows.Add(new ReportCompareRow(m.Key, m.Title, m.Current, null, null, "sem par no relatório"));
        return rows;
    }

    /// <summary>
    /// Cabeçalho da comparação. Data e versão do relatório importado são
    /// opcionais no arquivo (metadado hostil ou ausente vira "" no Parse);
    /// a ausência é dita com palavras, nunca exibida como buraco no texto
    /// ("Relatório de  (versão ): ...").
    /// </summary>
    internal static string OriginText(ImportedReport other)
    {
        bool hasDate = !string.IsNullOrWhiteSpace(other.GeneratedAt);
        bool hasVersion = !string.IsNullOrWhiteSpace(other.AppVersion);
        return (hasDate, hasVersion) switch
        {
            (true, true) => $"Relatório de {other.GeneratedAt} (versão {other.AppVersion})",
            (true, false) => $"Relatório de {other.GeneratedAt} (versão não informada no arquivo)",
            (false, true) => $"Relatório sem data informada no arquivo (versão {other.AppVersion})",
            _ => "Relatório sem data nem versão informadas no arquivo",
        };
    }

    /// <summary>
    /// Linhas prontas para a lista da tela de Histórico. A chave crua
    /// nunca é texto de tela (Frente P, padrão P-H1a): chave com
    /// rótulo fechado em HistoryPresentation.TryMetricLabel vira o
    /// rótulo (e os valores ganham a unidade da tabela); sem rótulo,
    /// vale o título humano da linha — título vazio, igual à
    /// própria chave ou em formato de chave (chave conhecida ou
    /// "prefixo:resto", Fiscal 1001 da PR #1263) não é título
    /// humano, e a linha não é gerada.
    /// O detalhe abre pelos valores ("este PC … · outro PC …"),
    /// nunca pela chave.
    /// </summary>
    internal static List<ComparisonRow> Rows(
        IReadOnlyList<ReportCompareRow> rows, CultureInfo? culture = null)
    {
        CultureInfo c = culture ?? CultureInfo.CurrentCulture;
        static string Num(double? value, string unit, CultureInfo c) =>
            value is { } v
                ? (unit.Length > 0 ? $"{v.ToString("N1", c)} {unit}" : v.ToString("N1", c))
                : "—";
        var result = new List<ComparisonRow>();
        foreach (var r in rows)
        {
            string unit = "";
            string title;
            if (HistoryPresentation.TryMetricLabel(r.Key, out string label, out string mappedUnit))
            {
                title = label;
                unit = mappedUnit;
            }
            else if (!string.IsNullOrWhiteSpace(r.Title)
                     && !string.Equals(r.Title.Trim(), r.Key, StringComparison.OrdinalIgnoreCase)
                     && !EhFormatoDeChave(r.Title))
            {
                title = r.Title;
            }
            else continue; // sem rótulo nem título humano: sem linha
            string delta = r.DeltaPercent is { } d
                ? $" · {FiniteText.SignedDelta(d, 1, "N1", c)}% no outro PC"
                : "";
            result.Add(new ComparisonRow(
                title,
                $"este PC {Num(r.Local, unit, c)} · outro PC {Num(r.Other, unit, c)}{delta}",
                r.Verdict));
        }
        return result;
    }

    /// <summary>Título importado em formato de chave não é título
    /// humano: ou é uma chave conhecida do mapa fechado de rótulos
    /// (ex.: "multi"), ou segue o formato "prefixo:resto" das chaves
    /// do sistema (ex.: "rede:ping", "score:gpu"). Título humano de
    /// verdade ("CPU", "Só outro") não tem ":" nem consta do mapa.</summary>
    private static bool EhFormatoDeChave(string? title)
    {
        string trimmed = (title ?? "").Trim();
        if (trimmed.Length == 0) return false;
        if (HistoryPresentation.TryMetricLabel(trimmed, out _, out _)) return true;
        return trimmed.Contains(':', StringComparison.Ordinal);
    }
}
