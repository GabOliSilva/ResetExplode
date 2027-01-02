using System.ComponentModel;
using System.Diagnostics;
using System.Security.Principal;

namespace ResetExplode;

/// <summary>
/// Ações que podem exigir administrador. Lista fechada e tipada: nenhum texto livre
/// do usuário ou da linha de comando vira ação administrativa.
/// </summary>
public enum AdminAction
{
    ApplyAdminTweak,
    RestoreTweaks,
    RemoveUsbGhosts,
    FreeComNumbers,
    RestoreComNumbers,
    ReinstallSerialDriver,
    InstallSerialDriver,
    InstallAllSerialDrivers,
    RemoveSerialDriverPackage,
    RestoreSerialDrivers,
    ToggleMachineStartup,
    RemoveMachineStartup,
    RestoreMachineStartup,
    ReadCpuSensors,
    InstallSensorService,
    RemoveSensorService,
}

public enum ElevationDecision
{
    Allowed,
    NeedsElevation,
}

/// <summary>
/// Fronteira de privilégio do app principal (asInvoker): decide se a ação pode
/// seguir, relança o próprio executável elevado sob demanda e carrega apenas o
/// contexto tipado da ação. O contexto nunca executa a ação sozinho: depois de
/// reabrir como administrador, o usuário repete a ação e confirma de novo.
/// </summary>
public static class Privilege
{
    public static bool IsElevated =>
        new WindowsPrincipal(WindowsIdentity.GetCurrent())
            .IsInRole(WindowsBuiltInRole.Administrator);

    public static ElevationDecision Decide(bool isElevated) =>
        isElevated ? ElevationDecision.Allowed : ElevationDecision.NeedsElevation;

    public static string Describe(AdminAction action) => action switch
    {
        AdminAction.ApplyAdminTweak => "aplicar um ajuste do Windows que exige administrador",
        AdminAction.RestoreTweaks => "restaurar os ajustes do Windows",
        AdminAction.RemoveUsbGhosts => "remover registros antigos de dispositivos USB",
        AdminAction.FreeComNumbers => "liberar números COM presos",
        AdminAction.RestoreComNumbers => "restaurar as reservas de números COM",
        AdminAction.ReinstallSerialDriver => "reinstalar um driver serial",
        AdminAction.InstallSerialDriver => "instalar um driver serial",
        AdminAction.InstallAllSerialDrivers => "instalar os drivers seriais incluídos",
        AdminAction.RemoveSerialDriverPackage => "remover um pacote de driver serial",
        AdminAction.RestoreSerialDrivers => "restaurar drivers seriais removidos",
        AdminAction.ToggleMachineStartup => "alterar um programa de inicialização de todos os usuários",
        AdminAction.RemoveMachineStartup => "remover um programa de inicialização de todos os usuários",
        AdminAction.RestoreMachineStartup => "restaurar programas de inicialização de todos os usuários",
        AdminAction.ReadCpuSensors => "ler os sensores internos da CPU (temperatura e consumo)",
        AdminAction.InstallSensorService => "instalar o serviço de sensores (lê a CPU sem abrir como administrador)",
        AdminAction.RemoveSensorService => "remover o serviço de sensores",
        _ => throw new ArgumentOutOfRangeException(nameof(action), action, "Ação administrativa desconhecida."),
    };

    /// <summary>Token estável da ação para o relançamento elevado (sem texto livre).</summary>
    public static string Token(AdminAction action) => action switch
    {
        AdminAction.ApplyAdminTweak => "apply-admin-tweak",
        AdminAction.RestoreTweaks => "restore-tweaks",
        AdminAction.RemoveUsbGhosts => "remove-usb-ghosts",
        AdminAction.FreeComNumbers => "free-com-numbers",
        AdminAction.RestoreComNumbers => "restore-com-numbers",
        AdminAction.ReinstallSerialDriver => "reinstall-serial-driver",
        AdminAction.InstallSerialDriver => "install-serial-driver",
        AdminAction.InstallAllSerialDrivers => "install-all-serial-drivers",
        AdminAction.RemoveSerialDriverPackage => "remove-serial-driver-package",
        AdminAction.RestoreSerialDrivers => "restore-serial-drivers",
        AdminAction.ToggleMachineStartup => "toggle-machine-startup",
        AdminAction.RemoveMachineStartup => "remove-machine-startup",
        AdminAction.RestoreMachineStartup => "restore-machine-startup",
        AdminAction.ReadCpuSensors => "read-cpu-sensors",
        AdminAction.InstallSensorService => "install-sensor-service",
        AdminAction.RemoveSensorService => "remove-sensor-service",
        _ => throw new ArgumentOutOfRangeException(nameof(action), action, "Ação administrativa desconhecida."),
    };

    public static string RelaunchArgument(AdminAction action) => "--admin-action=" + Token(action);

    /// <summary>
    /// Lê o contexto de relançamento de forma estrita: só aceita exatamente um
    /// argumento, com token da lista fechada. Qualquer outra coisa é ignorada
    /// (abertura normal, sem contexto) em vez de ser interpretada.
    /// </summary>
    public static AdminAction? ParseRelaunchAction(IReadOnlyList<string> args)
    {
        if (args.Count != 1) return null;
        foreach (AdminAction action in Enum.GetValues<AdminAction>())
            if (string.Equals(args[0], RelaunchArgument(action), StringComparison.Ordinal))
                return action;
        return null;
    }

    internal static ProcessStartInfo BuildRelaunchStartInfo(string exePath, AdminAction action)
    {
        if (string.IsNullOrWhiteSpace(exePath))
            throw new InvalidOperationException("Executável não localizado.");
        return new ProcessStartInfo(exePath)
        {
            UseShellExecute = true,
            Verb = "runas",
            Arguments = RelaunchArgument(action),
        };
    }

    /// <summary>
    /// Relança o próprio executável como administrador (UAC do Windows).
    /// Retorna false se a elevação foi recusada ou está indisponível.
    /// </summary>
    public static bool TryRelaunchElevated(AdminAction action)
    {
        try
        {
            string exe = Environment.ProcessPath
                         ?? throw new InvalidOperationException("Executável não localizado.");
            Process.Start(BuildRelaunchStartInfo(exe, action))?.Dispose();
            return true;
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
        {
            AppLog.Warn("privilegio", "Elevação recusada ou indisponível.", ex);
            return false;
        }
    }
}
