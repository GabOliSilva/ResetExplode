using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using System.Text;

namespace ResetExplode;

/// <summary>
/// Log local de diagnóstico, sem telemetria externa e sem dados pessoais.
/// Falha ao gravar log nunca derruba o aplicativo.
/// </summary>
public static class AppLog
{
    private static readonly object Gate = new();
    private static readonly HashSet<string> WarnedOnce = new();
    private static readonly HashSet<string> InformedOnce = new();
    private const long MaxBytes = 1_000_000;
    internal const int MaxLineChars = 2000;

    public static string Folder => Path.Combine(AppSettings.Folder, "logs");
    public static string FilePath => Path.Combine(Folder, "reset-explode.log");

    public static void Info(string area, string message) => Write("INFO", area, message, null);
    public static void Warn(string area, string message, Exception? ex = null) => Write("WARN", area, message, ex);
    public static void Error(string area, string message, Exception? ex = null) => Write("ERROR", area, message, ex);

    /// <summary>
    /// Aviso uma única vez por área+mensagem na sessão: para falhas que
    /// se repetiriam a cada tecla/tick e inundariam o log. Se a operação
    /// voltar a funcionar, quem chama limpa a marca com ClearWarnOnce.
    /// </summary>
    public static void WarnOnce(string area, string message, Exception? ex = null)
    {
        lock (Gate)
        {
            if (!TryMarkWarned(WarnedOnce, area + "\n" + message)) return;
        }
        Write("WARN", area, message, ex);
    }

    /// <summary>
    /// Informação de diagnóstico uma única vez por área+mensagem na
    /// sessão (ex.: primeiro evento da rodinha em cada sentido, GAB-6):
    /// prova no log que o caminho rodou, sem inundar a cada evento.
    /// </summary>
    public static void InfoOnce(string area, string message)
    {
        lock (Gate)
        {
            if (!TryMarkWarned(InformedOnce, area + "\n" + message)) return;
        }
        Write("INFO", area, message, null);
    }

    public static void ClearWarnOnce(string area, string message)
    {
        lock (Gate) WarnedOnce.Remove(area + "\n" + message);
    }

    /// <summary>Marca a chave e diz se é a primeira vez (regra pura).</summary>
    internal static bool TryMarkWarned(HashSet<string> warned, string key) => warned.Add(key);

    /// <summary>
    /// Uma entrada = uma linha: quebras de linha da área/mensagem/exceção viram espaço,
    /// para o log continuar legível e pesquisável linha a linha.
    /// </summary>
    internal static string FormatLine(DateTimeOffset when, string level, string? area, string? message, Exception? ex)
    {
        // Teto de entrada antes de redigir: regex sobre mensagem
        // gigante/hostil, sob o lock do log, travava quem mais loga.
        static string OneLine(string? text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            string capped = TextCut.Prefix(text, 16384);
            return RedactSensitive(RedactLocalPaths(
                capped.Replace('\r', ' ').Replace('\n', ' '))).Trim();
        }
        // Cultura invariante: em calendário não gregoriano o ano mudaria
        // e quebraria ordenação/busca do log.
        string line = string.Create(CultureInfo.InvariantCulture,
            $"{when:yyyy-MM-ddTHH:mm:ss.fffzzz} [{OneLine(level)}] [{OneLine(area)}] {OneLine(message)}");
        if (ex != null)
        {
            line += $" | {ex.GetType().Name}: {OneLine(ex.Message)}";
            string frame = FirstFrame(ex);
            if (frame.Length > 0) line += $" | em {frame}";
        }
        // Teto por linha: uma mensagem gigante não estoura a rotação.
        if (line.Length > MaxLineChars)
        {
            int cut = MaxLineChars;
            if (char.IsHighSurrogate(line[cut - 1])) cut--;
            line = line[..cut] + "…";
        }
        return line;
    }

    /// <summary>
    /// Primeiro método da pilha (sem arquivo/linha/caminho): sem isso,
    /// uma OverflowException contida na interface não dizia onde
    /// estourou e o diagnóstico da rodinha (GAB-6) ficou cego.
    /// </summary>
    internal static string FirstFrame(Exception? ex)
    {
        string trace = ex?.StackTrace ?? "";
        foreach (string raw in trace.Split('\n'))
        {
            string line = raw.Trim();
            int at = line.IndexOf("at ", StringComparison.Ordinal);
            if (at < 0) continue;
            string rest = line[(at + 3)..];
            int paren = rest.IndexOf('(', StringComparison.Ordinal);
            if (paren > 0) rest = rest[..paren];
            rest = rest.Trim();
            rest = TextCut.Prefix(rest, 120);
            return rest;
        }
        return "";
    }

    // Caminho local em mensagem de exceção entrega o nome do usuário:
    // o log promete "sem dados pessoais", então o caminho vira [caminho]
    // e o resto da mensagem continua útil para diagnóstico.
    // Aceita C:\ e C:/ (mensagem de exceção usa os dois), UNC, /home/,
    // /Users/, %VAR%\ e ~\; consome até aspas ou fim, para sobrenome
    // com espaço (C:\Users\João Silva\...) não sobrar no log.
    private static readonly Regex LocalPathToken = new(
        @"(?:[A-Za-z]:[/\\]|\\\\[^\\\s]+[/\\]|/home/|/Users/|%[A-Za-z_][A-Za-z0-9_]*%[/\\]|~[/\\])[^""']*",
        RegexOptions.Compiled, TimeSpan.FromMilliseconds(100));

    internal static string RedactLocalPaths(string text)
    {
        try { return LocalPathToken.Replace(text, "[caminho]"); }
        catch (RegexMatchTimeoutException) { return "[omitido]"; }
    }

    // MAC, UUID, IP local e e-mail em mensagem de exceção também são
    // dado pessoal: o log pode ser anexado a um pedido de ajuda.
    private static readonly Regex SensitiveToken = new(
        @"\b[0-9A-Fa-f]{2}([:-][0-9A-Fa-f]{2}){5}\b" +
        @"|\b[0-9A-Fa-f]{8}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{12}\b" +
        @"|\b(?:10\.\d{1,3}\.\d{1,3}\.\d{1,3}|192\.168\.\d{1,3}\.\d{1,3}|172\.(?:1[6-9]|2\d|3[01])\.\d{1,3}\.\d{1,3}|169\.254\.\d{1,3}\.\d{1,3})\b" +
        @"|(?:[0-9A-Fa-f]{0,4}::[0-9A-Fa-f:]*[0-9A-Fa-f]|\b(?:[0-9A-Fa-f]{1,4}:){7}[0-9A-Fa-f]{1,4}\b)" +
        // MAC sem separador (12 hex com letra e digito, para nao
        // pegar numero de peca so numerico), mesma regua do relatorio.
        @"|\b[0-9A-Fa-f]{4}\.[0-9A-Fa-f]{4}\.[0-9A-Fa-f]{4}\b" +
        @"|\b(?=[0-9A-Fa-f]*[A-Fa-f])(?=[0-9A-Fa-f]*\d)[0-9A-Fa-f]{12}\b" +
        @"|\b[\w.+-]+@[\w-]+\.[\w.-]+\b",
        RegexOptions.Compiled, TimeSpan.FromMilliseconds(100));

    // Valor rotulado identifica a máquina/pessoa mesmo sem formato
    // próprio: "Serial: ABC123", "hostname=PC-DA-SALA", "usuário: joao".
    // Só o valor some; o rótulo e o resto da mensagem continuam úteis.
    // IPv4 público rotulado como IP também some (o solto pode ser DNS
    // público citado de propósito, ex.: 8.8.8.8).
    private static readonly Regex LabeledSensitive = new(
        @"(?<rotulo>\b(?:n[ºo°.]?\s*de\s*s[ée]rie|s[ée]rie|serial(?:\s*number)?|hostname|nome\s+do\s+computador|usu[áa]rio|user(?:name)?|ip(?:\s+(?:local|p[úu]blico|externo))?)(?:\s*[:=]\s*|\s+))" +
        @"(?<valor>[^\s,;|)\]]+)",
        RegexOptions.Compiled | RegexOptions.IgnoreCase,
        TimeSpan.FromMilliseconds(100));

    internal static string RedactSensitive(string text)
    {
        try
        {
            return LabeledSensitive.Replace(
                SensitiveToken.Replace(text, "[omitido]"),
                m => m.Groups["rotulo"].Value + "[omitido]");
        }
        catch (RegexMatchTimeoutException) { return "[omitido]"; }
    }

    private static void Write(string level, string area, string message, Exception? ex)
    {
        // MF-LOG-FORA-DA-TRAVA (R-08 residual): formatar a linha é
        // trabalho puro e caro (regex de redação com timeout, tetos,
        // cultura) e rodava DENTRO da trava global — um registro lento
        // segurava todos os outros e quem chamava. Formata fora; a
        // trava cobre só o estado compartilhado de verdade: rotação
        // e o acréscimo no arquivo (linha inteira de uma vez, sem
        // intercalar com outro registro).
        string line;
        try { line = FormatLine(DateTimeOffset.Now, level, area, message, ex); }
        catch (Exception logEx) when (logEx is IOException
            or UnauthorizedAccessException
            or System.Security.SecurityException
            or NotSupportedException
            or ArgumentException)
        {
            return;
        }
        try
        {
            // Pasta de dados (ou logs) atrás de link: o log não
            // grava no alvo e também não tem onde avisar — só volta.
            if (AppSettings.FolderIsLink() || AppSettings.IsLink(Folder)
                || AppSettings.IsLink(FilePath)
                || AppSettings.IsLink(FilePath + ".1"))
                return;
            lock (Gate)
            {
                Directory.CreateDirectory(Folder);
                if (File.Exists(FilePath) && new FileInfo(FilePath).Length > MaxBytes)
                {
                    string old = FilePath + ".1";
                    if (File.Exists(old)) File.Delete(old);
                    File.Move(FilePath, old);
                }
                File.AppendAllText(FilePath, line + Environment.NewLine, Encoding.UTF8);
            }
        }
        catch (Exception logEx) when (logEx is IOException
            or UnauthorizedAccessException
            or System.Security.SecurityException
            or NotSupportedException
            or ArgumentException)
        {
            // Diagnóstico é acessório: nunca transformar falha de log em crash.
        }
    }
}


