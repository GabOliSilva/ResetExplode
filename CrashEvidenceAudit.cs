using System.IO;
using Microsoft.Win32;

namespace ResetExplode;

/// <summary>
/// Foto somente-leitura da prontidão de evidência de tela azul: se o
/// Windows travar hoje, haverá despejo de memória para investigar?
/// Campo null = não identificado (nunca zero nem conclusão). Nenhum
/// caminho de arquivo é guardado ou exibido: só presença, contagem e
/// idade dos minidespejos.
/// </summary>
internal sealed record CrashEvidenceSnapshot(
    long? DumpType,
    bool? AutoReboot,
    bool? LogEvent,
    bool? Overwrite,
    bool? PageFileOnSystemVolume,
    int? MinidumpCount,
    double? LatestMinidumpAgeDays);

/// <summary>Veredito de prontidão, sempre sobre evidência futura.</summary>
internal enum CrashEvidenceVerdict
{
    Unknown,
    Disabled,
    AtRiskNoPageFile,
    ReadyWithCaveat,
    Ready,
}

/// <summary>
/// Auditoria somente-leitura do CrashControl do registro e da pasta de
/// minidespejos. Nunca escreve nada: o próximo passo, quando falta
/// evidência, é instrução manual para o usuário decidir.
/// </summary>
internal static class CrashEvidenceAudit
{
    private const string CrashControlPath =
        @"SYSTEM\CurrentControlSet\Control\CrashControl";
    private const string MemoryManagementPath =
        @"SYSTEM\CurrentControlSet\Control\Session Manager\Memory Management";

    internal static CrashEvidenceSnapshot Read()
    {
        (int? count, double? ageDays) = Minidumps();
        return new CrashEvidenceSnapshot(
            ReadDword(CrashControlPath, "CrashDumpEnabled"),
            ReadBool(CrashControlPath, "AutoReboot"),
            ReadBool(CrashControlPath, "LogEvent"),
            ReadBool(CrashControlPath, "Overwrite"),
            PageFileOnSystemVolume(),
            count,
            ageDays);
    }

    /// <summary>
    /// Classifica a foto. Tipo desconhecido ou ausente não vira
    /// conclusão; despejo ligado sem arquivo de paginação no volume do
    /// sistema é risco de não gravar; reinício automático ligado é
    /// ressalva (o código some da tela, mas o despejo continua).
    /// </summary>
    internal static CrashEvidenceVerdict Classify(CrashEvidenceSnapshot s) =>
        s.DumpType switch
        {
            null => CrashEvidenceVerdict.Unknown,
            0 => CrashEvidenceVerdict.Disabled,
            1 or 2 or 3 or 7 => s.PageFileOnSystemVolume == false
                ? CrashEvidenceVerdict.AtRiskNoPageFile
                // Paginação não identificada não vira conclusão positiva:
                // "deve gravar evidência" sem saber do arquivo de
                // paginação afirmava além da leitura.
                : s.AutoReboot == true || s.PageFileOnSystemVolume == null
                    ? CrashEvidenceVerdict.ReadyWithCaveat
                    : CrashEvidenceVerdict.Ready,
            _ => CrashEvidenceVerdict.Unknown,
        };

    internal static string DumpTypeText(long? dumpType) => dumpType switch
    {
        null => "não identificado",
        0 => "desligado (nenhum despejo será gravado)",
        1 => "completo",
        2 => "de núcleo (kernel)",
        3 => "pequeno (minidespejo)",
        7 => "automático",
        _ => "valor não reconhecido (" + dumpType + ")",
    };

    private static string BoolText(bool? value) => value switch
    {
        null => "não identificado",
        true => "ligado",
        false => "desligado",
    };

    /// <summary>Linhas da foto, em pt-BR, sem afirmar causa de nada.</summary>
    internal static List<string> Describe(CrashEvidenceSnapshot s)
    {
        var lines = new List<string>
        {
            "Despejo de memória em tela azul: " + DumpTypeText(s.DumpType) + ".",
            "Reinício automático após tela azul: " + BoolText(s.AutoReboot) +
                (s.AutoReboot == true
                    ? " (o código de parada some da tela; anote ou fotografe se aparecer)."
                    : "."),
            "Registrar o evento no log do sistema: " + BoolText(s.LogEvent) + ".",
            "Sobrescrever despejo anterior: " + BoolText(s.Overwrite) + ".",
            "Arquivo de paginação no volume do sistema: " +
                (s.PageFileOnSystemVolume switch
                {
                    null => "não identificado",
                    true => "presente",
                    false => "ausente (o despejo pode não ser gravado)",
                }) + ".",
            "Minidespejos guardados: " +
                (s.MinidumpCount is { } count
                    ? count + (s.LatestMinidumpAgeDays is { } age
                        ? ", o mais recente de " +
                          age.ToString("0.#",
                              System.Globalization.CultureInfo.InvariantCulture) +
                          " " + PluralText.Word(age, "dia", "dias") + " atrás"
                        : "")
                    : "não identificado") + ".",
        };
        lines.Add(Classify(s) switch
        {
            CrashEvidenceVerdict.Disabled =>
                "Veredito: se der tela azul, não haverá despejo para investigar. " +
                "Ativar o despejo pequeno ou automático nas configurações " +
                "avançadas do sistema é decisão sua; o RESET EXPLODE não muda isso.",
            CrashEvidenceVerdict.AtRiskNoPageFile =>
                "Veredito: o despejo está ligado, mas sem arquivo de paginação " +
                "no volume do sistema ele pode não ser gravado.",
            CrashEvidenceVerdict.ReadyWithCaveat =>
                "Veredito: há prontidão de evidência, com ressalva: " +
                (s.PageFileOnSystemVolume == null
                    ? "não foi possível identificar o arquivo de paginação " +
                      "no volume do sistema, então a gravação do despejo " +
                      "não está garantida."
                    : "o reinício automático esconde o código da tela."),
            CrashEvidenceVerdict.Ready =>
                "Veredito: se der tela azul, o Windows deve gravar evidência " +
                "para investigar depois.",
            _ => "Veredito: não foi possível identificar a configuração; " +
                 "nenhuma conclusão sobre evidência futura.",
        });
        return lines;
    }

    internal static string DescribeText(CrashEvidenceSnapshot s) =>
        "Prontidão de evidência de tela azul (somente leitura):\n" +
        string.Join("\n", Describe(s).Select(line => "- " + line));

    private static bool? PageFileOnSystemVolume()
    {
        try
        {
            using RegistryKey? key =
                Registry.LocalMachine.OpenSubKey(MemoryManagementPath);
            if (key?.GetValue("PagingFiles") is not string[] entries)
                return null;
            string systemDrive = Path.GetPathRoot(
                Environment.GetFolderPath(Environment.SpecialFolder.System)) ?? "";
            if (systemDrive.Length == 0) return null;
            // Só a letra da unidade é comparada; caminho nunca é guardado.
            return entries.Any(entry =>
                entry.StartsWith(systemDrive, StringComparison.OrdinalIgnoreCase));
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException
            or System.Security.SecurityException or IOException)
        {
            AppLog.WarnOnce("evidencia",
                "Leitura de paginação negada; auditoria segue com desconhecido.", ex);
            return null;
        }
    }

    /// <summary>Teto de minidespejos examinados (o normal é poucos;
    /// pasta do sistema com despejos demais não prende a auditoria).</summary>
    internal const int MaxMinidumpScan = 1_000;

    private static (int?, double?) Minidumps() =>
        MinidumpsIn(Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.Windows),
            "Minidump"), DateTime.UtcNow, MaxMinidumpScan);

    internal static (int?, double?) MinidumpsIn(
        string folder, DateTime nowUtc, int maxScan)
    {
        try
        {
            if (!Directory.Exists(folder)) return (0, null);
            // Sem teto, materializar todos os .dmp prendia a
            // auditoria; truncando, contagem e idade viram
            // desconhecidas (nunca número parcial como se fosse o
            // total), no mesmo espírito do campo null.
            var files = AppInstaller.TakeCapped(
                Directory.EnumerateFiles(folder, "*.dmp"),
                maxScan, out bool truncated);
            if (truncated)
            {
                AppLog.WarnOnce("evidencia",
                    "Minidespejos demais para examinar; contagem segue desconhecida.");
                return (null, null);
            }
            if (files.Count == 0) return (0, null);
            double ageDays = (nowUtc -
                files.Max(f => File.GetLastWriteTimeUtc(f))).TotalDays;
            return (files.Count, Math.Max(0, ageDays));
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException
            or System.Security.SecurityException or IOException)
        {
            AppLog.WarnOnce("evidencia",
                "Leitura de minidespejos negada; auditoria segue com desconhecido.", ex);
            return (null, null);
        }
    }

    private static long? ReadDword(string path, string name)
    {
        try
        {
            using RegistryKey? key = Registry.LocalMachine.OpenSubKey(path);
            return key?.GetValue(name) switch
            {
                int value when value >= 0 => value,
                long value when value >= 0 => value,
                _ => null,
            };
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException
            or System.Security.SecurityException or IOException)
        {
            AppLog.WarnOnce("evidencia",
                "Leitura de despejo negada; auditoria segue com desconhecido.", ex);
            return null;
        }
    }

    private static bool? ReadBool(string path, string name) =>
        ReadDword(path, name) switch
        {
            null => null,
            0 => false,
            _ => true,
        };
}
