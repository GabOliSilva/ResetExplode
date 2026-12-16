using System.Globalization;
using System.IO;
using System.Management;

namespace ResetExplode;

/// <summary>
/// Coleta da visualização "Meu notebook": identidade (fabricante e
/// modelo da BIOS), chassis, CPU, GPU, RAM, armazenamento, tela e
/// desgaste da bateria. Só leitura via WMI, com os prazos e a
/// contenção já adotados (WmiQuery). Número de série nunca é lido.
/// Falha de uma fonte vira ausência daquela parte, não da página.
/// </summary>
internal static class NotebookCollector
{
    internal sealed record Result(NotebookIdentity Identity, NotebookSpecs Specs);

    internal static Result Collect()
    {
        string? maker = null, model = null, family = null;
        string? vendor = null, productName = null, productVersion = null;
        int pcSystemType = 0;
        var chassis = new List<int>();

        Query("SELECT Manufacturer, Model, SystemFamily, PCSystemType FROM Win32_ComputerSystem",
            mo =>
            {
                maker = Text(mo, "Manufacturer");
                model = Text(mo, "Model");
                family = Text(mo, "SystemFamily");
                pcSystemType = SystemInfoCollector.SafeInt(mo["PCSystemType"]);
            });
        Query("SELECT Vendor, Name, Version FROM Win32_ComputerSystemProduct",
            mo =>
            {
                vendor = Text(mo, "Vendor");
                productName = Text(mo, "Name");
                productVersion = Text(mo, "Version");
            });
        Query("SELECT ChassisTypes FROM Win32_SystemEnclosure", mo =>
        {
            if (mo["ChassisTypes"] is Array types)
                foreach (object type in types)
                    chassis.Add(SystemInfoCollector.SafeInt(type));
        });

        BatterySnapshot? battery = null;
        try { battery = BatteryInfo.Snapshot(); }
        catch (Exception ex)
        {
            AppLog.WarnOnce("notebook", "Falha ao ler a bateria do notebook.", ex);
        }

        var identity = new NotebookIdentity(
            NotebookProfile.DetectKind(chassis, pcSystemType, battery != null),
            NotebookProfile.PickModel(maker, vendor),
            NotebookProfile.PickModel(model, productName, family, productVersion));

        string? cpu = null;
        Query("SELECT Name FROM Win32_Processor",
            mo => cpu ??= NotebookProfile.Clean(Text(mo, "Name")));

        var gpus = new List<string>();
        string? screen = null;
        long bestPixels = 0;
        Query("SELECT Name, CurrentHorizontalResolution, CurrentVerticalResolution, " +
              "CurrentRefreshRate FROM Win32_VideoController", mo =>
        {
            string? rawName = Text(mo, "Name");
            if (!NotebookProfile.IsVirtualAdapter(rawName) &&
                NotebookProfile.Clean(rawName) is { } name &&
                !gpus.Contains(name, StringComparer.OrdinalIgnoreCase))
                gpus.Add(name);
            int w = SystemInfoCollector.SafeInt(mo["CurrentHorizontalResolution"]);
            int h = SystemInfoCollector.SafeInt(mo["CurrentVerticalResolution"]);
            int hz = SystemInfoCollector.SafeInt(mo["CurrentRefreshRate"]);
            if (NotebookProfile.ScreenText(w, h, hz) is { } candidate &&
                (long)w * h > bestPixels)
            {
                bestPixels = (long)w * h;
                screen = candidate;
            }
        });

        ulong ramBytes = 0;
        Query("SELECT Capacity FROM Win32_PhysicalMemory", mo =>
            ramBytes = SystemInfoCollector.SaturatingAdd(
                ramBytes, SystemInfoCollector.SafeULong(mo["Capacity"])));
        double ramGb = ramBytes > 0
            ? Math.Round(ramBytes / 1024.0 / 1024 / 1024) : 0;

        var disks = new List<string>();
        Query("SELECT Model, Size, InterfaceType FROM Win32_DiskDrive", mo =>
        {
            if (disks.Count >= 3) return;
            // Pendrive e HD externo não são o armazenamento do notebook.
            string? iface = Text(mo, "InterfaceType");
            if (iface != null &&
                iface.Contains("USB", StringComparison.OrdinalIgnoreCase))
                return;
            string size = SystemInfoCollector.Bytes(mo["Size"]);
            if (NotebookProfile.Clean(Text(mo, "Model")) is { } diskModel)
            {
                string entry = size != "—" ? $"{diskModel} ({size})" : diskModel;
                if (!disks.Contains(entry, StringComparer.OrdinalIgnoreCase))
                    disks.Add(entry);
            }
        });

        double freePercent = double.NaN;
        try
        {
            string root = Path.GetPathRoot(
                Environment.GetFolderPath(Environment.SpecialFolder.System)) ?? "";
            var drive = new DriveInfo(root);
            if (drive.IsReady && drive.TotalSize > 0)
                freePercent = 100.0 * drive.AvailableFreeSpace / drive.TotalSize;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException
                                       or ArgumentException)
        {
            AppLog.WarnOnce("notebook", "Falha ao ler o espaço livre do disco do sistema.", ex);
        }

        var specs = new NotebookSpecs(
            cpu, gpus, ramGb,
            disks.Count > 0 ? string.Join(" · ", disks) : null,
            freePercent, screen, battery?.WearPercent);
        return new Result(identity, specs);
    }

    private static string? Text(ManagementObject mo, string prop) =>
        mo[prop]?.ToString();

    private static void Query(string wql, Action<ManagementObject> read)
    {
        try
        {
            using var searcher = new ManagementObjectSearcher(wql);
            foreach (ManagementObject mo in WmiQuery.Objects(searcher))
                read(mo);
        }
        catch (Exception ex)
        {
            // Fonte ilegível é ausência daquela parte; o detalhe fica
            // no log local, nunca cru na tela.
            AppLog.WarnOnce("notebook", "Falha ao ler dados do notebook (WMI).", ex);
        }
    }

    /// <summary>Texto da bateria no cartão: desgaste ou ausência honesta.</summary>
    internal static string BatteryText(double? wearPercent, CultureInfo culture) =>
        wearPercent is double wear && double.IsFinite(wear)
            ? $"desgaste de {Math.Clamp(wear, 0, 100).ToString("0", culture)}%"
            : "saúde não informada pelo Windows";
}
