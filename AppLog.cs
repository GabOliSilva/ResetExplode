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
                string line = $"{DateTimeOffset.Now:yyyy-MM-ddTHH:mm:ss.fffzzz} [{level}] [{area}] {message}";
                if (ex != null)
                    line += $" | {ex.GetType().Name}: {ex.Message}";
                File.AppendAllText(FilePath, line + Environment.NewLine, Encoding.UTF8);
            }
        }
        catch (Exception logEx) when (logEx is IOException or UnauthorizedAccessException)
        {
            // Diagnóstico é acessório: nunca transformar falha de log em crash.
        }
    }
}
