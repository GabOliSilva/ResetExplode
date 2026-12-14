using System.IO;
using Microsoft.Win32;

namespace ResetExplode;

/// <summary>
/// Foto somente-leitura das configurações de energia relevantes para
/// desligamento/travamento. Campo null = não identificado (valor
/// ausente no plano significa padrão do plano, nunca zero).
/// </summary>
internal sealed record PowerAuditSnapshot(
    string? SchemeGuid,
    bool? FastStartup,
    bool? HibernateEnabled,
    long? SleepTimeoutAcSeconds,
    long? SleepTimeoutDcSeconds,
    long? HibernateTimeoutAcSeconds,
    long? DisplayTimeoutAcSeconds,
    long? WakeTimersAc,
    long? UsbSelectiveSuspendAc,
    long? PcieAspmAc,
    long? CpuMinPercentAc,
    long? CpuMaxPercentAc);

/// <summary>
/// Auditoria de energia somente-leitura: fotografa o estado antes de
/// mudar uma variável do checklist experimental, para o antes/depois
/// ser comparável. Lê o registro (sem parse de saída localizada do
/// powercfg) e nunca escreve nada. GUIDs são os aliases públicos do
/// powercfg (SUB_SLEEP/STANDBYIDLE, HIBERNATEIDLE, RTCWAKE, SUB_VIDEO/
/// VIDEOIDLE, SUB_USB/USBSELECTSUSPEND, SUB_PCIEXPRESS/ASPM,
/// SUB_PROCESSOR/PROCTHROTTLEMIN/MAX). Leitura negada ou valor fora do
/// formato vira "não identificado", nunca zero nem conclusão.
/// </summary>
internal static class PowerAudit
{
    private const string SchemesPath =
        @"SYSTEM\CurrentControlSet\Control\Power\User\PowerSchemes";

    internal static PowerAuditSnapshot Read()
    {
        string? scheme = ReadString(SchemesPath, "ActivePowerScheme");
        if (scheme != null && !Guid.TryParse(scheme, out _)) scheme = null;
        return new PowerAuditSnapshot(
            scheme,
            ReadBool(@"SYSTEM\CurrentControlSet\Control\Session Manager\Power",
                "HiberbootEnabled"),
            ReadBool(@"SYSTEM\CurrentControlSet\Control\Power",
                "HibernateEnabled"),
            Setting(scheme, "238c9fa8-0aad-41ed-83f4-97be242c8f20",
                "29f6c1db-86da-48c5-9fdb-f2b67b1f44da", ac: true),
            Setting(scheme, "238c9fa8-0aad-41ed-83f4-97be242c8f20",
                "29f6c1db-86da-48c5-9fdb-f2b67b1f44da", ac: false),
            Setting(scheme, "238c9fa8-0aad-41ed-83f4-97be242c8f20",
                "9d7815a6-7ee4-497e-8888-515a05f02364", ac: true),
            Setting(scheme, "7516b95f-f776-4464-8c53-06167f40cc99",
                "3c0bc021-c8a8-4e07-a973-6b14cbcb2b7e", ac: true),
            Setting(scheme, "238c9fa8-0aad-41ed-83f4-97be242c8f20",
                "bd3b718a-0680-4d9d-8ab2-e1d2b4ac806d", ac: true),
            Setting(scheme, "2a737441-1930-4402-8d77-b2bebba308a3",
                "48e6b7a6-50f5-4782-a5d4-53bb8f07e226", ac: true),
            Setting(scheme, "501a4d13-42af-4429-9fd1-a8218c268e20",
                "ee12f906-d277-404b-b6da-e5fa1a576df5", ac: true),
            Setting(scheme, "54533251-82be-4824-96c1-47b60b740d00",
                "893dee8e-2bef-41e0-89c6-b55d0929964c", ac: true),
            Setting(scheme, "54533251-82be-4824-96c1-47b60b740d00",
                "bc5038f7-23e0-4960-96da-33abaf5935ec", ac: true));
    }

    private static long? Setting(string? scheme, string subgroup,
        string setting, bool ac)
    {
        if (scheme == null) return null;
        return ReadDword(
            $@"{SchemesPath}\{scheme}\{subgroup}\{setting}",
            ac ? "ACSettingIndex" : "DCSettingIndex");
    }

    private static string? ReadString(string path, string name)
    {
        try
        {
            using RegistryKey? key = Registry.LocalMachine.OpenSubKey(path);
            return key?.GetValue(name) as string;
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException
            or System.Security.SecurityException or IOException)
        {
            AppLog.WarnOnce("energia",
                "Leitura de energia negada; auditoria segue com desconhecido.", ex);
            return null;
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
            AppLog.WarnOnce("energia",
                "Leitura de energia negada; auditoria segue com desconhecido.", ex);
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

    /// <summary>Nome conhecido do plano, ou o GUID, ou desconhecido.</summary>
    internal static string SchemeName(string? guid) => guid?.ToLowerInvariant() switch
    {
        null => "não identificado",
        "381b4222-f694-41f0-9685-ff5bb260df2e" => "Equilibrado",
        "8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c" => "Alto desempenho",
        "a1841308-3541-4fab-bc81-f71556f20b4a" => "Economia de energia",
        "e9a42b02-d5df-448d-aa00-03f14749eb61" => "Desempenho máximo",
        _ => "personalizado (" + guid + ")",
    };

    internal static string TimeoutText(long? seconds) => seconds switch
    {
        null => "não identificado (padrão do plano ou sem leitura)",
        0 => "nunca",
        < 3600 => (seconds.Value / 60) + " min",
        _ => (seconds.Value / 3600.0).ToString("0.#",
            System.Globalization.CultureInfo.InvariantCulture) + " h",
    };

    private static string BoolText(bool? value) => value switch
    {
        null => "não identificado",
        true => "ligado",
        false => "desligado",
    };

    private static string IndexText(long? value, params string[] names) =>
        value is { } v && v >= 0 && v < names.Length
            ? names[v]
            : "não identificado (padrão do plano ou sem leitura)";

    /// <summary>Linhas da foto, em pt-BR, sem recomendar troca.</summary>
    internal static List<string> Describe(PowerAuditSnapshot s)
    {
        var lines = new List<string>
        {
            "Plano de energia ativo: " + SchemeName(s.SchemeGuid) + ".",
            "Inicialização Rápida: " + BoolText(s.FastStartup) +
                (s.FastStartup == true
                    ? " (desligar pelo menu não desliga tudo; falha de " +
                      "Inicialização Rápida pode parecer corte)."
                    : "."),
            "Hibernação: " + BoolText(s.HibernateEnabled) + ".",
            "Suspender após (tomada): " + TimeoutText(s.SleepTimeoutAcSeconds) +
                "; (bateria): " + TimeoutText(s.SleepTimeoutDcSeconds) + ".",
            "Hibernar após (tomada): " + TimeoutText(s.HibernateTimeoutAcSeconds) + ".",
            "Desligar a tela após (tomada): " + TimeoutText(s.DisplayTimeoutAcSeconds) + ".",
            "Timers de despertar (tomada): " +
                IndexText(s.WakeTimersAc, "desligados", "ligados",
                    "só os importantes") + ".",
            "Suspensão seletiva USB (tomada): " +
                IndexText(s.UsbSelectiveSuspendAc, "desligada", "ligada") + ".",
            "Gerenciamento de energia do link PCIe/ASPM (tomada): " +
                IndexText(s.PcieAspmAc, "desligado", "economia moderada",
                    "economia máxima") + ".",
            "Estado do processador (tomada): mínimo " +
                (s.CpuMinPercentAc is { } min && min is >= 0 and <= 100
                    ? min + "%" : "não identificado") +
                ", máximo " +
                (s.CpuMaxPercentAc is { } max && max is >= 0 and <= 100
                    ? max + "%" : "não identificado") + ".",
        };
        return lines;
    }

    internal static string DescribeText(PowerAuditSnapshot s) =>
        "Auditoria de energia (somente leitura; fotografe antes de mudar " +
        "uma variável do checklist):\n" +
        string.Join("\n", Describe(s).Select(line => "- " + line));
}
