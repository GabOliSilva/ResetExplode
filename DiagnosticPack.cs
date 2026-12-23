using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace ResetExplode;

/// <summary>
/// MF-PACOTE-DIAGNOSTICO (estudo de codigo de 2026-12-23, frente 22;
/// reanalise fina, item 12): o pacote GERAL de diagnostico, em texto
/// unico e anonimizado, para qualquer pedido de ajuda — nao so o do
/// episodio de desligamento (esse segue no EpisodeSupportPack).
/// Conteudo: versao do programa, sistema, falhas recentes resumidas
/// dos registros (area + tipo de excecao, com contagem), areas que
/// apareceram nos registros recentes e a cauda dos registros. Tudo
/// sai dos registros que o AppLog ja gravou redigidos; na saida, a
/// rede de redacao dos relatorios (ReportBuilder.RedactSensitiveLines)
/// passa de novo, linha a linha. Sem registro, a secao diz que nao
/// ha — nada e inventado. 100% local, sem envio: quem salva e a
/// pessoa, pelo botao da pagina Relatorio.
/// </summary>
internal static class DiagnosticPack
{
    /// <summary>Linhas de registro lidas para montar o pacote.</summary>
    internal const int MaxLogLinesRead = 400;

    /// <summary>Linhas de registro mostradas no corpo do pacote.</summary>
    internal const int MaxLogLinesShown = 100;

    private static readonly Regex LogLine = new(
        @"^\S+ \[([^\]]+)\] \[([^\]]+)\] (.*)$",
        RegexOptions.Compiled, TimeSpan.FromMilliseconds(100));

    private static readonly Regex ExceptionName = new(
        @"\| ([A-Za-z_][A-Za-z0-9_.]*Exception):",
        RegexOptions.Compiled, TimeSpan.FromMilliseconds(100));

    /// <summary>
    /// Le a cauda do arquivo de registro (as ultimas maxLines linhas).
    /// Arquivo ausente, travado ou ilegivel devolve lista vazia: o
    /// pacote nasce mesmo assim, dizendo que nao ha registros.
    /// </summary>
    internal static IReadOnlyList<string> ReadRecentLogLines(
        string path, int maxLines)
    {
        if (maxLines <= 0 || string.IsNullOrEmpty(path))
            return Array.Empty<string>();
        try
        {
            using var stream = new FileStream(path, FileMode.Open,
                FileAccess.Read, FileShare.ReadWrite);
            using var reader = new StreamReader(stream);
            var tail = new Queue<string>();
            string? line;
            while ((line = reader.ReadLine()) != null)
            {
                tail.Enqueue(line);
                if (tail.Count > maxLines) tail.Dequeue();
            }
            return tail.ToArray();
        }
        catch (Exception)
        {
            return Array.Empty<string>();
        }
    }

    /// <summary>Area e nivel de uma linha de registro; nulo quando a
    /// linha nao segue o formato do AppLog.</summary>
    internal static (string Level, string Area)? ParseLine(string? line)
    {
        if (string.IsNullOrEmpty(line)) return null;
        Match m = LogLine.Match(line);
        if (!m.Success) return null;
        return (m.Groups[1].Value, m.Groups[2].Value);
    }

    /// <summary>
    /// Resumo das falhas: linhas de ERROR agrupadas por area e tipo
    /// de excecao nomeada (ou "sem excecao nomeada"), com contagem,
    /// mais contadas primeiro. No maximo 10 grupos.
    /// </summary>
    internal static IReadOnlyList<string> FailureSummary(
        IReadOnlyList<string> lines)
    {
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        var order = new List<string>();
        foreach (string line in lines)
        {
            if (ParseLine(line) is not { } parsed) continue;
            if (parsed.Level != "ERROR") continue;
            Match ex = ExceptionName.Match(line);
            string key = parsed.Area + "\n" +
                (ex.Success ? ex.Groups[1].Value : "sem exceção nomeada");
            if (!counts.ContainsKey(key)) order.Add(key);
            counts[key] = counts.GetValueOrDefault(key) + 1;
        }
        return order
            .OrderByDescending(k => counts[k])
            .Take(10)
            .Select(k =>
            {
                string[] parts = k.Split('\n');
                return "- " + parts[0] + " — " + parts[1] + ": " +
                    PluralText.Count(counts[k], "vez", "vezes");
            })
            .ToArray();
    }

    /// <summary>Areas que apareceram nos registros, com contagem,
    /// mais frequentes primeiro. No maximo 15.</summary>
    internal static IReadOnlyList<string> AreaSummary(
        IReadOnlyList<string> lines)
    {
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        var order = new List<string>();
        foreach (string line in lines)
        {
            if (ParseLine(line) is not { } parsed) continue;
            if (!counts.ContainsKey(parsed.Area)) order.Add(parsed.Area);
            counts[parsed.Area] = counts.GetValueOrDefault(parsed.Area) + 1;
        }
        return order
            .OrderByDescending(a => counts[a])
            .Take(15)
            .Select(a => "- " + a + ": " +
                PluralText.Count(counts[a], "registro", "registros"))
            .ToArray();
    }

    internal static string Build(
        string? appVersion, string? osText, DateTimeOffset now,
        IReadOnlyList<string> recentLogLines,
        IReadOnlyList<string>? selfLines = null)
    {
        var sb = new StringBuilder();
        sb.AppendLine("RESET EXPLODE — pacote de diagnóstico");
        sb.AppendLine(string.Create(CultureInfo.InvariantCulture,
            $"Gerado em {now.UtcDateTime:yyyy-MM-dd HH:mm} UTC. Arquivo local, sem envio automático."));
        sb.AppendLine("Sem nome da máquina, série, MAC ou caminho local: os registros já nascem redigidos e passam pela redação dos relatórios na saída.");
        sb.AppendLine();
        sb.AppendLine("Programa e sistema:");
        sb.AppendLine("- Versão do programa: " +
            (string.IsNullOrWhiteSpace(appVersion)
                ? "não identificada nesta abertura"
                : appVersion.Trim()));
        sb.AppendLine("- Sistema: " +
            (string.IsNullOrWhiteSpace(osText)
                ? "não identificado nesta abertura"
                : osText.Trim()));
        if (selfLines != null)
        {
            sb.AppendLine();
            sb.AppendLine("Consumo do próprio programa:");
            if (selfLines.Count == 0)
                sb.AppendLine("- Ainda sem amostras nesta sessão.");
            foreach (string s in selfLines) sb.AppendLine(s);
        }
        sb.AppendLine();
        sb.AppendLine("Falhas recentes (resumo dos registros):");
        var failures = FailureSummary(recentLogLines);
        if (failures.Count == 0)
            sb.AppendLine("- Nenhuma falha registrada nos registros recentes.");
        foreach (string f in failures) sb.AppendLine(f);
        sb.AppendLine();
        sb.AppendLine("Áreas que apareceram nos registros recentes:");
        var areas = AreaSummary(recentLogLines);
        if (areas.Count == 0)
            sb.AppendLine("- Sem registros recentes para resumir.");
        foreach (string a in areas) sb.AppendLine(a);
        sb.AppendLine();
        sb.AppendLine("Registros recentes:");
        if (recentLogLines.Count == 0)
        {
            sb.AppendLine("- Sem registros recentes para incluir (o arquivo de registro está vazio ou ainda não existe).");
        }
        else
        {
            if (recentLogLines.Count > MaxLogLinesShown)
                sb.AppendLine(string.Create(CultureInfo.InvariantCulture,
                    $"- (mostrando as últimas {MaxLogLinesShown} de {recentLogLines.Count} linhas lidas)"));
            foreach (string line in recentLogLines.TakeLast(MaxLogLinesShown))
                sb.AppendLine(line);
        }
        return ReportBuilder.RedactSensitiveLines(sb.ToString());
    }
}
