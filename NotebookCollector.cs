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
    internal sealed record Result(
        NotebookIdentity Identity, NotebookSpecs Specs, UsbSection Usb);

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
        Query("SELECT Name FROM Win32_Processor", mo =>
        {
            if (cpu != null) return;
            if (NotebookProfile.Clean(Text(mo, "Name")) is { } cpuName)
                cpu = GameCatalog.ShortCpuName(cpuName);
        });

        var gpus = new List<string>();
        var screenCandidates = new List<string?>();
        Query("SELECT Name, CurrentHorizontalResolution, CurrentVerticalResolution, " +
              "CurrentRefreshRate, ConfigManagerErrorCode FROM Win32_VideoController", mo =>
        {
            string? rawName = Text(mo, "Name");
            // Adapter virtual/remoto e placa desabilitada ou com erro
            // (ConfigManagerErrorCode != 0) não são a placa nem a tela
            // do notebook: resolução de Parsec 4K não vence a tela real.
            if (NotebookProfile.IsVirtualAdapter(rawName)) return;
            int? errorCode = ConfigErrorCode(mo["ConfigManagerErrorCode"]);
            if (VideoHasKnownError(errorCode))
                return;
            if (NotebookProfile.Clean(rawName) is { } cleanGpu &&
                GameCatalog.DisplayGpuName(cleanGpu) is { Length: > 0 } name &&
                !gpus.Contains(name, StringComparer.OrdinalIgnoreCase))
                gpus.Add(name);
            // Sem código lido, a placa entra pelo nome, mas a
            // resolução dela NÃO vira candidata a tela: código
            // desconhecido não é código 0 (saudável) inventado
            // (F01) — só leitura confirmada como saudável disputa
            // a tela do notebook.
            if (!VideoScreenTrusted(errorCode)) return;
            int w = SystemInfoCollector.SafeInt(mo["CurrentHorizontalResolution"]);
            int h = SystemInfoCollector.SafeInt(mo["CurrentVerticalResolution"]);
            int hz = SystemInfoCollector.SafeInt(mo["CurrentRefreshRate"]);
            screenCandidates.Add(NotebookProfile.ScreenText(w, h, hz));
        });

        // Painel interno identificado pela conexao/EDID tem
        // prioridade: a resolucao do monitor externo nao e a tela
        // do notebook. Sem painel identificado, a reserva so vale
        // com uma unica leitura de video aproveitavel
        // (PickFallbackScreen): com varias saidas, a maior
        // resolucao atual pode ser a do monitor externo (F06-1);
        // e num notebook ela nem assim vale, porque a unica
        // leitura pode ser a do externo de tampa fechada (C-9) —
        // ResolveScreen decide pela ausencia honesta.
        string? screen = NotebookProfile.ResolveScreen(
            identity.Kind, PanelScreen(),
            NotebookProfile.PickFallbackScreen(screenCandidates));

        ulong ramBytes = 0;
        Query("SELECT Capacity FROM Win32_PhysicalMemory", mo =>
            ramBytes = SystemInfoCollector.SaturatingAdd(
                ramBytes, SystemInfoCollector.SafeULong(mo["Capacity"])));
        double ramGb = ramBytes > 0
            ? Math.Round(ramBytes / 1024.0 / 1024 / 1024) : 0;

        var diskCounts = new List<KeyValuePair<string, int>>();
        Query("SELECT Model, Size, InterfaceType FROM Win32_DiskDrive", mo =>
        {
            string? rawModel = Text(mo, "Model");
            if (!NotebookProfile.IsInternalStorage(
                    rawModel, Text(mo, "InterfaceType"),
                    SystemInfoCollector.SafeULong(mo["Size"])))
                return;
            string size = SystemInfoCollector.DiskCapacity(mo["Size"]);
            if (NotebookProfile.Clean(DiskHealth.DiskDisplayName(rawModel)) is { } diskModel)
            {
                string entry = size != "—" ? $"{diskModel} ({size})" : diskModel;
                int at = diskCounts.FindIndex(d =>
                    d.Key.Equals(entry, StringComparison.OrdinalIgnoreCase));
                if (at >= 0)
                    diskCounts[at] = new KeyValuePair<string, int>(
                        diskCounts[at].Key, diskCounts[at].Value + 1);
                else if (diskCounts.Count < 3)
                    diskCounts.Add(new KeyValuePair<string, int>(entry, 1));
            }
        });
        // Dois SSDs idênticos são dois discos, não um: "2× modelo".
        var disks = diskCounts
            .Select(d => d.Value > 1 ? $"{d.Value}× {d.Key}" : d.Key)
            .ToList();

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
        return new Result(identity, specs, CollectUsb());
    }

    /// <summary>
    /// Só o tipo da máquina (notebook, mesa ou desconhecido) para o
    /// "My home" da Visão geral: lê as mesmas 3 fontes da identidade
    /// da coleta completa (sistema, chassis e bateria) em vez das
    /// ~15 consultas inteiras, porque a Dash só precisa da silhueta.
    /// Falha de uma fonte vira ausência daquela parte, como na coleta
    /// completa, e o DetectKind decide sem chute.
    /// </summary>
    internal static NotebookKind CollectKind()
    {
        int pcSystemType = 0;
        var chassis = new List<int>();
        Query("SELECT PCSystemType FROM Win32_ComputerSystem",
            mo => pcSystemType = SystemInfoCollector.SafeInt(mo["PCSystemType"]));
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
            AppLog.WarnOnce("notebook",
                "Falha ao ler a bateria ao detectar o tipo do computador.", ex);
        }
        return NotebookProfile.DetectKind(chassis, pcSystemType, battery != null);
    }

    /// <summary>
    /// Tela do painel interno: monitores ativos do root\\wmi cuja
    /// tecnologia de saida prova painel interno (NotebookProfile.
    /// IsInternalOutputTechnology), casados pela chave de instancia
    /// com o maior modo de video aceito por cada um
    /// (WmiMonitorListedSupportedSourceModes — a resolucao nativa
    /// do EDID). Falha de leitura vira null e quem chamou mantem a
    /// regra das placas de video: ausencia, nunca tela errada nova.
    /// </summary>
    private static string? PanelScreen()
    {
        try
        {
            var internalKeys = new HashSet<string>(
                StringComparer.OrdinalIgnoreCase);
            QueryWmiRoot(
                "SELECT InstanceName, VideoOutputTechnology, Active " +
                "FROM WmiMonitorConnectionParams",
                mo =>
                {
                    if (mo["Active"] is not true) return;
                    if (NotebookProfile.MonitorInstanceKey(
                            Text(mo, "InstanceName")) is { } key &&
                        NotebookProfile.IsInternalOutputTechnology(
                            SystemInfoCollector.SafeInt(
                                mo["VideoOutputTechnology"])))
                        internalKeys.Add(key);
                });
            if (internalKeys.Count == 0) return null;

            var readings = new List<MonitorReading>();
            QueryWmiRoot(
                "SELECT InstanceName, MonitorSourceModes " +
                "FROM WmiMonitorListedSupportedSourceModes",
                mo =>
                {
                    if (NotebookProfile.MonitorInstanceKey(
                            Text(mo, "InstanceName")) is not { } key ||
                        !internalKeys.Contains(key))
                        return;
                    int bestW = 0, bestH = 0, bestHz = 0;
                    if (mo["MonitorSourceModes"] is Array modes)
                        foreach (object item in modes)
                        {
                            if (item is not ManagementBaseObject mode)
                                continue;
                            int w = SystemInfoCollector.SafeInt(
                                mode["HorizontalActivePixels"]);
                            int h = SystemInfoCollector.SafeInt(
                                mode["VerticalActivePixels"]);
                            if ((long)w * h <= (long)bestW * bestH)
                                continue;
                            bestW = w; bestH = h;
                            var rate = mode["VerticalRefreshRate"] as ManagementBaseObject;
                            bestHz = NotebookParsing.RefreshHz(
                                rate?["Numerator"], rate?["Denominator"]);
                        }
                    if (bestW > 0 && bestH > 0)
                        readings.Add(new MonitorReading(
                            true, bestW, bestH, bestHz));
                });
            return NotebookProfile.PickInternalScreen(readings);
        }
        catch (Exception ex)
        {
            AppLog.WarnOnce("notebook",
                "Falha ao identificar o painel interno (WMI).", ex);
            return null;
        }
    }

    /// <summary>Consulta no namespace root\\wmi (classes de monitor),
    /// com a mesma contencao das demais: falha vira ausencia.</summary>
    private static void QueryWmiRoot(
        string wql, Action<ManagementObject> read)
    {
        var scope = new ManagementScope(@"\\.\\root\\wmi");
        scope.Connect();
        using var searcher = new ManagementObjectSearcher(
            scope, new ObjectQuery(wql));
        foreach (ManagementObject mo in WmiQuery.Objects(searcher))
            read(mo);
    }

    /// <summary>
    /// Conectores USB/USB-C pelo que o Windows expõe: controladoras
    /// (Win32_USBController), hubs (Win32_USBHub), dispositivos USB
    /// conectados (Win32_PnPEntity) ligados à controladora pela
    /// associação Win32_USBControllerDevice, e evidência de USB-C do
    /// firmware (UCSI/controladora Type-C/Thunderbolt pelo nome).
    /// DeviceID só é usado para casar dispositivo com controladora
    /// aqui dentro: nunca é exibido nem exportado, porque a instância
    /// de aparelho USB pode conter o serial dele.
    /// </summary>
    /// <summary>Teto da leitura USB: alem dele a contagem vira
    /// "64+" honesto em vez de numero exato inventado.</summary>
    private const int MaxUsbDevices = 64;

    private static UsbSection CollectUsb()
    {
        var controllerNames = new List<string?>();
        var controllerById = new Dictionary<string, string?>(
            StringComparer.OrdinalIgnoreCase);
        Query("SELECT Name, DeviceID FROM Win32_USBController", mo =>
        {
            string? name = Text(mo, "Name");
            controllerNames.Add(name);
            if (Text(mo, "DeviceID") is { } id)
                controllerById[id] = name;
        });

        var hubPorts = new Dictionary<string, int>(
            StringComparer.OrdinalIgnoreCase);
        // NumberOfPorts nem todo provedor expõe: consulta separada,
        // cuja falha vira só ausência da contagem declarada.
        Query("SELECT DeviceID, NumberOfPorts FROM Win32_USBHub", mo =>
        {
            if (Text(mo, "DeviceID") is { } id)
                hubPorts[id] = SystemInfoCollector.SafeInt(mo["NumberOfPorts"]);
        });
        var hubs = new List<UsbHubReading>();
        Query("SELECT Name, DeviceID FROM Win32_USBHub", mo =>
        {
            string? id = Text(mo, "DeviceID");
            int? ports = id != null && hubPorts.TryGetValue(id, out int p)
                ? p : null;
            hubs.Add(new UsbHubReading(Text(mo, "Name"), ports));
        });

        var busByDevice = new Dictionary<string, string?>(
            StringComparer.OrdinalIgnoreCase);
        Query("SELECT Antecedent, Dependent FROM Win32_USBControllerDevice",
            mo =>
            {
                string? controllerId = NotebookParsing.DeviceIdFromPath(Text(mo, "Antecedent"));
                string? deviceId = NotebookParsing.DeviceIdFromPath(Text(mo, "Dependent"));
                if (controllerId != null && deviceId != null &&
                    controllerById.TryGetValue(controllerId, out string? name))
                    busByDevice[deviceId] = UsbConnectors.Classify(name).Label;
            });

        var devices = new List<UsbDeviceReading>();
        bool devicesTruncated = false;
        Query("SELECT Name, DeviceID, ConfigManagerErrorCode " +
              "FROM Win32_PnPEntity WHERE DeviceID LIKE 'USB%'", mo =>
        {
            string? id = Text(mo, "DeviceID");
            // Só o enumerador USB (USB\...): USBSTOR e afins são o
            // mesmo aparelho por outra classe e duplicariam a lista.
            if (id == null ||
                !id.StartsWith(@"USB\", StringComparison.OrdinalIgnoreCase))
                return;
            // 45 = dispositivo não presente (fantasma de aparelho
            // que já foi plugado um dia, não o conectado agora).
            if (IsNotPresentCode(ConfigErrorCode(mo["ConfigManagerErrorCode"])))
                return;
            string? name = Text(mo, "Name");
            // Hub já aparece na parte de hubs; repetir como aparelho
            // conectado inflaria a contagem.
            if (UsbConnectors.IsRootHub(name) ||
                (name != null &&
                 name.Contains("USB Hub", StringComparison.OrdinalIgnoreCase)))
                return;
            busByDevice.TryGetValue(id, out string? bus);
            // Teto so depois de todos os filtros: fantasma, hub e
            // outra classe nao contam nem marcam truncamento; so o
            // 65o aparelho elegivel marca.
            if (!UsbConnectors.AddCapped(devices,
                    new UsbDeviceReading(name, bus), MaxUsbDevices))
                devicesTruncated = true;
        });

        var platform = new List<string?>();
        bool platformTruncated = false;
        Query("SELECT Name, ConfigManagerErrorCode FROM Win32_PnPEntity " +
              "WHERE Name LIKE '%UCSI%' " +
              "OR Name LIKE '%Connector Manager%' " +
              "OR Name LIKE '%Thunderbolt%' " +
              "OR Name LIKE '%Type-C%Controller%' " +
              "OR Name LIKE '%USB-C%Controller%'", mo =>
        {
            // 45 = dispositivo não presente: um Thunderbolt/UCSI
            // fantasma (dock que já foi plugado um dia) não é
            // evidência de porta USB-C nesta máquina agora.
            if (IsNotPresentCode(ConfigErrorCode(mo["ConfigManagerErrorCode"])))
                return;
            if (!UsbConnectors.AddCapped(platform, Text(mo, "Name"), MaxUsbDevices))
                platformTruncated = true;
        });

        return UsbConnectors.Build(new UsbRawReading(
            controllerNames, hubs, devices, platform,
            devicesTruncated, platformTruncated));
    }

    /// <summary>Código de erro do ConfigManager como leitura com
    /// ausência (F01): ausente ou ilegível vira null, nunca 0
    /// inventado — SafeInt devolveria 0 e trataria leitura falha
    /// como dispositivo saudável.</summary>
    internal static int? ConfigErrorCode(object? v) =>
        SystemInfoCollector.RawInt(v);

    /// <summary>Erro conhecido de placa de vídeo: código lido e
    /// diferente de zero. Código desconhecido (null) não é erro
    /// provado — a placa não é descartada só pela ausência.</summary>
    internal static bool VideoHasKnownError(int? errorCode) =>
        errorCode is int code && code != 0;

    /// <summary>Tela só é disputada por placa com saúde lida e
    /// confirmada (código exatamente 0).</summary>
    internal static bool VideoScreenTrusted(int? errorCode) =>
        errorCode == 0;

    /// <summary>45 = dispositivo não presente (fantasma). Código
    /// desconhecido não prova fantasma: sem o 45 lido, o aparelho
    /// não é excluído por esse filtro (mesma política dos
    /// periféricos em PeripheralInfo.IsDisconnected).</summary>
    internal static bool IsNotPresentCode(int? errorCode) =>
        errorCode == 45;

    private static string? Text(ManagementObject mo, string prop) =>
        NotebookParsing.PropertyText(mo[prop]);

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


