using System.IO;
using System.Text;

namespace ResetExplode;

/// <summary>
/// Log local de diagnóstico, sem telemetria externa e sem dados pessoais.
/// Falha ao gravar log nunca derruba o aplicativo.
/// </summary>
public static class AppLog
{
    private static readonly object Gate = new();
    private const long MaxBytes = 1_000_000;

    public static string Folder => Path.Combine(AppSettings.Folder, "logs");
    public static string FilePath => Path.Combine(Folder, "reset-explode.log");

    public static void Info(string area, string message) => Write("INFO", area, message, null);
    public static void Warn(string area, string message, Exception? ex = null) => Write("WARN", area, message, ex);
    public static void Error(string area, string message, Exception? ex = null) => Write("ERROR", area, message, ex);

    /// <summary>
    /// Uma entrada = uma linha: quebras de linha da área/mensagem/exceção viram espaço,
    /// para o log continuar legível e pesquisável linha a linha.
    /// </summary>
    internal static string FormatLine(DateTimeOffset when, string level, string? area, string? message, Exception? ex)
    {
        static string OneLine(string? text) =>
            string.IsNullOrEmpty(text) ? "" : text.Replace('\r', ' ').Replace('\n', ' ').Trim();
        string line = $"{when:yyyy-MM-ddTHH:mm:ss.fffzzz} [{OneLine(level)}] [{OneLine(area)}] {OneLine(message)}";
        if (ex != null)
            line += $" | {ex.GetType().Name}: {OneLine(ex.Message)}";
        return line;
    }

    private static void Write(string level, string area, string message, Exception? ex)
    {
        try
        {
            lock (Gate)
            {
                Directory.CreateDirectory(Folder);
                if (File.Exists(FilePath) && new FileInfo(FilePath).Length > MaxBytes)
                {
                    string old = FilePath + ".1";
                    if (File.Exists(old)) File.Delete(old);
                    File.Move(FilePath, old);
                }
                string line = FormatLine(DateTimeOffset.Now, level, area, message, ex);
                File.AppendAllText(FilePath, line + Environment.NewLine, Encoding.UTF8);
            }
        }
        catch (Exception logEx) when (logEx is IOException or UnauthorizedAccessException)
        {
            // Diagnóstico é acessório: nunca transformar falha de log em crash.
        }
    }
}

