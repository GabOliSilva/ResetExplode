using System.IO;
using System.Management;
using System.Globalization;
using Microsoft.Win32;

namespace ResetExplode;

/// <summary>Coleta informações estáticas do sistema via WMI.</summary>
public static class SystemInfoCollector
{
    public static List<InfoNode> Collect()
    {
        var roots = new List<InfoNode>();
        Safe(roots, "Sistema operacional", CollectOs);
        Safe(roots, "Placa-mãe e BIOS", CollectBoard);
        Safe(roots, "Chipset e controladoras", CollectControllers);
        Safe(roots, "Segurança da plataforma", CollectPlatformSecurity);
        Safe(roots, "Processador", CollectCpu);
        Safe(roots, "Memória RAM", CollectRam);
        Safe(roots, "Placa de vídeo", CollectGpu);
        Safe(roots, "Monitor", CollectMonitors);
        Safe(roots, "Áudio", CollectAudio);
        Safe(roots, "Câmera e Bluetooth", CollectCameraBluetooth);
        Safe(roots, "Periféricos", CollectPeripherals);
        Safe(roots, "Rede", CollectNetwork);
        Safe(roots, "Armazenamento", CollectDisks);
        CollectUpsSection(roots);
        return roots;
    }

    /// <summary>Número cru do WMI como int?: ausente ou ilegível
    /// vira null (ausência), nunca 0 inventado — SafeInt serve
    /// para campos em que 0 é leitura válida conhecida, não para
    /// carga/disponibilidade de nobreak.</summary>
    internal static int? RawInt(object? v)
    {
        // Só tipo numérico de verdade vira número: texto ilegível
        // não pode virar 0 (0 % de carga seria invenção) e valor
        // acima de int (a sentinela uint32 4294967295) estoura a
        // conversão e vira ausência, nunca número negativo.
        if (v is not (byte or sbyte or short or ushort or int or uint or long or ulong))
            return null;
        try { return Convert.ToInt32(v, CultureInfo.InvariantCulture); }
        catch { return null; }
    }

    /// <summary>Número cru do WMI como long?: mesma régua do
    /// RawInt, para contadores que passam de int (bytes de E/S
    /// por segundo, memória de trabalho). Ausente, texto ou
    /// estouro de conversão viram null (ausência), nunca número
    /// inventado nem negativo por overflow.</summary>
    internal static long? RawLong(object? v)
    {
        if (v is not (byte or sbyte or short or ushort or int or uint or long or ulong))
            return null;
        try { return Convert.ToInt64(v, CultureInfo.InvariantCulture); }
        catch { return null; }
    }

    /// <summary>Nobreak (UPS) pelo Win32_UninterruptiblePowerSupply.
    /// Diferente das outras seções, esta só entra na ficha quando
    /// há um nobreak de verdade (UpsInfo.ShouldShowSection): a
    /// maioria dos computadores não tem um, e seção vazia com
    /// "Não identificado" ensinaria ausência onde o certo é a
    /// seção nem existir. Falha da consulta também não cria
    /// seção — sem leitura não se afirma nem presença nem
    /// ausência; o detalhe fica no log local.</summary>
    private static void CollectUpsSection(List<InfoNode> roots)
    {
        int collected = 0;
        var node = new InfoNode { Header = UpsInfo.SectionTitle };
        try
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var mo in Query(
                "SELECT Name, Description, Status, Availability, EstimatedChargeRemaining, EstimatedRunTime, TimeOnBackup, PNPDeviceID FROM Win32_UninterruptiblePowerSupply"))
            {
                string name = S(mo, "Name");
                if (UpsInfo.DedupeKey(S(mo, "PNPDeviceID"), name) is { } key
                    && !seen.Add(key))
                    continue;
                if (UpsInfo.DisplayName(name, S(mo, "Description")) is not { } display)
                    continue;
                var dev = node.Add(display);
                collected++;
                if (UpsInfo.StatusText(S(mo, "Status")) is { } status)
                    dev.Add("Estado", status);
                if (UpsInfo.AvailabilityText(RawInt(mo["Availability"])) is { } availability)
                    dev.Add("Disponibilidade", availability);
                if (UpsInfo.ChargeText(RawInt(mo["EstimatedChargeRemaining"])) is { } charge)
                    dev.Add("Carga da bateria", charge);
                if (UpsInfo.RuntimeText(RawInt(mo["EstimatedRunTime"])) is { } runtime)
                    dev.Add("Autonomia estimada", runtime);
                if (UpsInfo.OnBackupText(RawInt(mo["TimeOnBackup"])) is { } onBackup)
                    dev.Add("Tempo na bateria", onBackup);
            }
        }
        catch (Exception ex)
        {
            AppLog.WarnOnce("sistema", "Falha ao ler o nobreak (UPS).", ex);
        }
        if (UpsInfo.ShouldShowSection(collected))
            roots.Add(node);
    }

    private static void Safe(List<InfoNode> roots, string title, Action<InfoNode> fill)
    {
        var node = new InfoNode { Header = title };
        try { fill(node); }
        catch (Exception ex)
        {
            // Mensagem crua pode trazer hostname/usuário/serial: na tela e
            // no relatório vai texto genérico; o detalhe fica no log local
            // (que redige dado pessoal antes de gravar).
            AppLog.WarnOnce("sistema", $"Falha ao ler {title}.", ex);
            node.Add("Erro ao ler", "não foi possível ler esta seção (detalhe no log local)");
        }
        roots.Add(node);
    }

    private static IEnumerable<ManagementObject> Query(string wql)
    {
        using var searcher = new ManagementObjectSearcher(wql);
        foreach (ManagementObject mo in WmiQuery.Objects(searcher))
            yield return mo;
    }

    private static string S(ManagementObject mo, string prop) => BoolText(mo[prop]);

    /// <summary>Valor do WMI como texto; bool vira Sim/Não, nunca True/False cru.</summary>
    /// <summary>ECC em três estados: Sim só com largura total maior
    /// que a de dados; Não só com larguras legíveis e iguais; sem
    /// largura informada (comum em notebook) é ausência, não "Não".</summary>
    internal static string EccText(IEnumerable<(int DataW, int TotalW)> mods)
    {
        var list = mods.ToList();
        if (list.Any(m => m.DataW > 0 && m.TotalW > m.DataW))
            return "Sim (correção de erros)";
        if (list.Any(m => m.DataW > 0 && m.TotalW == m.DataW))
            return "Não";
        return "O Windows não informou";
    }

    /// <summary>Fabricante da CPU sem a string CPUID crua: o WMI
    /// devolve "GenuineIntel"/"AuthenticAMD", que nao e nome de
    /// fabricante para quem le. Desconhecido passa como veio.</summary>
    internal static string CpuMakerName(string? maker)
    {
        string t = (maker ?? "").Trim();
        return t switch
        {
            "GenuineIntel" => "Intel",
            "AuthenticAMD" => "AMD",
            _ => t.Length > 0 ? t : "—",
        };
    }

    /// <summary>Fabricante da RAM: o WMI as vezes devolve o codigo
    /// hexadecimal JEDEC do fabricante ("80CE") em vez do nome.
    /// Codigo conhecido vira nome; codigo hexadecimal fora da tabela
    /// nao e nome e nao vai para a tela como se fosse ("Fabricante:
    /// 80DA") — vira "Não identificado", sem chutar fabricante. Nome
    /// em texto passa pela caixa canonica de fabricante
    /// conhecido (a mesma da Q363): "KINGSTON" vira "Kingston";
    /// desconhecido passa como veio.</summary>
    internal static string RamMakerName(string? maker)
    {
        string t = (maker ?? "").Trim();
        if (t.Length == 0) return "—";
        string hex = t.StartsWith("0x", StringComparison.OrdinalIgnoreCase) ? t[2..] : t;
        return hex.ToUpperInvariant() switch
        {
            "80CE" => "Samsung",
            "80AD" => "SK hynix",
            "802C" => "Micron",
            "0198" => "Kingston",
            _ => hex.Length == 4 && hex.All(Uri.IsHexDigit) ? "Não identificado"
                 : NotebookProfile.KnownMakerCasing.TryGetValue(t, out string? canonical) ? canonical : t,
        };
    }

    /// <summary>Identificador de modulo de RAM (serial e part number):
    /// placeholder da BIOS nao e identificador. Zeros repetidos
    /// ("00000000"), um caractere so repetido ("XXXXXXXX") e os textos
    /// de preenchimento que Useful ja rejeita viram "—" (sem leitura),
    /// como a serial da placa-mae ja fazia; identificador real passa.</summary>
    /// <summary>Soquete da CPU para a tela: a designacao da BIOS e
    /// texto livre. Generico ("None", "Other", "CPU 1") nao informa
    /// nada e some; pacote soldado conhecido (U3E1 dos Intel moveis,
    /// FP5/FP6/FP7 dos AMD moveis) vira o que a pessoa precisa saber
    /// — a CPU e soldada; soquete de troca (AM4, LGA1700) passa.</summary>
    internal static string? SocketText(string? v)
    {
        string t = (v ?? "").Trim();
        if (t.Length == 0 || t == "—") return null;
        if (t.Equals("None", StringComparison.OrdinalIgnoreCase) ||
            t.Equals("Other", StringComparison.OrdinalIgnoreCase) ||
            t.Equals("Unknown", StringComparison.OrdinalIgnoreCase) ||
            t.Equals("CPU", StringComparison.OrdinalIgnoreCase) ||
            t.Equals("CPU 1", StringComparison.OrdinalIgnoreCase)) return null;
        // "SOCKET 0"/"SOCKET 12"/"SOCKET" puro e a designacao
        // generica da BIOS (o soquete real seria LGA1155, AM4...):
        // sem o nome do soquete, a linha some em vez de mostrar o
        // placeholder (evidencia: relatorio Win10 de 2026-12-17).
        string upper = t.ToUpperInvariant();
        if (upper == "SOCKET" ||
            (upper.StartsWith("SOCKET ", StringComparison.Ordinal) &&
             upper[7..].All(char.IsDigit))) return null;
        return t.ToUpperInvariant() switch
        {
            "U3E1" or "FP5" or "FP6" or "FP7" or "FP7R2" or "FT5" => "Soldado na placa (BGA)",
            _ => t,
        };
    }

    internal static string ModuleIdText(string? v)
    {
        string t = (v ?? "").Trim();
        if (t.Length == 0 || t == "—" || !Useful(t)) return "—";
        if (NotebookProfile.Clean(t) is null) return "—";
        if (t.All(ch => ch == t[0])) return "—";
        return t;
    }

    /// <summary>Firmware do disco: texto de preenchimento que Useful
    /// rejeita ("To be filled by O.E.M.", "Default string", versao
    /// pura) nao e firmware; sem ele a linha some em vez de mentir.</summary>
    internal static string? FirmwareText(string? v)
    {
        string t = (v ?? "").Trim();
        return t.Length > 0 && Useful(t) ? t : null;
    }

    internal static string BoolText(object? value) => value switch
    {
        null => "—",
        bool b => b ? "Sim" : "Não",
        _ => value.ToString()?.Trim() is { Length: > 0 } text ? text : "—",
    };

    internal static double SafeDouble(object? v)
    {
        try { return v == null || v is DBNull ? double.NaN : Convert.ToDouble(v, CultureInfo.InvariantCulture); }
        catch { return double.NaN; }
    }

    internal static int SafeInt(object? v)
    {
        try { return v == null || v is DBNull ? 0 : Convert.ToInt32(v, CultureInfo.InvariantCulture); }
        catch { return 0; }
    }

    /// <summary>Capacidade do WMI sem lançar: divergente/negativa vira 0
    /// (sem leitura), nunca derruba a página nem soma lixo.</summary>
    internal static ulong SafeULong(object? v) => v switch
    {
        ulong ul => ul,
        long l when l >= 0 => (ulong)l,
        uint u => u,
        int i when i >= 0 => (ulong)i,
        short sh when sh >= 0 => (ulong)sh,
        byte b => b,
        double d when double.IsFinite(d) && d is >= 0 and <= ulong.MaxValue => (ulong)d,
        string text when ulong.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out ulong parsed) => parsed,
        _ => 0,
    };

    /// <summary>Soma de capacidades saturada: transbordar ulong viraria
    /// total pequeno e mentiroso; satura no teto em vez de dar a volta.</summary>
    internal static ulong SaturatingAdd(ulong a, ulong b) =>
        ulong.MaxValue - a < b ? ulong.MaxValue : a + b;

    /// <summary>Capacidade nominal do disco físico na escala decimal
    /// (a convenção documentada do ByteSize), igual à página Saúde:
    /// o mesmo SSD de 480 GB não aparece como 480,1 GB numa página e
    /// 447,13 GB em outra, como se fosse outro disco. A RAM continua
    /// em Bytes (binária), que é a escala certa para memória.</summary>
    internal static string DiskCapacity(object? v)
    {
        double b = SafeDouble(v);
        if (!double.IsFinite(b) || b <= 0) return "—";
        long bytes = b >= long.MaxValue ? long.MaxValue : (long)b;
        return ByteSize.Decimal(bytes);
    }

    internal static string Bytes(object? v)
    {
        double b = SafeDouble(v);
        // Capacidade/total em 0 é WMI sem leitura (SafeULong devolve 0
        // no divergente), não um disco/RAM de 0 B.
        if (!double.IsFinite(b) || b <= 0) return "—";
        string[] u = { "B", "KB", "MB", "GB", "TB" };
        int i = 0;
        while (b >= 1024 && i < u.Length - 1) { b /= 1024; i++; }
        return $"{b:0.##} {u[i]}";
    }

    /// <summary>Contagem do WMI (núcleos, threads): zero/ausente
    /// é sem leitura ("—"), nunca "0" como se a CPU não tivesse
    /// núcleos — mesma régua do PositiveText, sem unidade.</summary>
    internal static string CountText(object? v)
    {
        int value = SafeInt(v);
        return value > 0 ? value.ToString(CultureInfo.InvariantCulture) : "—";
    }

    /// <summary>Valor WMI com unidade; zero/ausente é sem leitura
    /// ("—"), nunca "0 MHz"/"0 KB" como se fosse medição.</summary>
    internal static string PositiveText(object? v, string unit)
    {
        int value = SafeInt(v);
        return value > 0 ? $"{value} {unit}" : "—";
    }

    /// <summary>Resolução atual; largura/altura zeradas são sem
    /// leitura ("—"). A taxa do WMI usa 0/1 como "padrão/desconhecida"
    /// e fora de 24–1000 Hz não é medição: sem taxa confiável, mostra
    /// só a resolução, nunca "1920x1080 @ 1 Hz" — mesma régua do
    /// NotebookProfile.ScreenText.</summary>
    internal static string ResolutionText(object? width, object? height, object? refresh)
    {
        int w = SafeInt(width), h = SafeInt(height), hz = SafeInt(refresh);
        if (w <= 0 || h <= 0) return "—";
        return hz is >= 24 and <= 1000 ? $"{w}x{h} @ {hz} Hz" : $"{w}x{h}";
    }

    private static void CollectOs(InfoNode n)
    {
        int collected = 0;
        foreach (var os in Query("SELECT * FROM Win32_OperatingSystem"))
        {
            collected++;
            n.Add("Nome", S(os, "Caption"));
            n.Add("Versão", S(os, "Version"));
            n.Add("Build", S(os, "BuildNumber"));
            n.Add("Arquitetura", S(os, "OSArchitecture"));
            n.Add("Data de instalação do Windows", WmiDate(os["InstallDate"]?.ToString()));
            n.Add("Nome do computador", Environment.MachineName);
        }
        if (ShouldShowSectionAbsence(collected))
            n.Add("Sistema operacional não identificado pelo Windows");
    }

    internal static string WmiDate(string? v)
    {
        // Data WMI malformada é dado ausente, não falha: vira "—" sem log.
        try { if (!string.IsNullOrEmpty(v)) return ManagementDateTimeConverter.ToDateTime(v).ToString("dd/MM/yyyy", CultureInfo.CurrentCulture); } catch { }
        return "—";
    }

    /// <summary>Texto de identidade da máquina (modelo, nome/versão do
    /// produto, família, SKU): placeholder de BIOS ("Unknown",
    /// "Not Applicable", versão pura) não é identidade — mesma régua
    /// do Meu notebook (NotebookProfile.Clean).</summary>
    internal static string? MachineText(string? v) => NotebookProfile.Clean(v);

    /// <summary>Cabeçalho da CPU na página Sistema: WMI sem Name não
    /// vira título vazio — ausência honesta nomeada.</summary>
    internal static string CpuHeading(string? name)
    {
        string clean = GameCatalog.ShortCpuName(name);
        return clean.Length > 0 ? clean : "Processador não identificado";
    }

    /// <summary>Cabeçalho da GPU na página Sistema, mesma régua.</summary>
    internal static string GpuHeading(string? name)
    {
        string clean = GameCatalog.DisplayGpuName(name);
        return clean.Length > 0 ? clean : "Placa de vídeo não identificada";
    }

    internal static bool Useful(string? v)
        => !string.IsNullOrWhiteSpace(v) && v != "—" &&
           !v.Contains("To be filled", StringComparison.OrdinalIgnoreCase) && !v.Contains("Default string", StringComparison.OrdinalIgnoreCase) &&
           !v.Contains("System Product Name", StringComparison.OrdinalIgnoreCase) && !v.Contains("System Version", StringComparison.OrdinalIgnoreCase) &&
           !v.Equals("None", StringComparison.OrdinalIgnoreCase) && !v.Equals("O.E.M.", StringComparison.OrdinalIgnoreCase);

    /// <summary>Seção sem nenhuma linha coletada explica a
    /// ausência dentro da própria seção (padrão da Q361 dos
    /// monitores), em vez de abrir com título e cartão vazio.</summary>
    internal static bool ShouldShowSectionAbsence(int collected) => collected <= 0;

    private static void CollectBoard(InfoNode n)
    {
        // Modelo do computador/notebook (ex.: Acer Nitro AN515-57). Alguns notebooks só trazem o nome comercial aqui
        // ou no Win32_ComputerSystemProduct, e a placa-mãe mostra apenas um código interno.
        var machine = n.Add("Computador / notebook");
        string maker = "", model = "", family = "", sku = "", prodName = "", prodVersion = "";
        foreach (var c in Query("SELECT Manufacturer, Model, SystemFamily, SystemSKUNumber FROM Win32_ComputerSystem"))
        { maker = S(c, "Manufacturer"); model = S(c, "Model"); family = S(c, "SystemFamily"); sku = S(c, "SystemSKUNumber"); }
        foreach (var c in Query("SELECT Name, Version FROM Win32_ComputerSystemProduct"))
        { prodName = S(c, "Name"); prodVersion = S(c, "Version"); }
        if (NotebookProfile.DisplayMaker(maker) is { } machineMaker)
            machine.Add("Fabricante", machineMaker);
        string? modelClean = MachineText(model);
        if (modelClean != null) machine.Add("Modelo", modelClean);
        if (MachineText(prodName) is { } prodNameClean && prodNameClean != modelClean)
            machine.Add("Nome do produto", prodNameClean);
        if (MachineText(prodVersion) is { } prodVersionClean) machine.Add("Versão do produto", prodVersionClean);
        if (MachineText(family) is { } familyClean) machine.Add("Família", familyClean);
        if (MachineText(sku) is { } skuClean) machine.Add("SKU", skuClean);
        if (machine.Children.Count == 0) machine.Add("Modelo", "O fabricante não informa o modelo na BIOS");

        var board = n.Add("Placa-mãe");
        foreach (var b in Query("SELECT * FROM Win32_BaseBoard"))
        {
            // Placeholder de BIOS ("To be filled by O.E.M.", "Default
            // string", versao pura "1.0") nao e modelo: fora da tela,
            // como o bloco do computador acima ja fazia. Fabricante
            // sai como marca ("ASUSTeK COMPUTER INC." -> "ASUS").
            if (NotebookProfile.DisplayMaker(S(b, "Manufacturer")) is { } boardMaker)
                board.Add("Fabricante", boardMaker);
            if (NotebookProfile.Clean(S(b, "Product")) is { } boardModel)
                board.Add("Modelo", boardModel);
            if (NotebookProfile.Clean(S(b, "Version")) is { } boardVersion)
                board.Add("Versão", boardVersion);
            string boardSerial = ModuleIdText(S(b, "SerialNumber"));
            if (boardSerial != "—") board.Add("Nº de série", boardSerial);
            if (board.Children.Count == 0)
                board.Add("Modelo", "O fabricante não informa a placa-mãe na BIOS");
        }
        var bios = n.Add("BIOS");
        foreach (var b in Query("SELECT * FROM Win32_BIOS"))
        {
            if (NotebookProfile.DisplayMaker(S(b, "Manufacturer")) is { } biosMaker)
                bios.Add("Fabricante", biosMaker);
            if (FirmwareText(S(b, "SMBIOSBIOSVersion")) is { } biosVersion)
                bios.Add("Versão", biosVersion);
            bios.Add("Data", WmiDate(b["ReleaseDate"]?.ToString()));
        }
    }

    /// <summary>Chipset e controladoras: o chipset sai do nome
    /// do modelo da placa-mãe casando com a lista fechada de
    /// códigos do ControllerInfo (marcado "(referência)", porque
    /// vem do nome que o fabricante deu à placa, não de leitura
    /// direta do chip; sem casamento, a linha não existe — a
    /// placa "genérica" não ganha chipset chutado). As
    /// controladoras de armazenamento vêm do Win32_IDEController
    /// e do Win32_SCSIController (é nelas que SATA e NVMe se
    /// apresentam) e as USB do Win32_USBController, nomeadas com
    /// fabricante, estado e versão do driver assinado pareado
    /// pelo PNPDeviceID (classes HDC/SCSIAdapter/USB). A mesma
    /// controladora vista por duas consultas entra uma vez só
    /// (dedupe pelo PNPDeviceID). Como no áudio e na rede, falha
    /// da consulta degrada para ausência honesta dentro da
    /// própria seção, sem virar "Erro ao ler"; o detalhe fica
    /// no log.</summary>
    private static void CollectControllers(InfoNode n)
    {
        int collected = 0;
        try
        {
            foreach (var b in Query("SELECT Product FROM Win32_BaseBoard"))
            {
                if (ControllerInfo.ChipsetText(S(b, "Product")) is { } chipset)
                {
                    n.Add("Chipset", chipset);
                    collected++;
                }
                break;
            }
            var driverByPnp = SignedControllerDriverVersions();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            CollectControllerQuery(n,
                "SELECT Name, Manufacturer, Status, PNPDeviceID FROM Win32_SCSIController",
                driverByPnp, seen, ref collected);
            CollectControllerQuery(n,
                "SELECT Name, Manufacturer, Status, PNPDeviceID FROM Win32_IDEController",
                driverByPnp, seen, ref collected);
            CollectControllerQuery(n,
                "SELECT Name, Manufacturer, Status, PNPDeviceID FROM Win32_USBController",
                driverByPnp, seen, ref collected);
        }
        catch (Exception ex)
        {
            AppLog.WarnOnce("sistema", "Falha ao ler o chipset e as controladoras.", ex);
        }
        if (ControllerInfo.ShouldShowAbsence(collected))
            n.Add(ControllerInfo.AbsenceText);
    }

    private static void CollectControllerQuery(InfoNode n, string wql,
        Dictionary<string, string> driverByPnp, HashSet<string> seen,
        ref int collected)
    {
        foreach (var mo in Query(wql))
        {
            string name = S(mo, "Name");
            string maker = S(mo, "Manufacturer");
            string pnp = S(mo, "PNPDeviceID");
            if (ControllerInfo.DedupeKey(pnp, name) is { } key
                && !seen.Add(key))
                continue;
            if (ControllerInfo.DisplayName(name, maker) is not { } display)
                continue;
            var dev = n.Add(display);
            collected++;
            if (ControllerInfo.MakerLine(display, maker) is { } makerLine)
                dev.Add("Fabricante", makerLine);
            if (ControllerInfo.StatusText(S(mo, "Status")) is { } status)
                dev.Add("Estado", status);
            if (NotebookProfile.Clean(pnp) is { } pnpClean
                && driverByPnp.TryGetValue(pnpClean.ToUpperInvariant(), out string? driverVersion))
                dev.Add("Driver", driverVersion);
        }
    }

    /// <summary>Versão do driver assinado de cada controladora
    /// (Win32_PnPSignedDriver, classes HDC/SCSIAdapter/USB),
    /// indexada pelo DeviceID — que é o PNPDeviceID da
    /// controladora. Falha de uma consulta deixa só aquela
    /// classe sem versão: a ficha sai sem a linha do driver,
    /// nunca com versão inventada.</summary>
    private static Dictionary<string, string> SignedControllerDriverVersions()
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (string deviceClass in new[] { "HDC", "SCSIAdapter", "USB" })
        {
            try
            {
                foreach (var mo in Query(
                    $"SELECT DeviceID, DriverVersion FROM Win32_PnPSignedDriver WHERE DeviceClass = '{deviceClass}'"))
                {
                    if (NotebookProfile.Clean(S(mo, "DeviceID")) is not { } deviceId)
                        continue;
                    if (ControllerInfo.DriverVersionText(S(mo, "DriverVersion")) is { } version)
                        map[deviceId.ToUpperInvariant()] = version;
                }
            }
            catch (Exception ex)
            {
                AppLog.WarnOnce("sistema", "Falha ao ler os drivers das controladoras.", ex);
            }
        }
        return map;
    }

    private static void CollectCpu(InfoNode n)
    {
        int collected = 0;
        foreach (var c in Query("SELECT * FROM Win32_Processor"))
        {
            collected++;
            var cpu = n.Add(CpuHeading(S(c, "Name")));
            cpu.Add("Fabricante", CpuMakerName(S(c, "Manufacturer")));
            if (SocketText(S(c, "SocketDesignation")) is { } socket) cpu.Add("Soquete", socket);
            cpu.Add("Núcleos físicos", CountText(c["NumberOfCores"]));
            cpu.Add("Threads (lógicos)", CountText(c["NumberOfLogicalProcessors"]));
            cpu.Add("Clock base/máx. declarado", PositiveText(c["MaxClockSpeed"], "MHz"));
            cpu.Add("Cache L2", PositiveText(c["L2CacheSize"], "KB"));
            cpu.Add("Cache L3", PositiveText(c["L3CacheSize"], "KB"));
            cpu.Add("Virtualização habilitada", S(c, "VirtualizationFirmwareEnabled"));
        }
        if (ShouldShowSectionAbsence(collected))
            n.Add("Processador não identificado");
    }

    internal static string RamType(object? smbios, object? typeLegacy)
    {
        static string? Name(int code) => code switch
        {
            20 => "DDR", 21 => "DDR2", 24 => "DDR3", 26 => "DDR4", 34 => "DDR5", 35 => "LPDDR5",
            27 => "LPDDR", 28 => "LPDDR2", 29 => "LPDDR3", 30 => "LPDDR4", 32 => "HBM", 33 => "HBM2", 36 => "HBM3",
            _ => null
        };
        // Fora da tabela (sem leitura, VM ou tipo futuro): "—", o
        // sinal de ausencia do restante do programa, nao um rotulo
        // generico repetido no resumo e em cada modulo.
        return Name(SafeInt(smbios)) ?? Name(SafeInt(typeLegacy)) ?? "—";
    }

    /// <summary>Formato do módulo pela tabela oficial do WMI
    /// (Win32_PhysicalMemory.FormFactor, enumeração CIM_PhysicalMemory
    /// da Microsoft): 13 é SRIMM e 15 é SSMP — a tabela anterior
    /// chamava 13 de "Micro-DIMM" e 15 de "FB-DIMM", e memória
    /// soldada (21 BGA / 22 FPBGA) caía no genérico "Outro".
    /// Código 0/sem leitura segue traço e fora da tabela, "Outro".</summary>
    internal static string RamForm(object? ff) => SafeInt(ff) switch
    {
        8 => "DIMM", 12 => "SO-DIMM", 13 => "SRIMM", 11 => "RIMM",
        21 => "BGA (soldada)", 22 => "FPBGA (soldada)", 23 => "LGA",
        7 => "SIMM", 9 => "TSOP", 10 => "PGA", 14 => "SMD", 15 => "SSMP",
        2 => "SIP", 3 => "DIP", 4 => "ZIP", 5 => "SOJ", 6 => "Proprietário",
        16 => "QFP", 17 => "TQFP", 18 => "SOIC", 19 => "LCC", 20 => "PLCC",
        1 => "Outro", 0 => "—",
        _ => "Outro"
    };

    // Velocidades que costumam aparecer no part number do módulo (ex.: CMK32GX5M2B6000C30, F5-6000J3038F16GX2).
    private static readonly System.Text.RegularExpressions.Regex SpeedInPart = new(
        @"(?<!\d)(2133|2400|2666|2933|3000|3200|3466|3600|3733|3800|4000|4133|4266|4400|4800|5200|5600|5800|6000|6200|6400|6600|6800|7000|7200|7400|7600|7800|8000|8200|8400|8800)(?!\d)",
        System.Text.RegularExpressions.RegexOptions.Compiled);

    private static readonly System.Text.RegularExpressions.Regex ChannelInLocator = new(
        @"(?i)(?:channel|chan|ch)[\s_-]*([A-H0-9])|dimm[\s_-]*([A-H])\d|(?:^|[^A-Za-z])([A-H])[12](?:$|[^0-9])",
        System.Text.RegularExpressions.RegexOptions.Compiled);

    internal static string? ChannelOf(string? locator)
    {
        if (string.IsNullOrWhiteSpace(locator)) return null;
        var m = ChannelInLocator.Match(locator);
        if (!m.Success) return null;
        for (int g = 1; g <= 3; g++) if (m.Groups[g].Success) return m.Groups[g].Value.ToUpperInvariant();
        return null;
    }

    /// <summary>
    /// Chave de canal para comparar módulos: em Intel o localizador é
    /// "Controller0-ChannelA-DIMM0" / "Controller1-ChannelA-DIMM0" —
    /// controladoras diferentes são canais diferentes, mesmo com a
    /// mesma letra. Sem o número da controladora, vale a letra.
    /// Validação real: relatório afirmava canal único nesse caso.
    /// </summary>
    internal static string? ChannelKey(string? locator)
    {
        string? channel = ChannelOf(locator);
        if (channel == null) return null;
        var m = System.Text.RegularExpressions.Regex.Match(
            locator ?? "", @"(?i)controller[\s_-]*(\d+)");
        return m.Success ? "C" + m.Groups[1].Value + "-" + channel : channel;
    }

    internal static string Volt(object? mv)
    {
        double v = SafeDouble(mv);
        return double.IsFinite(v) && v > 0 ? $"{v / 1000:0.00#} V" : "—";
    }

    /// <summary>Velocidade escrita no part number do módulo, se houver.</summary>
    internal static int? SpeedFromPart(string? part)
    {
        if (string.IsNullOrWhiteSpace(part)) return null;
        var m = SpeedInPart.Match(part);
        return m.Success ? int.Parse(m.Value, CultureInfo.InvariantCulture) : null;
    }

    /// <summary>Estimativa do perfil EXPO/XMP pela velocidade em uso, do part number e nominal.</summary>
    internal static string ProfileEstimate(int conf, int label, int rated)
    {
        if (conf <= 0) return "Não foi possível ler a velocidade em uso.";
        if (label > 0 && conf < label * 0.95)
            return $"Provavelmente DESLIGADO: a RAM roda a {conf} MT/s, mas o part number indica {label} MT/s. Ative EXPO/XMP na BIOS.";
        if (label > 0)
            return $"Provavelmente ATIVO: roda a {conf} MT/s (part number indica {label} MT/s).";
        if (rated > 0 && conf < rated)
            return $"Roda abaixo da velocidade nominal ({conf} de {rated} MT/s). Confira EXPO/XMP na BIOS.";
        return "Sem como estimar (o part number não traz a velocidade). Confira na BIOS.";
    }

    /// <summary>Dados crus das checagens só leitura da Otimização
    /// (ReadOnlyChecks): taxa atual e máxima do monitor, canais e
    /// velocidade da RAM e espaço do disco do sistema. Cada bloco
    /// degrada sozinho para ausência (nulo/zero) com o detalhe no
    /// log — a checagem correspondente vira SemLeitura, nunca erro
    /// na tela. Só leitura: nenhuma configuração é tocada.</summary>
    internal static ReadOnlyChecks.Data CollectCheckData()
    {
        int? currentHz = null, maxHz = null;
        try
        {
            foreach (var g in Query("SELECT CurrentRefreshRate FROM Win32_VideoController"))
            {
                int hz = SafeInt(g["CurrentRefreshRate"]);
                if (hz is >= 24 and <= 1000 && (currentHz is null || hz > currentHz))
                    currentHz = hz;
            }
            foreach (var list in QueryMonitorModes().Values)
                foreach (var mode in list)
                    if (mode.RefreshHz is >= 24 and <= 1000 &&
                        (maxHz is null || mode.RefreshHz > maxHz))
                        maxHz = mode.RefreshHz;
        }
        catch (Exception ex) { AppLog.WarnOnce("sistema", "Falha ao ler as taxas do monitor (checagens).", ex); }

        int modules = 0, configured = 0, target = 0;
        int? distinctChannels = null;
        try
        {
            var chans = new List<string?>();
            foreach (var m in Query("SELECT ConfiguredClockSpeed, Speed, PartNumber, DeviceLocator, BankLabel FROM Win32_PhysicalMemory"))
            {
                modules++;
                int conf = SafeInt(m["ConfiguredClockSpeed"]);
                if (conf > 0 && (configured == 0 || conf < configured)) configured = conf;
                int label = SpeedFromPart(S(m, "PartNumber")) ?? 0;
                int rated = SafeInt(m["Speed"]);
                target = Math.Max(target, Math.Max(label, rated));
                chans.Add(ChannelKey(S(m, "DeviceLocator")) ?? ChannelKey(S(m, "BankLabel")));
            }
            if (modules > 0 && chans.All(c => c is not null))
                distinctChannels = chans.Distinct().Count();
        }
        catch (Exception ex) { AppLog.WarnOnce("sistema", "Falha ao ler a RAM (checagens).", ex); }

        long? diskFree = null, diskTotal = null;
        try
        {
            string root = Path.GetPathRoot(Environment.SystemDirectory) ?? "C:\\";
            var drive = new DriveInfo(root);
            if (drive.IsReady) { diskFree = drive.AvailableFreeSpace; diskTotal = drive.TotalSize; }
        }
        catch (Exception ex) { AppLog.WarnOnce("sistema", "Falha ao ler o disco do sistema (checagens).", ex); }

        return new ReadOnlyChecks.Data(
            currentHz, maxHz, modules, distinctChannels,
            configured, target, diskFree, diskTotal);
    }

    /// <summary>Amostra de quem está pesando agora (HeavyUse):
    /// taxa formatada de CPU, bytes de E/S de disco por segundo
    /// e memória de trabalho por processo, de
    /// Win32_PerfFormattedData_PerfProc_Process — taxa do momento
    /// calculada pelo Windows, NÃO totais acumulados desde a
    /// abertura do processo. Falha da consulta devolve lista
    /// vazia (ausência honesta no cartão) com o detalhe no log.
    /// Só leitura: nada é fechado, pausado ou alterado.</summary>
    internal static (List<HeavyUse.Row> Rows, int Cores) CollectHeavyUse()
    {
        var rows = new List<HeavyUse.Row>();
        try
        {
            foreach (var mo in Query(
                "SELECT Name, PercentProcessorTime, IODataBytesPersec, WorkingSet FROM Win32_PerfFormattedData_PerfProc_Process"))
            {
                rows.Add(new HeavyUse.Row(
                    S(mo, "Name"),
                    RawLong(mo["PercentProcessorTime"]),
                    RawLong(mo["IODataBytesPersec"]),
                    RawLong(mo["WorkingSet"])));
            }
        }
        catch (Exception ex) { AppLog.WarnOnce("sistema", "Falha ao medir quem está pesando agora (CPU/disco por processo).", ex); }
        return (rows, Environment.ProcessorCount);
    }

    /// <summary>Fração de memória em uso, limitada a 0–1; total inválido vira zero.</summary>
    internal static double UsedFraction(double total, double free) =>
        double.IsFinite(total) && total > 0 && double.IsFinite(free)
            ? Math.Clamp((total - free) / total, 0, 1) : 0;

    private static void CollectRam(InfoNode n)
    {
        var mods = new List<(string Bank, string Loc, ulong Cap, string Type, string Form, int Rated, int Conf, string Maker, string Part,
                             string Serial, int DataW, int TotalW, string Rank, string VoltCfg, string VoltRange)>();
        foreach (var m in Query("SELECT * FROM Win32_PhysicalMemory"))
        {
            int attr = SafeInt(m["Attributes"]);
            string rank = attr switch { 1 => "1 (single)", 2 => "2 (dual)", 3 => "3", 4 => "4 (quad)", _ => "—" };
            string range = m["MinVoltage"] != null && m["MaxVoltage"] != null
                ? $"{Volt(m["MinVoltage"])} – {Volt(m["MaxVoltage"])}" : "—";
            mods.Add((S(m, "BankLabel"), S(m, "DeviceLocator"), SafeULong(m["Capacity"]),
                      RamType(m["SMBIOSMemoryType"], m["MemoryType"]), RamForm(m["FormFactor"]),
                      SafeInt(m["Speed"]), SafeInt(m["ConfiguredClockSpeed"]),
                      RamMakerName(S(m, "Manufacturer")), ModuleIdText(S(m, "PartNumber")), ModuleIdText(S(m, "SerialNumber")),
                      SafeInt(m["DataWidth"]), SafeInt(m["TotalWidth"]),
                      rank, Volt(m["ConfiguredVoltage"]), range));
        }

        ulong total = 0;
        foreach (var m in mods) total = SaturatingAdd(total, m.Cap);

        int slots = 0; ulong maxBytes = 0;
        try
        {
            foreach (var a in Query("SELECT * FROM Win32_PhysicalMemoryArray"))
            {
                slots += Math.Clamp(SafeInt(a["MemoryDevices"]), 0, 1024);
                ulong kb = a["MaxCapacityEx"] != null ? SafeULong(a["MaxCapacityEx"]) : SafeULong(a["MaxCapacity"]);
                maxBytes = SaturatingAdd(maxBytes, kb > ulong.MaxValue / 1024 ? ulong.MaxValue : kb * 1024);
            }
        }
        catch (Exception ex) { AppLog.WarnOnce("sistema", "Falha ao ler limites de memória (WMI).", ex); }

        n.Add("Total instalado", Bytes(total));

        // ---- Resumo ----
        var sum = n.Add("Resumo");
        sum.Add("Módulos instalados", slots > 0 ? $"{mods.Count} de {slots} slots" : mods.Count.ToString(CultureInfo.CurrentCulture));
        if (maxBytes > 0) sum.Add("Capacidade máxima suportada pela placa", Bytes(maxBytes));
        if (mods.Count > 0)
        {
            var types = mods.Select(m => m.Type).Distinct().ToList();
            sum.Add("Tipo", string.Join(" / ", types));

            int conf = mods.Where(m => m.Conf > 0).Select(m => m.Conf).DefaultIfEmpty(0).Min();
            int rated = mods.Select(m => m.Rated).DefaultIfEmpty(0).Max();
            sum.Add("Velocidade em uso", conf > 0 ? $"{conf} MT/s" : "—");
            sum.Add("Velocidade nominal reportada pelo módulo", rated > 0 ? $"{rated} MT/s" : "—");

            // Perfil EXPO/XMP: o Windows não diz se está ligado; estimamos pela velocidade escrita no part number.
            int label = mods.Select(m => SpeedFromPart(m.Part) ?? 0).DefaultIfEmpty(0).Max();
            sum.Add("Perfil EXPO/XMP (estimado)", ProfileEstimate(conf, label, rated));

            // Canais: deduzidos pelos nomes dos slots (ex.: DIMM_A2 + DIMM_B2 = dois canais).
            var chans = mods.Select(m => ChannelKey(m.Loc) ?? ChannelKey(m.Bank)).ToList();
            string chText;
            if (mods.Count == 1) chText = "Canal único (1 módulo). Com 2 módulos iguais a RAM roda em dual channel e fica bem mais rápida.";
            else if (chans.All(c => c != null))
            {
                int distinct = chans.Distinct().Count();
                chText = distinct >= 2 ? $"{distinct} canais (dual channel ou mais)" : "Canal único: os módulos estão no mesmo canal. Mude para os slots recomendados no manual da placa.";
            }
            else chText = $"Não deu para identificar pelos nomes dos slots ({string.Join(", ", mods.Select(m => m.Loc))}). Veja o manual da placa.";
            sum.Add("Canais (estimado)", chText);

            sum.Add("ECC", EccText(mods.Select(m => (m.DataW, m.TotalW))));

            var volts = mods.Select(m => m.VoltCfg).Where(v => v != "—").Distinct().ToList();
            if (volts.Count > 0) sum.Add("Tensão em uso", string.Join(" / ", volts));
        }
        sum.Add("Timings (CL, tRCD, tRP...)", "O Windows não expõe. Veja na BIOS ou com o CPU-Z (aba Memory/SPD).");

        try
        {
            foreach (var os in Query("SELECT TotalVisibleMemorySize, FreePhysicalMemory, TotalVirtualMemorySize, FreeVirtualMemory FROM Win32_OperatingSystem"))
            {
                double totKb = SafeDouble(os["TotalVisibleMemorySize"]), freeKb = SafeDouble(os["FreePhysicalMemory"]);
                double virtTot = SafeDouble(os["TotalVirtualMemorySize"]), virtFree = SafeDouble(os["FreeVirtualMemory"]);
                sum.Add("Em uso (no momento da leitura)", $"{Bytes((totKb - freeKb) * 1024)} de {Bytes(totKb * 1024)} ({UsedFraction(totKb, freeKb):P0})");
                sum.Add("Memória virtual em uso (RAM + arquivo de paginação)", $"{Bytes((virtTot - virtFree) * 1024)} de {Bytes(virtTot * 1024)}");
            }
        }
        catch (Exception ex) { AppLog.WarnOnce("sistema", "Falha ao ler memória virtual (WMI).", ex); }

        // ---- Módulos ----
        foreach (var m in mods)
        {
            var slot = n.Add($"Módulo — {m.Bank} / {m.Loc}");
            slot.Add("Capacidade", Bytes(m.Cap));
            slot.Add("Tipo", m.Type);
            slot.Add("Formato", m.Form);
            slot.Add("Ranks", m.Rank);
            slot.Add("Velocidade em uso", m.Conf > 0 ? $"{m.Conf} MT/s" : "—");
            slot.Add("Velocidade nominal", m.Rated > 0 ? $"{m.Rated} MT/s" : "—");
            slot.Add("Tensão em uso", m.VoltCfg);
            slot.Add("Faixa de tensão do módulo", m.VoltRange);
            slot.Add("Largura de dados / total", m.DataW > 0 && m.TotalW > 0 ? $"{m.DataW} / {m.TotalW} bits" : m.DataW > 0 ? $"{m.DataW} bits" : "—");
            slot.Add("Fabricante", m.Maker);
            slot.Add("Part number", m.Part);
            slot.Add("Nº de série", m.Serial);
        }
    }

    private static void CollectGpu(InfoNode n)
    {
        int collected = 0;
        foreach (var g in Query("SELECT * FROM Win32_VideoController"))
        {
            // Display virtual/indireto (MS Idd Device etc.) não é
            // placa de vídeo: fora da lista e do relatório.
            if (NotebookProfile.IsVirtualAdapter(S(g, "Name"))) continue;
            collected++;
            var gpu = n.Add(GpuHeading(S(g, "Name")));
            gpu.Add("Versão do driver", S(g, "DriverVersion"));
            // Sem linha de VRAM aqui: o AdapterRAM do WMI tem teto de 4 GB e
            // contradiz o total real (DXGI) da página Placa de vídeo.
            gpu.Add("Resolução atual", ResolutionText(g["CurrentHorizontalResolution"], g["CurrentVerticalResolution"], g["CurrentRefreshRate"]));
        }
        if (ShouldShowSectionAbsence(collected))
            n.Add("Nenhuma placa de vídeo identificada");
    }

    /// <summary>Monitores ativos pelo WmiMonitorID (EDID):
    /// nome, fabricante e ano. O namespace é root\wmi, fora do
    /// cimv2 padrão das demais consultas — precedente de escopo
    /// próprio: DiskBusTypes (root\Microsoft\Windows\Storage).
    /// Monitor histórico/desligado (Active falso) não aparece, e
    /// instância repetida entra uma vez só. O número de série do
    /// monitor não é selecionado nem exibido.</summary>
    private static void CollectMonitors(InfoNode n)
    {
        // Falha da consulta EDID (classe ausente/sem suporte em
        // maquina legada) degrada para ausencia honesta dentro da
        // propria secao, sem virar "Erro ao ler" na tela/relatorio
        // (evidencia: relatorio Win10 de 2026-12-17, secao Monitor
        // em erro numa maquina sem EDID legivel). O detalhe fica no
        // log local, como nas demais secoes.
        // Ficha detalhada (I-10): modos declarados, tamanho fisico
        // e conexao sao consultados antes e casados pela chave de
        // instancia; cada consulta degrada sozinha para o mapa
        // vazio, entao o campo dela some sem afetar os demais.
        var modes = QueryMonitorModes();
        var sizes = QueryMonitorSizes();
        var connections = QueryMonitorConnections();
        int collected = 0;
        try
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var m in QueryMonitors())
            {
                if (m["Active"] is not true) continue;
                if (!seen.Add(S(m, "InstanceName"))) continue;
                string? name = MonitorId.DisplayName(
                    m["ManufacturerID"], m["ProductCodeID"], m["UserFriendlyName"]);
                if (name is null) continue;
                var mon = n.Add(name);
                collected++;
                if (MonitorId.MakerName(m["ManufacturerID"]) is { } maker)
                    mon.Add("Fabricante", maker);
                if (MonitorId.YearText(m["YearOfManufacture"]) is { } year)
                    mon.Add("Ano de fabricação", year);
                string? key = NotebookProfile.MonitorInstanceKey(S(m, "InstanceName"));
                if (key is not null && modes.TryGetValue(key, out var list) &&
                    MonitorDetail.NativeModeText(list) is { } native)
                    mon.Add("Resolução nativa", native);
                if (key is not null && sizes.TryGetValue(key, out var size) &&
                    MonitorDetail.SizeText(size.H, size.V) is { } sizeText)
                    mon.Add("Tamanho", sizeText);
                if (key is not null && connections.TryGetValue(key, out var tech) &&
                    MonitorDetail.ConnectionText(tech) is { } conn)
                    mon.Add("Conexão", conn);
            }
        }
        catch (Exception ex)
        {
            AppLog.WarnOnce("sistema", "Falha ao ler os monitores (EDID).", ex);
        }
        if (MonitorId.ShouldShowAbsence(collected))
            n.Add(MonitorId.AbsenceText);
    }

    /// <summary>Modos de vídeo que cada monitor declara aceitar
    /// (WmiMonitorListedSupportedSourceModes, root\wmi): o maior
    /// modo é a resolução nativa do EDID. Falha da consulta vira
    /// mapa vazio — só a linha da resolução some.</summary>
    private static Dictionary<string, List<MonitorDetail.SourceMode>> QueryMonitorModes()
    {
        var map = new Dictionary<string, List<MonitorDetail.SourceMode>>(
            StringComparer.OrdinalIgnoreCase);
        try
        {
            var scope = new ManagementScope(@"\\.\root\wmi");
            scope.Connect();
            using var searcher = new ManagementObjectSearcher(scope,
                new ObjectQuery("SELECT InstanceName, MonitorSourceModes FROM WmiMonitorListedSupportedSourceModes"));
            foreach (ManagementObject mo in WmiQuery.Objects(searcher))
            {
                if (NotebookProfile.MonitorInstanceKey(S(mo, "InstanceName")) is not { } key)
                    continue;
                var list = new List<MonitorDetail.SourceMode>();
                if (mo["MonitorSourceModes"] is Array modes)
                    foreach (object item in modes)
                    {
                        if (item is not ManagementBaseObject mode) continue;
                        int hz = 0;
                        if (mode["VerticalRefreshRate"] is ManagementBaseObject r)
                            hz = NotebookParsing.RefreshHz(r["Numerator"], r["Denominator"]);
                        list.Add(new MonitorDetail.SourceMode(
                            SafeInt(mode["HorizontalActivePixels"]),
                            SafeInt(mode["VerticalActivePixels"]), hz));
                    }
                if (list.Count > 0) map[key] = list;
            }
        }
        catch (Exception ex)
        {
            AppLog.WarnOnce("sistema", "Falha ao ler os modos dos monitores.", ex);
        }
        return map;
    }

    /// <summary>Tamanho físico declarado por monitor
    /// (WmiMonitorBasicDisplayParams, root\wmi, centímetros).
    /// Falha vira mapa vazio — só a linha do tamanho some.</summary>
    private static Dictionary<string, (object? H, object? V)> QueryMonitorSizes()
    {
        var map = new Dictionary<string, (object? H, object? V)>(
            StringComparer.OrdinalIgnoreCase);
        try
        {
            var scope = new ManagementScope(@"\\.\root\wmi");
            scope.Connect();
            using var searcher = new ManagementObjectSearcher(scope,
                new ObjectQuery("SELECT InstanceName, MaxHorizontalImageSize, MaxVerticalImageSize FROM WmiMonitorBasicDisplayParams"));
            foreach (ManagementObject mo in WmiQuery.Objects(searcher))
            {
                if (NotebookProfile.MonitorInstanceKey(S(mo, "InstanceName")) is not { } key)
                    continue;
                map[key] = (mo["MaxHorizontalImageSize"], mo["MaxVerticalImageSize"]);
            }
        }
        catch (Exception ex)
        {
            AppLog.WarnOnce("sistema", "Falha ao ler o tamanho dos monitores.", ex);
        }
        return map;
    }

    /// <summary>Conexão de cada monitor ativo
    /// (WmiMonitorConnectionParams, root\wmi — a mesma classe
    /// que o Meu notebook usa para achar o painel interno).
    /// Falha vira mapa vazio — só a linha da conexão some.</summary>
    private static Dictionary<string, object?> QueryMonitorConnections()
    {
        var map = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
        try
        {
            var scope = new ManagementScope(@"\\.\root\wmi");
            scope.Connect();
            using var searcher = new ManagementObjectSearcher(scope,
                new ObjectQuery("SELECT InstanceName, VideoOutputTechnology, Active FROM WmiMonitorConnectionParams"));
            foreach (ManagementObject mo in WmiQuery.Objects(searcher))
            {
                if (mo["Active"] is not true) continue;
                if (NotebookProfile.MonitorInstanceKey(S(mo, "InstanceName")) is not { } key)
                    continue;
                map[key] = mo["VideoOutputTechnology"];
            }
        }
        catch (Exception ex)
        {
            AppLog.WarnOnce("sistema", "Falha ao ler as conexões dos monitores.", ex);
        }
        return map;
    }

    private static IEnumerable<ManagementObject> QueryMonitors()
    {
        var scope = new ManagementScope(@"\\.\root\wmi");
        scope.Connect();
        using var searcher = new ManagementObjectSearcher(scope,
            new ObjectQuery("SELECT ManufacturerID, ProductCodeID, UserFriendlyName, YearOfManufacture, Active, InstanceName FROM WmiMonitorID"));
        foreach (ManagementObject mo in WmiQuery.Objects(searcher))
            yield return mo;
    }

    /// <summary>Segurança da plataforma: TPM pelo Win32_Tpm (no
    /// namespace próprio dele), Secure Boot pelo estado que o
    /// Windows guarda no registro e modo de firmware pela sonda
    /// GetFirmwareEnvironmentVariable (só responde em UEFI).
    /// Cada fato sai sozinho, com a ressalva dele: nada aqui monta
    /// veredito de aptidão ao Windows 11 (a lista oficial de
    /// processadores é outra barreira, fora desta seção), TPM
    /// presente não promete sistema novo e Secure Boot desligado
    /// não é defeito. Falha de uma leitura degrada só a linha dela
    /// para ausência honesta, sem virar "Erro ao ler"; o detalhe
    /// fica no log.</summary>
    private static void CollectPlatformSecurity(InfoNode n)
    {
        int collected = 0;

        var tpm = n.Add("TPM");
        bool tpmFound = false;
        try
        {
            foreach (var mo in QueryTpm())
            {
                tpmFound = true;
                collected++;
                if (PlatformSecurityInfo.TpmVersionText(S(mo, "SpecVersion")) is { } version)
                    tpm.Add("Versão", version);
                if (PlatformSecurityInfo.FlagText(mo["IsEnabled_InitialValue"]) is { } enabled)
                    tpm.Add("Habilitado", enabled);
                if (PlatformSecurityInfo.FlagText(mo["IsActivated_InitialValue"]) is { } activated)
                    tpm.Add("Ativado", activated);
            }
        }
        catch (Exception ex)
        {
            AppLog.WarnOnce("sistema", "Falha ao ler o TPM.", ex);
        }
        if (!tpmFound)
        {
            tpm.Add(PlatformSecurityInfo.TpmAbsentText);
            collected++;
        }

        var boot = n.Add("Inicialização");
        try
        {
            if (PlatformSecurityInfo.SecureBootText(SecureBootState()) is { } secureBoot)
            {
                boot.Add("Secure Boot", secureBoot);
                collected++;
            }
        }
        catch (Exception ex)
        {
            AppLog.WarnOnce("sistema", "Falha ao ler o Secure Boot.", ex);
        }
        try
        {
            if (PlatformSecurityInfo.FirmwareModeText(FirmwareType()) is { } firmware)
            {
                boot.Add("Modo de firmware", firmware);
                collected++;
            }
        }
        catch (Exception ex)
        {
            AppLog.WarnOnce("sistema", "Falha ao ler o modo de firmware.", ex);
        }
        if (boot.Children.Count == 0)
            boot.Add(PlatformSecurityInfo.AbsenceText);

        if (PlatformSecurityInfo.ShouldShowAbsence(collected))
            n.Add(PlatformSecurityInfo.AbsenceText);
    }

    /// <summary>TPM pelo Win32_Tpm, que mora no namespace
    /// root\CIMV2\Security\MicrosoftTpm (fora do padrão das demais
    /// consultas). Sem instância, a máquina não expõe TPM ao
    /// Windows — o chamador diz isso como fato da leitura.</summary>
    private static IEnumerable<ManagementObject> QueryTpm()
    {
        var scope = new ManagementScope(@"\\.\root\CIMV2\Security\MicrosoftTpm");
        scope.Connect();
        using var searcher = new ManagementObjectSearcher(scope,
            new ObjectQuery("SELECT SpecVersion, IsEnabled_InitialValue, IsActivated_InitialValue FROM Win32_Tpm"));
        foreach (ManagementObject mo in WmiQuery.Objects(searcher))
            yield return mo;
    }

    /// <summary>Estado do Secure Boot que o próprio Windows guarda
    /// (UEFISecureBootEnabled): 1 ligado, 0 desligado. Chave ou
    /// valor ausente (BIOS antiga não os tem) devolve null —
    /// ausência, nunca "desligado" chutado.</summary>
    private static int? SecureBootState()
    {
        using RegistryKey? key = Registry.LocalMachine.OpenSubKey(
            @"SYSTEM\CurrentControlSet\Control\SecureBoot\State");
        if (key?.GetValue("UEFISecureBootEnabled") is int value)
            return value;
        return null;
    }

    /// <summary>Modo de firmware pela variável de ambiente de
    /// firmware do Windows: a consulta a uma variável inexistente
    /// só responde em UEFI; em BIOS antiga a chamada falha com
    /// função inválida. Qualquer outro desfecho é ausência (null),
    /// nunca modo chutado.</summary>
    private static int? FirmwareType()
    {
        // GetFirmwareEnvironmentVariable com nome vazio: em UEFI
        // devolve erro de variável inexistente (203) ou sucesso;
        // em BIOS antiga, ERROR_INVALID_FUNCTION (1).
        int error = FirmwareProbe();
        return error switch
        {
            1 => 1,
            0 or 203 => 2,
            _ => null,
        };
    }

    [System.Runtime.InteropServices.DllImport("kernel32.dll", SetLastError = true, CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    private static extern uint GetFirmwareEnvironmentVariable(
        string lpName, string lpGuid, IntPtr pBuffer, uint nSize);

    private static int FirmwareProbe()
    {
        _ = GetFirmwareEnvironmentVariable(
            "", "{00000000-0000-0000-0000-000000000000}", IntPtr.Zero, 0);
        return System.Runtime.InteropServices.Marshal.GetLastWin32Error();
    }

    /// <summary>Dispositivos de som pelo Win32_SoundDevice: nome,
    /// fabricante e estado que o Windows relata. O chip da placa
    /// (ex.: Realtek) e a saída HDMI da placa de vídeo coexistem —
    /// a deduplicação é pelo PNPDeviceID, nunca pelo nome, para
    /// nenhum dos dois sumir. Dispositivo com erro aparece com o
    /// estado, não como ausência. Como nos monitores, falha da
    /// consulta degrada para ausência honesta dentro da própria
    /// seção, sem virar "Erro ao ler"; o detalhe fica no log.</summary>
    private static void CollectAudio(InfoNode n)
    {
        int collected = 0;
        try
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var mo in Query(
                "SELECT Name, Manufacturer, Status, PNPDeviceID FROM Win32_SoundDevice"))
            {
                string name = S(mo, "Name");
                string maker = S(mo, "Manufacturer");
                if (AudioInfo.DedupeKey(S(mo, "PNPDeviceID"), name) is { } key
                    && !seen.Add(key))
                    continue;
                if (AudioInfo.DisplayName(name, maker) is not { } display)
                    continue;
                var dev = n.Add(display);
                collected++;
                if (AudioInfo.MakerLine(display, maker) is { } makerLine)
                    dev.Add("Fabricante", makerLine);
                if (AudioInfo.StatusText(S(mo, "Status")) is { } status)
                    dev.Add("Estado", status);
            }
        }
        catch (Exception ex)
        {
            AppLog.WarnOnce("sistema", "Falha ao ler os dispositivos de som.", ex);
        }
        if (AudioInfo.ShouldShowAbsence(collected))
            n.Add(AudioInfo.AbsenceText);
    }

    /// <summary>Câmeras e rádio Bluetooth pelo Win32_PnPEntity
    /// filtrado por classe (Camera/Image/Bluetooth): nome,
    /// fabricante, estado pelo ConfigManagerErrorCode e versão do
    /// driver assinado pareada pelo DeviceID. Bluetooth entra só
    /// com o rádio físico: enumeradores, serviços virtuais e
    /// dispositivos pareados ficam fora (CameraBluetoothInfo), e
    /// a versão da especificação Bluetooth não é exibida porque o
    /// PnP não a expõe — sem fonte, sem linha. Linha repetida do
    /// mesmo DeviceID entra uma vez (dedupe). Como no áudio,
    /// falha da consulta degrada
    /// para ausência honesta dentro da própria seção, sem virar
    /// "Erro ao ler"; o detalhe fica no log.</summary>
    private static void CollectCameraBluetooth(InfoNode n)
    {
        int collected = 0;
        try
        {
            var driverByPnp = SignedCameraBluetoothDriverVersions();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var mo in Query(
                "SELECT Name, Manufacturer, PNPClass, ConfigManagerErrorCode, DeviceID, Service FROM Win32_PnPEntity WHERE PNPClass = 'Camera' OR PNPClass = 'Image' OR PNPClass = 'Bluetooth'"))
            {
                string name = S(mo, "Name");
                string maker = S(mo, "Manufacturer");
                string pnpClass = S(mo, "PNPClass");
                string deviceId = S(mo, "DeviceID");
                bool camera = CameraBluetoothInfo.IsCameraClass(pnpClass)
                    && CameraBluetoothInfo.IsCameraName(pnpClass, name);
                bool bluetooth = CameraBluetoothInfo.IsBluetoothClass(pnpClass)
                    && CameraBluetoothInfo.IsBluetoothRadio(deviceId, name, S(mo, "Service"));
                if (!camera && !bluetooth)
                    continue;
                if (CameraBluetoothInfo.DedupeKey(deviceId, name) is { } key
                    && !seen.Add(key))
                    continue;
                if (CameraBluetoothInfo.DisplayName(name, maker) is not { } display)
                    continue;
                var dev = n.Add(display);
                collected++;
                dev.Add("Tipo", camera ? "Câmera" : "Bluetooth (adaptador)");
                if (CameraBluetoothInfo.MakerLine(display, maker) is { } makerLine)
                    dev.Add("Fabricante", makerLine);
                // Só número de verdade vira código: SafeInt de valor
                // ilegível devolveria 0 e inventaria "Funcionando".
                int errorCode = mo["ConfigManagerErrorCode"] switch
                {
                    int i => i,
                    uint u when u <= int.MaxValue => (int)u,
                    long l when l is >= 0 and <= int.MaxValue => (int)l,
                    short s => s,
                    byte b => b,
                    _ => -1,
                };
                if (CameraBluetoothInfo.StatusText(errorCode) is { } status)
                    dev.Add("Estado", status);
                if (NotebookProfile.Clean(deviceId) is { } deviceClean
                    && driverByPnp.TryGetValue(deviceClean.ToUpperInvariant(), out string? driverVersion))
                    dev.Add("Driver", driverVersion);
            }
        }
        catch (Exception ex)
        {
            AppLog.WarnOnce("sistema", "Falha ao ler câmera e Bluetooth.", ex);
        }
        if (CameraBluetoothInfo.ShouldShowAbsence(collected))
            n.Add(CameraBluetoothInfo.AbsenceText);
    }

    /// <summary>Versão do driver assinado de câmeras e rádios
    /// Bluetooth (Win32_PnPSignedDriver), indexada pelo DeviceID
    /// — que é o DeviceID PnP do dispositivo. Uma consulta por
    /// classe (CAMERA/IMAGE/BLUETOOTH), cada uma com seu próprio
    /// try/catch como nas controladoras: a falha de uma classe
    /// não apaga as outras. Falha total devolve mapa vazio: a
    /// ficha sai sem a linha do driver, nunca com versão
    /// inventada.</summary>
    private static Dictionary<string, string> SignedCameraBluetoothDriverVersions()
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (string deviceClass in new[] { "CAMERA", "IMAGE", "BLUETOOTH" })
        {
            try
            {
                foreach (var mo in Query(
                    $"SELECT DeviceID, DriverVersion FROM Win32_PnPSignedDriver WHERE DeviceClass = '{deviceClass}'"))
                {
                    if (NotebookProfile.Clean(S(mo, "DeviceID")) is not { } deviceId)
                        continue;
                    if (CameraBluetoothInfo.DriverVersionText(S(mo, "DriverVersion")) is { } version)
                        map[deviceId.ToUpperInvariant()] = version;
                }
            }
            catch (Exception ex)
            {
                AppLog.WarnOnce("sistema", $"Falha ao ler os drivers da classe {deviceClass}.", ex);
            }
        }
        return map;
    }

    /// <summary>Periféricos (restante do I-13) pelo Win32_PnPEntity
    /// filtrado por classe (Keyboard/Mouse/HIDClass/Printer): tipo,
    /// nome, fabricante, estado pelo ConfigManagerErrorCode e
    /// versão do driver assinado pareada pelo DeviceID. A régua de
    /// entrada é do PeripheralInfo: virtuais de VM/acesso remoto/
    /// streaming fora, touchpad só com prova no nome, impressora
    /// só na classe Printer (a classe de filas nem é consultada) e
    /// virtuais de software fora, código 45 (não conectado) fora.
    /// Genérico de composto HID sem irmão nomeado no mesmo pai
    /// entra uma vez; com irmão nomeado, é fantasma e fica fora.
    /// Periférico Bluetooth entra com o nome na tela e ganha a
    /// linha "Conexão: Bluetooth" — é ela que o relatório usa para
    /// trocar o nome pelo tipo genérico (privacidade, C-36).
    /// Campos de impressora que identificam a pessoa/casa
    /// (servidor, compartilhamento, porta, localização) não são
    /// selecionados. Como no I-12, falha da consulta degrada para
    /// ausência honesta dentro da própria seção, sem virar
    /// "Erro ao ler"; o detalhe fica no log.</summary>
    private static void CollectPeripherals(InfoNode n)
    {
        var candidates = new List<(string Display, string Kind, string? Maker,
            int ErrorCode, string DeviceId, string? Driver)>();
        try
        {
            var driverByPnp = SignedPeripheralDriverVersions();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var mo in Query(
                "SELECT Name, Manufacturer, PNPClass, ConfigManagerErrorCode, DeviceID, Service FROM Win32_PnPEntity WHERE PNPClass = 'Keyboard' OR PNPClass = 'Mouse' OR PNPClass = 'HIDClass' OR PNPClass = 'Printer'"))
            {
                string name = S(mo, "Name");
                string maker = S(mo, "Manufacturer");
                string deviceId = S(mo, "DeviceID");
                if (PeripheralInfo.KindText(S(mo, "PNPClass"), deviceId, name,
                        S(mo, "Service")) is not { } kind)
                    continue;
                // Só número de verdade vira código: valor ilegível
                // devolveria 0 e inventaria "Funcionando".
                int errorCode = mo["ConfigManagerErrorCode"] switch
                {
                    int i => i,
                    uint u when u <= int.MaxValue => (int)u,
                    long l when l is >= 0 and <= int.MaxValue => (int)l,
                    short sh => sh,
                    byte b => b,
                    _ => -1,
                };
                if (PeripheralInfo.IsDisconnected(errorCode))
                    continue;
                if (PeripheralInfo.DedupeKey(deviceId, name) is { } key
                    && !seen.Add(key))
                    continue;
                if (PeripheralInfo.DisplayName(name, maker) is not { } display)
                    continue;
                string? driver = null;
                if (NotebookProfile.Clean(deviceId) is { } deviceClean
                    && driverByPnp.TryGetValue(deviceClean.ToUpperInvariant(),
                        out string? version))
                    driver = version;
                candidates.Add((display, kind,
                    PeripheralInfo.MakerLine(display, maker), errorCode,
                    deviceId, driver));
            }
        }
        catch (Exception ex)
        {
            AppLog.WarnOnce("sistema", "Falha ao ler os periféricos.", ex);
        }
        // Fantasma de composto: genérico com irmão nomeado no
        // mesmo pai não ganha linha; sem irmão nomeado, entra.
        var namedParents = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var c in candidates)
            if (!PeripheralInfo.IsGenericName(c.Display)
                && PeripheralInfo.ParentKey(c.DeviceId) is { } parent)
                namedParents.Add(parent);
        int collected = 0;
        var genericSeen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var c in candidates)
        {
            if (PeripheralInfo.IsGenericName(c.Display))
            {
                string parent = PeripheralInfo.ParentKey(c.DeviceId)
                    ?? "nome:" + c.Display.ToUpperInvariant();
                if (namedParents.Contains(parent) || !genericSeen.Add(parent))
                    continue;
            }
            var dev = n.Add(c.Display);
            collected++;
            dev.Add("Tipo", c.Kind);
            if (PeripheralInfo.IsBluetoothBus(c.DeviceId))
                dev.Add("Conexão", "Bluetooth");
            if (c.Maker is { } makerLine)
                dev.Add("Fabricante", makerLine);
            if (PeripheralInfo.StatusText(c.ErrorCode) is { } status)
                dev.Add("Estado", status);
            if (c.Driver is { } driver)
                dev.Add("Driver", driver);
        }
        if (PeripheralInfo.ShouldShowAbsence(collected))
            n.Add(PeripheralInfo.AbsenceText);
    }

    /// <summary>Versão do driver assinado dos periféricos
    /// (Win32_PnPSignedDriver), indexada pelo DeviceID — uma
    /// consulta por classe (KEYBOARD/MOUSE/HIDCLASS/PRINTER), cada
    /// uma com seu próprio try/catch como no I-12: a falha de uma
    /// classe não apaga as outras. Falha total devolve mapa vazio:
    /// a ficha sai sem a linha do driver, nunca com versão
    /// inventada.</summary>
    private static Dictionary<string, string> SignedPeripheralDriverVersions()
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (string deviceClass in new[] { "KEYBOARD", "MOUSE", "HIDCLASS", "PRINTER" })
        {
            try
            {
                foreach (var mo in Query(
                    $"SELECT DeviceID, DriverVersion FROM Win32_PnPSignedDriver WHERE DeviceClass = '{deviceClass}'"))
                {
                    if (NotebookProfile.Clean(S(mo, "DeviceID")) is not { } deviceId)
                        continue;
                    if (PeripheralInfo.DriverVersionText(S(mo, "DriverVersion")) is { } version)
                        map[deviceId.ToUpperInvariant()] = version;
                }
            }
            catch (Exception ex)
            {
                AppLog.WarnOnce("sistema", $"Falha ao ler os drivers da classe {deviceClass}.", ex);
            }
        }
        return map;
    }

    /// <summary>Adaptadores de rede físicos pelo Win32_NetworkAdapter:
    /// todos os físicos, não só o de maior velocidade — Wi-Fi e cabo
    /// ligados ao mesmo tempo aparecem os dois (dedupe pelo
    /// PNPDeviceID). Adaptador virtual/de VPN fica fora (não é a
    /// conexão da pessoa). Fabricante, tipo (Ethernet/Wi-Fi pelo
    /// AdapterTypeId documentado), velocidade do link e estado da
    /// conexão só nos valores conhecidos; versão do driver vem do
    /// Win32_PnPSignedDriver da classe NET pareado pelo PNPDeviceID.
    /// Endereço MAC não é selecionado nem exibido. Padrão Wi-Fi e
    /// sinal não são expostos por essa consulta, então não são
    /// afirmados. Como no áudio, falha da consulta degrada para
    /// ausência honesta dentro da própria seção, sem virar
    /// "Erro ao ler"; o detalhe fica no log.</summary>
    private static void CollectNetwork(InfoNode n)
    {
        int collected = 0;
        try
        {
            var driverByPnp = SignedNetDriverVersions();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var mo in Query(
                "SELECT Name, Manufacturer, AdapterTypeId, Speed, PNPDeviceID, PhysicalAdapter, NetConnectionStatus FROM Win32_NetworkAdapter"))
            {
                if (!NetAdapterInfo.ShouldInclude(mo["PhysicalAdapter"]))
                    continue;
                string name = S(mo, "Name");
                string maker = S(mo, "Manufacturer");
                string pnp = S(mo, "PNPDeviceID");
                if (NetAdapterInfo.DedupeKey(pnp, name) is { } key
                    && !seen.Add(key))
                    continue;
                if (NetAdapterInfo.DisplayName(name, maker) is not { } display)
                    continue;
                var dev = n.Add(display);
                collected++;
                if (NetAdapterInfo.MakerLine(display, maker) is { } makerLine)
                    dev.Add("Fabricante", makerLine);
                // AdapterTypeId/NetConnectionStatus ausentes não podem
                // virar 0: 0 é Ethernet e Desconectado de verdade, e
                // rótulo inventado é pior que a linha faltando.
                if (mo["AdapterTypeId"] is { } typeRaw
                    && NetAdapterInfo.KindText(SafeInt(typeRaw)) is { } kind)
                    dev.Add("Tipo", kind);
                if (NetAdapterInfo.SpeedText(SafeULong(mo["Speed"])) is { } speed)
                    dev.Add("Velocidade do link", speed);
                if (mo["NetConnectionStatus"] is { } statusRaw
                    && NetAdapterInfo.ConnectionText(SafeInt(statusRaw)) is { } conn)
                    dev.Add("Estado", conn);
                if (NotebookProfile.Clean(pnp) is { } pnpClean
                    && driverByPnp.TryGetValue(pnpClean.ToUpperInvariant(), out string? driverVersion))
                    dev.Add("Driver", driverVersion);
            }
        }
        catch (Exception ex)
        {
            AppLog.WarnOnce("sistema", "Falha ao ler os adaptadores de rede.", ex);
        }
        if (NetAdapterInfo.ShouldShowAbsence(collected))
            n.Add(NetAdapterInfo.AbsenceText);
    }

    /// <summary>Versão do driver assinado de cada adaptador de rede
    /// (Win32_PnPSignedDriver, classe NET), indexada pelo DeviceID —
    /// que é o PNPDeviceID do adaptador. Falha da consulta devolve
    /// mapa vazio: a ficha sai sem a linha do driver, nunca com
    /// versão inventada.</summary>
    private static Dictionary<string, string> SignedNetDriverVersions()
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            foreach (var mo in Query(
                "SELECT DeviceID, DriverVersion FROM Win32_PnPSignedDriver WHERE DeviceClass = 'NET'"))
            {
                if (NotebookProfile.Clean(S(mo, "DeviceID")) is not { } deviceId)
                    continue;
                if (NetAdapterInfo.DriverVersionText(S(mo, "DriverVersion")) is { } version)
                    map[deviceId.ToUpperInvariant()] = version;
            }
        }
        catch (Exception ex)
        {
            AppLog.WarnOnce("sistema", "Falha ao ler os drivers de rede.", ex);
        }
        return map;
    }

    /// <summary>Relê os discos físicos (ex.: depois de conectar um pendrive ou HD externo).</summary>
    public static void RefreshDisks(InfoNode n)
    {
        n.Children.Clear();
        try { CollectDisks(n); }
        catch (Exception ex)
        {
            AppLog.WarnOnce("sistema", "Falha ao reler os discos.", ex);
            n.Add("Erro ao ler", "não foi possível ler esta seção (detalhe no log local)");
        }
    }

    private static void CollectDisks(InfoNode n)
    {
        // Barramento real (MSFT_PhysicalDisk): o InterfaceType do
        // Win32_DiskDrive chama NVMe de "SCSI", que induz a erro.
        var busByIndex = DiskBusTypes();
        int collected = 0;
        foreach (var d in Query("SELECT * FROM Win32_DiskDrive"))
        {
            collected++;
            int index = d["Index"] is null ? -1 : SafeInt(d["Index"]);
            var disk = n.Add(DiskHealth.ModelOrFallback(S(d, "Model"), Math.Max(0, index)));
            disk.Add("Capacidade", DiskCapacity(d["Size"]));
            int bus = busByIndex.TryGetValue(index, out int b) ? b : 0;
            disk.Add("Interface", DiskHealth.DiskInterfaceName(
                bus, S(d, "PNPDeviceID"), S(d, "InterfaceType"), S(d, "Model")));
            // Serial com a mesma regua da RAM e da placa-mae:
            // placeholder da BIOS nao e identificador. Firmware de
            // preenchimento tambem some; firmware real fica.
            disk.Add("Nº de série", ModuleIdText(S(d, "SerialNumber")));
            if (FirmwareText(S(d, "FirmwareRevision")) is { } firmware)
                disk.Add("Firmware", firmware);
        }
        if (ShouldShowSectionAbsence(collected))
            n.Add("Nenhum disco identificado");
    }

    /// <summary>BusType do MSFT_PhysicalDisk por índice do disco
    /// (o DeviceId dele é o mesmo Index do Win32_DiskDrive, como o
    /// DiskHealth já pareia). Sem a API de armazenamento (ou sem
    /// permissão), mapa vazio e a interface cai para PNP/modelo/
    /// InterfaceType, sem afirmar barramento sem prova.</summary>
    private static Dictionary<int, int> DiskBusTypes()
    {
        var map = new Dictionary<int, int>();
        try
        {
            var scope = new ManagementScope(@"\\.\root\Microsoft\Windows\Storage");
            scope.Connect();
            using var searcher = new ManagementObjectSearcher(scope,
                new ObjectQuery("SELECT DeviceId, BusType FROM MSFT_PhysicalDisk"));
            foreach (ManagementObject d in WmiQuery.Objects(searcher))
            {
                string devId = d["DeviceId"]?.ToString() ?? "";
                if (int.TryParse(devId, NumberStyles.Integer,
                        CultureInfo.InvariantCulture, out int idx))
                    map[idx] = SafeInt(d["BusType"]);
            }
        }
        catch (Exception ex) { AppLog.WarnOnce("sistema", "Falha ao ler o barramento dos discos (WMI Storage).", ex); }
        return map;
    }
}








