using System.Net;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Text;
using System.Text.Json;

namespace ResetExplode;

public sealed record ReportNode(string Name, string? Value, List<ReportNode>? Children);
public sealed record ReportSensor(string Hardware, string Category, string Name, string Value, string Min, string Max);
public sealed record ReportBench(DateTime Date, string Test, string Summary);
public sealed record ReportDisk(string Name, string Details, string Verdict, string Reasons, List<KeyValuePair<string, string>> Metrics);
public sealed record ReportGpu(string Name, string Subtitle, List<ReportNode> Sections);

/// <summary>Tudo que entra no relatório exportado.</summary>
public sealed class ReportData
{
    public DateTime Date { get; init; } = DateTime.Now;
    public string Machine { get; init; } = "Computador"; // anonimizado por padrão
    public string AppVersion { get; init; } = "";
    public string? LogoBase64 { get; init; }
    public List<ReportNode> System { get; init; } = new();
    public List<ReportGpu> Gpus { get; init; } = new();
    public List<ReportDisk> Disks { get; init; } = new();
    public List<ReportDisk> Power { get; init; } = new();
    public List<ReportDisk> Network { get; init; } = new();
    public List<ReportSensor> Sensors { get; init; } = new();
    public List<ReportBench> Benchmarks { get; init; } = new();
    public List<MetricComparison> Comparisons { get; init; } = new();
}

/// <summary>Gera o relatório em HTML (arquivo único, abre em qualquer navegador) ou JSON. Números de série ficam de fora.</summary>
public static class ReportBuilder
{
    // Valor que identifica a máquina/rede mesmo sob título inocente:
    // endereço MAC, UUID/GUID, IPv4 local (faixas privadas), IPv6 ou
    // caminho local (C:\Users\<nome>, UNC), que entrega o nome do usuário.
    private static readonly Regex SensitiveValue = new(
        @"\b[0-9A-Fa-f]{2}([:-][0-9A-Fa-f]{2}){5}\b" +
        @"|\b[0-9A-Fa-f]{8}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{12}\b" +
        @"|\b(?:10\.\d{1,3}\.\d{1,3}\.\d{1,3}|192\.168\.\d{1,3}\.\d{1,3}|172\.(?:1[6-9]|2\d|3[01])\.\d{1,3}\.\d{1,3}|169\.254\.\d{1,3}\.\d{1,3})\b" +
        @"|(?:[0-9A-Fa-f]{0,4}::[0-9A-Fa-f:]*[0-9A-Fa-f]|\b(?:[0-9A-Fa-f]{1,4}:){7}[0-9A-Fa-f]{1,4}\b)" +
        // MAC sem separador (12 hex com letra e dígito, para não pegar
        // número de peça só numérico) e e-mail.
        @"|\b[0-9A-Fa-f]{4}\.[0-9A-Fa-f]{4}\.[0-9A-Fa-f]{4}\b" +
        @"|\b(?=[0-9A-Fa-f]*[A-Fa-f])(?=[0-9A-Fa-f]*\d)[0-9A-Fa-f]{12}\b" +
        @"|\b[\w.+-]+@[\w-]+\.[\w.-]+\b",
        RegexOptions.Compiled, TimeSpan.FromMilliseconds(100));

    // Valor rotulado (Serial: ..., hostname=..., usuário: ...) identifica
    // mesmo sem formato próprio; IP público rotulado idem. Versão de
    // driver (32.0.15.6094) sem rótulo continua comum.
    private static readonly Regex LabeledSensitiveValue = new(
        @"\b(?:n[ºo°.]?\s*de\s*s[ée]rie|s[ée]rie|serial(?:\s*number)?|hostname|nome\s+do\s+computador|usu[áa]rio|user(?:name)?|ip(?:\s+(?:local|p[úu]blico|externo))?)(?:\s*[:=]\s*|\s+)\S+",
        RegexOptions.Compiled | RegexOptions.IgnoreCase,
        TimeSpan.FromMilliseconds(100));

    internal static bool HasSensitiveValue(string? value)
    {
        if (string.IsNullOrEmpty(value)) return false;
        try
        {
            return SensitiveValue.IsMatch(value)
                || LabeledSensitiveValue.IsMatch(value)
                || HistoryStore.ContainsLocalPath(value);
        }
        // Texto externo gigante (chave de métrica/nota de arquivo
        // importado ou plantado) fazia a regex retroceder por tempo
        // efetivamente infinito e travava abertura/importação. Timeout
        // = sensível: falha fechado, como o AppLog já fazia.
        catch (RegexMatchTimeoutException) { return true; }
    }

    private static readonly string[] SensitiveTitles =
        { "série", "serial", "uuid", "guid", "mac", "endereço físico", "ip local", "hostname", "nome do computador", "gateway" };

    internal static bool IsSensitiveTitle(string? title)
    {
        string t = (title ?? "").Trim();
        // "IP / Gateway / DNS" e afins: título que começa com IP carrega endereço.
        if (t.StartsWith("IP", StringComparison.OrdinalIgnoreCase) &&
            (t.Length == 2 || !char.IsLetterOrDigit(t[2]))) return true;
        return SensitiveTitles.Any(k => t.Contains(k, StringComparison.OrdinalIgnoreCase));
    }

    private const string Omitted = "[omitido por privacidade]";

    /// <summary>
    /// Logo só entra se for base64 de verdade (alfabeto e tamanho): o
    /// valor é interpolado no atributo src do HTML, então qualquer outro
    /// conteúdo é descartado em vez de virar injeção no relatório.
    /// </summary>
    private static string? ValidLogo(string? logo)
    {
        if (string.IsNullOrEmpty(logo) || logo.Length > 2_000_000 ||
            logo.Length % 4 != 0)
            return null;
        foreach (char c in logo)
            if (!char.IsAsciiLetterOrDigit(c) && c is not ('+' or '/' or '='))
                return null;
        return logo;
    }

    private static string Clean(string? value) =>
        value == null ? "" : HasSensitiveValue(value) ? Omitted : value;

    /// <summary>Rede de anonimização para exports montados como
    /// texto livre (resumo do notebook, pacote do episódio): cada
    /// linha com valor sensível vira a marca de omissão e o resto
    /// do texto sai intacto — nunca bloqueia o export, só omite a
    /// linha (C-33). Produtor novo com texto livre não vaza por
    /// construção, porque a régua roda na saída, não na origem.</summary>
    private static readonly Regex UrlToken = new(
        @"https?://\S+", RegexOptions.Compiled,
        TimeSpan.FromMilliseconds(100));

    internal static string RedactSensitiveLines(string? text)
    {
        if (string.IsNullOrEmpty(text)) return "";
        string[] lines = text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            // Link intencional do próprio texto (busca de loja) não
            // dispara a régua: HasSensitiveValue lê o "s:/" de
            // https:// como caminho local. O restante da linha
            // continua conferido normalmente.
            string probe;
            try { probe = UrlToken.Replace(lines[i], ""); }
            catch (RegexMatchTimeoutException) { probe = lines[i]; }
            if (HasSensitiveValue(probe))
                lines[i] = Omitted;
        }
        return string.Join(Environment.NewLine, lines);
    }

    private static ReportNode? CleanNode(ReportNode? node, int depth)
    {
        if (node == null || depth > 32 || IsSensitiveTitle(node.Name)) return null;
        var kids = node.Children?.Select(c => CleanNode(c, depth + 1))
            .Where(c => c != null).Cast<ReportNode>().ToList();
        return new ReportNode(Clean(node.Name),
            node.Value == null ? null : Clean(node.Value),
            kids is { Count: > 0 } ? kids : null);
    }

    /// <summary>Resumo do adaptador de rede para o relatório: só o
    /// tipo e a velocidade do link. O nome do adaptador é renomeável
    /// pelo usuário e pode conter nome próprio ou endereço (C-36);
    /// ele continua aparecendo na tela local, fora do relatório.</summary>
    internal static string NetworkAdapterSummary(string? value)
    {
        string v = (value ?? "").Trim();
        int sep = v.IndexOf(" · ", StringComparison.Ordinal);
        return sep >= 0 ? v[(sep + 3)..] : v;
    }

    /// <summary>Nó raiz do Sistema já higienizado, com a régua
    /// dedicada da seção "Periféricos" (restante do I-13, no
    /// espírito do C-36 da rede): o nome da IMPRESSORA é texto
    /// livre renomeável (pode trazer nome da pessoa, do cômodo ou
    /// da casa) e nunca sai no relatório — o item vira só
    /// "Impressora", mantendo Tipo/Fabricante/Estado/Driver. O
    /// nome de periférico BLUETOOTH também pode ser nome dado
    /// pela pessoa ao aparelho: o item vira o tipo genérico
    /// ("Mouse Bluetooth"), marcado pela linha "Conexão" que o
    /// coletor adiciona. Nome-modelo de periférico com fio ou
    /// interno (USB/PS2/I2C) permanece, como webcam/monitor/áudio.
    /// A régua roda na higienização única, então cobre HTML, JSON
    /// e o pacote da página Relatório, venha o dado de onde vier.</summary>
    private static ReportNode? CleanSystemNode(ReportNode? node)
    {
        ReportNode? clean = CleanNode(node, 0);
        if (clean is null || node is null) return clean;
        if (!string.Equals(node.Name, "Periféricos", StringComparison.Ordinal))
            return clean;
        var kids = clean.Children?
            .Select(CleanPeripheralItem).ToList();
        return new ReportNode(clean.Name, clean.Value,
            kids is { Count: > 0 } ? kids : null);
    }

    private static ReportNode CleanPeripheralItem(ReportNode item)
    {
        string? tipo = item.Children?
            .FirstOrDefault(c => c.Name == "Tipo")?.Value;
        string? conexao = item.Children?
            .FirstOrDefault(c => c.Name == "Conexão")?.Value;
        if (string.Equals(tipo, "Impressora", StringComparison.Ordinal))
            return new ReportNode("Impressora", item.Value, item.Children);
        if (string.Equals(conexao, "Bluetooth", StringComparison.Ordinal)
            && tipo is not null)
            return new ReportNode(tipo + " Bluetooth", item.Value, item.Children);
        return item;
    }

    private static ReportDisk CleanNetworkDisk(ReportDisk disk)
    {
        ReportDisk clean = CleanDisk(disk);
        var metrics = clean.Metrics
            .Select(m => m.Key == "Adaptador"
                ? new KeyValuePair<string, string>(
                    m.Key, NetworkAdapterSummary(m.Value))
                : m)
            .ToList();
        return new ReportDisk(clean.Name, clean.Details,
            clean.Verdict, clean.Reasons, metrics);
    }

    private static ReportDisk CleanDisk(ReportDisk disk) => new(
        Clean(disk.Name), Clean(disk.Details), Clean(disk.Verdict), Clean(disk.Reasons),
        (disk.Metrics ?? new List<KeyValuePair<string, string>>())
            .Where(m => !IsSensitiveTitle(m.Key))
            .Select(m => new KeyValuePair<string, string>(Clean(m.Key), Clean(m.Value)))
            .ToList());

    /// <summary>Higienização única de todas as seções: nenhum formato
    /// (HTML/JSON/CSV) publica série, MAC, UUID ou IP local, venha o dado
    /// da seção que vier. Antes só Sistema/GPU passavam pelo filtro e a
    /// métrica de rede com IP/gateway vazava no relatório "anonimizado".</summary>
    internal static ReportData Sanitize(ReportData d) => new()
    {
        Date = d.Date,
        Machine = HasSensitiveValue(d.Machine) || IsSensitiveTitle(d.Machine) ? "Computador" : d.Machine,
        AppVersion = Clean(d.AppVersion),
        LogoBase64 = ValidLogo(d.LogoBase64),
        System = (d.System ?? new()).Select(n => CleanSystemNode(n))
            .Where(n => n != null).Cast<ReportNode>().ToList(),
        Gpus = (d.Gpus ?? new()).Select(g => new ReportGpu(Clean(g.Name), Clean(g.Subtitle),
            (g.Sections ?? new()).Select(n => CleanNode(n, 0))
                .Where(n => n != null).Cast<ReportNode>().ToList())).ToList(),
        Disks = (d.Disks ?? new()).Select(CleanDisk).ToList(),
        Power = (d.Power ?? new()).Select(CleanDisk).ToList(),
        Network = (d.Network ?? new()).Select(CleanNetworkDisk).ToList(),
        Sensors = (d.Sensors ?? new()).Select(x => new ReportSensor(
            Clean(x.Hardware), Clean(x.Category), Clean(x.Name),
            Clean(x.Value), Clean(x.Min), Clean(x.Max))).ToList(),
        Benchmarks = (d.Benchmarks ?? new()).Select(x => new ReportBench(
            x.Date, Clean(x.Test), Clean(x.Summary))).ToList(),
        Comparisons = (d.Comparisons ?? new())
            .Where(x => x != null && double.IsFinite(x.Current) &&
                        double.IsFinite(x.Previous) &&
                        double.IsFinite(x.MedianPrevious) &&
                        double.IsFinite(x.DeltaPercent) &&
                        !HasSensitiveValue(x.Key) &&
                        !HistoryStore.ContainsLocalPath(x.Key))
            .Select(x => x with { Key = Clean(x.Key), Title = Clean(x.Title) })
            .ToList(),
    };

    public static ReportNode? ToNode(InfoNode n)
    {
        string h = n.Header ?? "";
        // privacidade: o relatório costuma ser enviado a terceiros
        if (IsSensitiveTitle(h)) return null;
        var kids = n.Children.Select(ToNode).Where(k => k != null).Cast<ReportNode>().ToList();
        string? value = string.IsNullOrEmpty(n.Value) ? null
            : HasSensitiveValue(n.Value) ? "[omitido por privacidade]"
            : n.Value;
        return new ReportNode(h, value, kids.Count > 0 ? kids : null);
    }

    /// <summary>Relatório no formato pedido ("csv"/"json"; o resto é HTML).</summary>
    public static string Render(string? format, ReportData d) => format switch
    {
        "csv" => Csv(d),
        "json" => Json(d),
        _ => Html(d),
    };

    public static string Csv(ReportData raw)
    {
        ReportData d = Sanitize(raw);
        static string Q(string? value)
        {
            string v = CsvCell.Neutralize(value);
            return "\"" + v.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
        }
        var sb = new StringBuilder();
        sb.AppendLine("tipo,grupo,item,valor,minimo,maximo,data");
        foreach (ReportSensor sensor in d.Sensors)
            sb.AppendLine(string.Join(",", Q("sensor"), Q(sensor.Hardware), Q(sensor.Category + " · " + sensor.Name),
                Q(sensor.Value), Q(sensor.Min), Q(sensor.Max), Q(d.Date.ToString("s", CultureInfo.InvariantCulture))));
        foreach (ReportBench bench in d.Benchmarks)
            sb.AppendLine(string.Join(",", Q("benchmark"), Q(bench.Test), Q(bench.Summary), Q(""), Q(""), Q(""),
                Q(bench.Date.ToString("s", CultureInfo.InvariantCulture))));
        foreach (MetricComparison cmp in d.Comparisons)
            sb.AppendLine(string.Join(",", Q("comparacao"), Q(cmp.Key),
                Q(cmp.Title + (cmp.LowerIsBetter ? " (menor é melhor)" : " (maior é melhor)")),
                Q(cmp.Current.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)),
                Q(cmp.MedianPrevious.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)),
                Q(cmp.DeltaPercentOrNull?.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) ?? ""),
                Q(cmp.TimestampUtc.ToString("s", CultureInfo.InvariantCulture))));
        return sb.ToString();
    }

    public static string Json(ReportData raw)
    {
        ReportData d = Sanitize(raw);
        // Métrica repetida não derruba o JSON: valores são unidos.
        static Dictionary<string, string> Metrics(List<KeyValuePair<string, string>> metrics) =>
            metrics.GroupBy(m => m.Key)
                .ToDictionary(g => g.Key, g => string.Join(" · ", g.Select(m => m.Value)));
        return JsonSerializer.Serialize(new
        {
        esquema = 1,
        gerado_em = d.Date.ToString("s", CultureInfo.InvariantCulture),
        computador = d.Machine,
        versao_do_programa = d.AppVersion,
        sistema = d.System,
        placas_de_video = d.Gpus,
        discos = d.Disks.Select(x => new
        {
            x.Name, x.Details, saude = x.Verdict, x.Reasons,
            metricas = Metrics(x.Metrics)
        }),
        energia = d.Power.Select(x => new { x.Name, x.Details, estado = x.Verdict, x.Reasons, metricas = Metrics(x.Metrics) }),
        rede = d.Network.Select(x => new { x.Name, x.Details, estado = x.Verdict, x.Reasons, metricas = Metrics(x.Metrics) }),
        sensores = d.Sensors,
        benchmarks = d.Benchmarks,
        comparacoes = d.Comparisons.Select(x => new
        {
            chave = x.Key,
            titulo = x.Title,
            atual = x.Current,
            anterior = x.Previous,
            mediana_anterior = x.MedianPrevious,
            amostras_anteriores = x.PreviousSamples,
            variacao_percentual = x.DeltaPercentOrNull,
            menor_e_melhor = x.LowerIsBetter,
            data = x.TimestampUtc.ToString("s", CultureInfo.InvariantCulture),
            data_anterior = x.PreviousTimestampUtc.ToString("s", CultureInfo.InvariantCulture),
        }),
        }, JsonOptions.IndentedRelaxed);
    }

    private static void Section(StringBuilder sb, string title, List<ReportDisk> items)
    {
        if (items.Count == 0) return;
        sb.Append(CultureInfo.CurrentCulture, $"<section><h2>{E(title)}</h2>");
        foreach (var disk in items)
        {
            string cls = disk.Verdict switch { "SAUDÁVEL" or "ESTÁVEL" or "EM USO" => "ok", "SEM DADOS" => "na", _ => "bad" };
            sb.Append(CultureInfo.CurrentCulture, $"<div class=\"card\"><div class=\"row\"><b>{E(disk.Name)}</b><span class=\"badge {cls}\">{E(disk.Verdict)}</span></div>");
            if (disk.Details.Length > 0) sb.Append(CultureInfo.CurrentCulture, $"<p class=\"muted\">{E(disk.Details)}</p>");
            sb.Append(CultureInfo.CurrentCulture, $"<p>{E(disk.Reasons)}</p>");
            if (disk.Metrics.Count > 0)
            {
                sb.Append("<table>");
                foreach (var m in disk.Metrics) sb.Append(CultureInfo.CurrentCulture, $"<tr><td class=\"k\">{E(m.Key)}</td><td>{E(m.Value)}</td></tr>");
                sb.Append("</table>");
            }
            sb.Append("</div>");
        }
        sb.Append("</section>");
    }

    private static string E(string? s) => WebUtility.HtmlEncode(s ?? "");

    public static string Html(ReportData raw)
    {
        ReportData d = Sanitize(raw);
        var sb = new StringBuilder(64 * 1024);
        sb.Append("<!doctype html><html lang=\"pt-BR\"><head><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width,initial-scale=1\">");
        sb.Append(CultureInfo.CurrentCulture, $"<title>RESET EXPLODE · Relatório · {E(d.Machine)}</title><style>{Css}</style></head><body><div class=\"wrap\">");

        sb.Append("<header>");
        if (!string.IsNullOrEmpty(d.LogoBase64)) sb.Append(CultureInfo.CurrentCulture, $"<img class=\"logo\" alt=\"\" src=\"data:image/png;base64,{d.LogoBase64}\">");
        sb.Append(CultureInfo.CurrentCulture, $"<div><h1>RESET EXPLODE</h1><p class=\"sub\">Relatório de hardware · {E(d.Machine)} · {d.Date:dd/MM/yyyy HH:mm}");
        if (d.AppVersion.Length > 0) sb.Append(CultureInfo.CurrentCulture, $" · v{E(d.AppVersion)}");
        sb.Append("</p></div></header>");
        sb.Append("<p class=\"note\">Números de série foram omitidos deste relatório.</p>");

        // Resumo dos discos no topo (o que mais interessa de imediato)
        Section(sb, "Saúde dos discos", d.Disks);
        Section(sb, "Bateria e energia", d.Power);
        Section(sb, "Teste de rede", d.Network);

        if (d.System.Count > 0)
        {
            sb.Append("<section><h2>Sistema</h2>");
            foreach (var n in d.System) { sb.Append(CultureInfo.CurrentCulture, $"<div class=\"card\"><h3>{E(n.Name)}</h3>"); Tree(sb, n.Children, 0); sb.Append("</div>"); }
            sb.Append("</section>");
        }

        foreach (var g in d.Gpus)
        {
            sb.Append(CultureInfo.CurrentCulture, $"<section><h2>Placa de vídeo · {E(g.Name)}</h2>");
            if (g.Subtitle.Length > 0) sb.Append(CultureInfo.CurrentCulture, $"<p class=\"muted\">{E(g.Subtitle)}</p>");
            foreach (var s in g.Sections) { sb.Append(CultureInfo.CurrentCulture, $"<div class=\"card\"><h3>{E(s.Name)}</h3>"); Tree(sb, s.Children, 0); sb.Append("</div>"); }
            sb.Append("</section>");
        }

        if (d.Sensors.Count > 0)
        {
            sb.Append("<section><h2>Sensores (leitura no momento da exportação)</h2>");
            foreach (var grp in d.Sensors.GroupBy(s => s.Hardware))
            {
                sb.Append(CultureInfo.CurrentCulture, $"<div class=\"card\"><h3>{E(grp.Key)}</h3><table><tr><th>Categoria</th><th>Sensor</th><th>Valor</th><th>Mín.</th><th>Máx.</th></tr>");
                foreach (var s in grp)
                    sb.Append(CultureInfo.CurrentCulture, $"<tr><td class=\"muted\">{E(s.Category)}</td><td>{E(s.Name)}</td><td class=\"num\">{E(s.Value)}</td><td class=\"num muted\">{E(s.Min)}</td><td class=\"num muted\">{E(s.Max)}</td></tr>");
                sb.Append("</table></div>");
            }
            sb.Append("</section>");
        }

        if (d.Benchmarks.Count > 0)
        {
            sb.Append("<section><h2>Benchmarks e testes recentes</h2><div class=\"card\"><table><tr><th>Data</th><th>Teste</th><th>Resultado</th></tr>");
            foreach (var b in d.Benchmarks)
                sb.Append(CultureInfo.CurrentCulture, $"<tr><td class=\"muted\">{b.Date:dd/MM/yyyy HH:mm}</td><td>{E(b.Test)}</td><td>{E(b.Summary)}</td></tr>");
            sb.Append("</table></div></section>");
        }

        if (d.Comparisons.Count > 0)
        {
            sb.Append("<section><h2>Antes / depois</h2>");
            sb.Append(ComparisonChartSvg(d.Comparisons));
            sb.Append("<div class=\"card\"><table><tr><th>Métrica</th><th>Atual</th><th>Mediana anterior</th><th>Variação</th><th>Direção</th></tr>");
            foreach (MetricComparison cmp in d.Comparisons)
                sb.Append(CultureInfo.CurrentCulture, $"<tr><td>{E(cmp.Title)}<br><span class=\"muted\">{E(cmp.Key)} · {cmp.TimestampUtc.ToLocalTime():dd/MM/yyyy}</span></td>" +
                    $"<td class=\"num\">{cmp.Current:N1}</td><td class=\"num\">{cmp.MedianPrevious:N1} ({cmp.PreviousSamples})</td>" +
                    $"<td class=\"num\">{(cmp.DeltaPercentOrNull is { } dv ? FiniteText.SignedDelta(dv, 1, "0.0", CultureInfo.CurrentCulture) + "%" : "sem base percentual")}</td>" +
                    $"<td>{(cmp.LowerIsBetter ? "menor é melhor" : "maior é melhor")}</td></tr>");
            sb.Append("</table></div></section>");
        }

        sb.Append("<footer>Gerado pelo RESET EXPLODE. Dados lidos do Windows, do driver da placa de vídeo e dos sensores da placa-mãe; podem variar conforme o hardware.</footer>");
        sb.Append("</div></body></html>");
        return sb.ToString();
    }

    /// <summary>
    /// Gráfico de barras SVG (sem script nem recurso externo) do
    /// antes/depois: por métrica, barra atual contra a mediana anterior,
    /// normalizadas pelo maior dos dois. A tabela ao lado continua sendo
    /// a fonte acessível dos números; o SVG leva aria-label resumido.
    /// Métrica com valor negativo ou zero dos dois lados fica só na tabela.
    /// </summary>
    internal static string ComparisonChartSvg(IReadOnlyList<MetricComparison> comparisons)
    {
        var rows = (comparisons ?? Array.Empty<MetricComparison>())
            .Where(c => c != null && double.IsFinite(c.Current) && double.IsFinite(c.MedianPrevious)
                        && c.Current >= 0 && c.MedianPrevious >= 0
                        && Math.Max(c.Current, c.MedianPrevious) > 0)
            .Take(12).ToList();
        if (rows.Count == 0) return "";
        const int width = 720, labelW = 220, barMax = 380, rowH = 34;
        static string Num(double v) => v.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
        int height = rows.Count * rowH + 28;
        var sb = new StringBuilder();
        sb.Append(CultureInfo.CurrentCulture, $"<div class=\"card\"><svg class=\"chart\" viewBox=\"0 0 {width} {height}\" role=\"img\" " +
                  $"aria-label=\"Gráfico de barras comparando o valor atual com a mediana anterior de {PluralText.Count(rows.Count, "métrica", "métricas")}. Os números estão na tabela Antes / depois.\">");
        sb.Append(CultureInfo.CurrentCulture, $"<text x=\"{labelW}\" y=\"14\" class=\"chart-legend\">■ atual</text>");
        sb.Append(CultureInfo.CurrentCulture, $"<text x=\"{labelW + 90}\" y=\"14\" class=\"chart-legend muted\">■ mediana anterior</text>");
        for (int i = 0; i < rows.Count; i++)
        {
            MetricComparison c = rows[i];
            double max = Math.Max(c.Current, c.MedianPrevious);
            double wNow = barMax * c.Current / max;
            double wPrev = barMax * c.MedianPrevious / max;
            int y = 24 + i * rowH;
            string title = c.Title.Length > 34 ? TextCut.Prefix(c.Title, 34) + "…" : c.Title;
            sb.Append(CultureInfo.CurrentCulture, $"<text x=\"0\" y=\"{y + 12}\" class=\"chart-label\">{E(title)}</text>");
            sb.Append(CultureInfo.CurrentCulture, $"<rect x=\"{labelW}\" y=\"{y}\" width=\"{Num(wPrev)}\" height=\"9\" class=\"bar-prev\"><title>{E(c.Title)}: mediana anterior {c.MedianPrevious:N1}</title></rect>");
            string deltaText = c.DeltaPercentOrNull is { } cd
                ? FiniteText.SignedDelta(cd, 1, "0.0", CultureInfo.CurrentCulture) + "%"
                : "sem base percentual";
            sb.Append(CultureInfo.CurrentCulture, $"<rect x=\"{labelW}\" y=\"{y + 12}\" width=\"{Num(wNow)}\" height=\"9\" class=\"bar-now\"><title>{E(c.Title)}: atual {c.Current:N1} ({deltaText})</title></rect>");
            sb.Append(CultureInfo.CurrentCulture, $"<text x=\"{labelW + barMax + 10}\" y=\"{y + 12}\" class=\"chart-value\">{c.Current:N1} · {deltaText}</text>");
        }
        sb.Append("</svg></div>");
        return sb.ToString();
    }

    private static void Tree(StringBuilder sb, List<ReportNode>? nodes, int depth)
    {
        if (nodes == null || nodes.Count == 0 || depth > 32) return;
        sb.Append(depth == 0 ? "<table>" : "<table class=\"nested\">");
        foreach (var n in nodes)
        {
            if (n.Children != null)
            {
                sb.Append(CultureInfo.CurrentCulture, $"<tr><td colspan=\"2\" class=\"grp\">{E(n.Name)}{(n.Value != null ? " · " + E(n.Value) : "")}</td></tr><tr><td colspan=\"2\" class=\"inner\">");
                Tree(sb, n.Children, depth + 1);
                sb.Append("</td></tr>");
            }
            else sb.Append(CultureInfo.CurrentCulture, $"<tr><td class=\"k\">{E(n.Name)}</td><td>{E(n.Value)}</td></tr>");
        }
        sb.Append("</table>");
    }

    private const string Css = @"
:root{--bg:#fff;--fg:#111;--muted:#666;--line:#e3e3e3;--card:#fafafa;--ok:#111;--badbg:#111;--badfg:#fff}
@media (prefers-color-scheme:dark){:root{--bg:#000;--fg:#f2f2f2;--muted:#8c8c8c;--line:#222;--card:#0c0c0c;--ok:#f2f2f2;--badbg:#f2f2f2;--badfg:#000}}
*{box-sizing:border-box}body{margin:0;background:var(--bg);color:var(--fg);font:14px/1.5 'Segoe UI',system-ui,sans-serif}
.wrap{max-width:980px;margin:0 auto;padding:32px 20px 60px}
header{display:flex;gap:16px;align-items:center;margin-bottom:6px}.logo{width:44px;height:44px}
h1{margin:0;font-size:26px;letter-spacing:.5px}h2{margin:34px 0 12px;font-size:17px;letter-spacing:.4px}h3{margin:0 0 8px;font-size:14px}
.sub,.muted{color:var(--muted)}.sub{margin:2px 0 0}.note{color:var(--muted);font-size:12px;margin:0 0 4px}
.card{background:var(--card);border:1px solid var(--line);border-radius:6px;padding:14px 16px;margin:0 0 12px}
.row{display:flex;justify-content:space-between;gap:12px;align-items:center}
.badge{font-size:11px;font-weight:600;letter-spacing:.6px;padding:3px 10px;border-radius:3px;border:1px solid var(--ok);color:var(--ok)}
.badge.bad,.badge.na{background:var(--badbg);color:var(--badfg);border-color:var(--badbg)}.badge.na{opacity:.6}
table{width:100%;border-collapse:collapse}td,th{padding:5px 8px;border-bottom:1px solid var(--line);vertical-align:top;text-align:left}
th{color:var(--muted);font-weight:600;font-size:12px}.k{color:var(--muted);width:38%}.num{font-family:Consolas,monospace;text-align:right;white-space:nowrap}
.grp{font-weight:600;padding-top:12px}.inner{padding:0 0 0 14px;border-bottom:0}.nested td{font-size:13px}
footer{margin-top:40px;color:var(--muted);font-size:12px}
.chart{width:100%;height:auto;display:block}
.chart text{fill:var(--fg);font:12px 'Segoe UI',system-ui,sans-serif}
.chart .muted{fill:var(--muted)}
.chart .bar-now{fill:var(--fg)}
.chart .bar-prev{fill:var(--muted);opacity:.55}
.chart .chart-value{font-family:Consolas,monospace}
@media print{body{background:#fff;color:#000}.card{break-inside:avoid}}
";
}



