using System.Globalization;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Xml.Linq;
using Microsoft.Win32;

namespace ResetExplode;

/// <summary>Família de chip USB-serial: como reconhecer o dispositivo e o pacote de driver, e onde baixar o oficial.</summary>
/// <summary>Bundle = pasta em Drivers com o driver oficial embutido no .exe (null = não incluído).</summary>
public sealed record SerialChip(string Name, string[] Vids, string[] Infs, string[] Providers, string OfficialUrl, string? Bundle = null);

/// <summary>Placa ou conversor serial conectado agora, com o diagnóstico.</summary>
public sealed class SerialDeviceRow
{
    public UsbDevice Device { get; init; } = new();
    public SerialChip? Chip { get; init; }
    public string Name => Device.Name;
    public string Verdict { get; init; } = "";
    public string Advice { get; init; } = "";
    public bool Ok { get; init; }
    public string Driver { get; init; } = "";       // "FTDI 2.12.28.0 · oem12.inf"
    public string? Inf { get; init; }               // oemXX.inf em uso
    public string Detail => string.Join(" · ", new[] { Device.Port, Chip?.Name ?? Device.Maker, $"VID {Device.Vid} PID {Device.Pid}" }
                                                  .Where(s => !string.IsNullOrEmpty(s)));
    public string State => Ok ? "FUNCIONANDO" : "COM PROBLEMA";
}

/// <summary>Driver oficial que vem dentro do RESET EXPLODE (pasta Drivers\ do projeto).</summary>
public sealed class BundledDriver
{
    public SerialChip Chip { get; init; } = null!;
    public string Version { get; init; } = "";
    public string Date { get; init; } = "";
    public string Files { get; init; } = "";
    public bool Installed { get; init; }
    public string Title => Version.EndsWith("pacotes", StringComparison.Ordinal) ? $"{Chip.Name} · {Version}" : $"{Chip.Name} · versão {Version}";
    public string Detail => $"{Files} · {Date}";
    public string State => Installed ? "JÁ INSTALADO" : "";
}

/// <summary>Pacote de driver de chip serial guardado no Windows (driver store).</summary>
public sealed class SerialDriverPackage
{
    public string PublishedName { get; init; } = "";  // oemXX.inf
    public string OriginalName { get; init; } = "";   // ch341ser.inf
    public string Provider { get; init; } = "";
    public string Version { get; init; } = "";
    public string Date { get; init; } = "";
    public SerialChip Chip { get; init; } = null!;
    public bool InUse { get; set; }
    public string Title => $"{Chip.Name} · {Provider} {Version}";
    public string Detail => $"{OriginalName} → {PublishedName} · {Date}" + (InUse ? " · EM USO" : "");
}

/// <summary>
/// RESET MAKER · drivers de CH340, CP210x, FTDI, Prolific e Arduino: diagnóstico pelo código de problema do Gerenciador de
/// Dispositivos, reinstalação do dispositivo, remoção de versões do driver (com backup) e instalação dos drivers oficiais embutidos no app.
/// Tudo via pnputil e SetupAPI, que já vêm no Windows. Requer administrador.
/// </summary>
public static class MakerDrivers
{
    public static readonly SerialChip[] Chips =
    {
        new("CH340/CH341", new[] { "1A86" }, new[] { "ch341ser.inf", "ch343ser.inf", "ch341s64.inf" }, new[] { "wch" },
            "https://www.wch-ic.com/downloads/CH341SER_EXE.html", "CH340"),
        new("CP210x", new[] { "10C4" }, new[] { "silabser.inf", "slabvcp.inf", "silabenm.inf" }, new[] { "silicon lab" },
            "https://www.silabs.com/developer-tools/usb-to-uart-bridge-vcp-drivers", "CP210x"),
        new("FTDI", new[] { "0403" }, new[] { "ftdibus.inf", "ftdiport.inf" }, new[] { "ftdi" },
            "https://ftdichip.com/drivers/vcp-drivers/", "FTDI"),
        new("Prolific PL2303", new[] { "067B" }, new[] { "ser2pl.inf" }, new[] { "prolific" },
            "https://www.prolific.com.tw/"),
        new("Arduino", new[] { "2341", "2A03" }, new[] { "arduino.inf", "genuino.inf", "arduino-org.inf", "linino-boards_amd64.inf" }, new[] { "arduino" },
            "https://www.arduino.cc/en/software", "Arduino"),
    };

    public static string BackupFolder => Path.Combine(AppSettings.Folder, "DriversSeriais");

    public static SerialChip? ChipByVid(string? vid) =>
        string.IsNullOrWhiteSpace(vid) ? null
        : Chips.FirstOrDefault(c => c.Vids.Contains(vid.Trim(), StringComparer.OrdinalIgnoreCase));

    // ------------------------------------------------------------------ dispositivos conectados

    public static List<SerialDeviceRow> ConnectedDevices()
    {
        var rows = new List<SerialDeviceRow>();
        foreach (var d in UsbCleaner.List().Where(d => d.Present && ChipByVid(d.Vid) != null))
        {
            var chip = ChipByVid(d.Vid)!;
            // FTDI tem dois nós (USB\ barramento + FTDIBUS\ porta): mostra só o da porta, a não ser que o de barramento tenha problema.
            if (chip.Name == "FTDI" && d.InstanceId.StartsWith("USB\\", StringComparison.OrdinalIgnoreCase) && d.Problem == null
                && d.Pid != "0000") continue;
            var (provider, version, inf, unreadable) = DriverInfo(d.DriverKey);
            var (ok, verdict, advice) = Diagnose(d, chip);
            rows.Add(new SerialDeviceRow
            {
                Device = d, Chip = chip, Ok = ok, Verdict = verdict, Advice = advice, Inf = inf,
                Driver = MakerPresentation.DriverLine(provider, version, inf, unreadable),
            });
        }
        return rows;
    }

    private static (string Provider, string Version, string? Inf, bool Unreadable) DriverInfo(string? driverKey)
    {
        if (string.IsNullOrEmpty(driverKey)) return ("", "", null, false);
        try
        {
            using var k = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\" + driverKey);
            if (k == null) return ("", "", null, true);
            return (k.GetValue("ProviderName") as string ?? "", k.GetValue("DriverVersion") as string ?? "", k.GetValue("InfPath") as string, false);
        }
        catch (Exception ex)
        {
            AppLog.WarnOnce("maker", "Falha ao ler o driver serial no registro.", ex);
            return ("", "", null, true);
        }
    }

    internal static (bool Ok, string Verdict, string Advice) Diagnose(UsbDevice d, SerialChip chip)
    {
        if (chip.Name == "FTDI" && d.Pid == "0000")
            return (false, "Chip FTDI falsificado travado (PID 0000)",
                    "Um driver FTDI de 2014 zerou o identificador de chips FTDI falsificados. O Windows não reconhece mais a placa. " +
                    "Dá para recuperar regravando o PID 6001 com o FT_Prog (programa gratuito da FTDI) ou trocar o conversor.");
        return d.Problem switch
        {
            null => (true, d.Port != null ? $"Funcionando na {d.Port}" : "Funcionando", ""),
            28 => (false, "Sem driver (código 28)",
                   "Instale o driver em DRIVERS INCLUÍDOS, logo abaixo. Se o chip não estiver lá, use PÁGINA OFICIAL."),
            10 => (false, "O dispositivo não inicia (código 10)", chip.Name switch
            {
                "CH340/CH341" => "Comum em clones do CH340 com a versão mais nova do driver. Tente REINSTALAR. Se continuar, remova a " +
                                 "versão mais nova do driver CH340 na lista abaixo para o Windows usar a anterior, ou instale a da página oficial.",
                "FTDI" => "Pode ser um chip FTDI falsificado: os drivers FTDI recentes não funcionam com cópias. Remova a versão mais nova " +
                          "do driver FTDI na lista abaixo para voltar a uma anterior, ou troque por um conversor original/CH340.",
                "Prolific PL2303" => "Os drivers Prolific atuais recusam chips PL2303 antigos ou falsificados. Remova a versão mais nova " +
                                     "do driver na lista abaixo para voltar a uma anterior.",
                _ => "Tente REINSTALAR. Se continuar, troque o cabo e a porta USB (prefira portas traseiras, sem hub).",
            }),
            43 => (false, "O Windows parou o dispositivo (código 43)",
                   "Geralmente cabo ruim, só de carga, ou porta USB com pouca energia. Troque o cabo e a porta e clique em REINSTALAR."),
            22 => (false, "Dispositivo desativado (código 22)", "Clique em REINSTALAR para ativar de novo."),
            var p => (false, $"Problema no driver (código {p})", "Clique em REINSTALAR. Se não resolver, instale o driver incluído ou o da página oficial."),
        };
    }

    /// <summary>Remove o dispositivo e pede ao Windows para detectar de novo: ele reinstala com o melhor driver disponível.</summary>
    public static async Task<string> ReinstallAsync(UsbDevice d, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (string.IsNullOrWhiteSpace(d.InstanceId)
            || d.InstanceId.Contains('"', StringComparison.Ordinal))
            return "Identificador de dispositivo inesperado; nada foi removido.";
        // Etapa destrutiva não é morta no meio: matar o pnputil entre
        // remover e redetectar deixaria a placa sumida. Cancelar vale
        // antes de começar (acima) e nas etapas seguintes do fluxo.
        var (c1, o1) = await RunAsync("pnputil.exe", $"/remove-device \"{d.InstanceId}\"", CancellationToken.None);
        await Task.Delay(800, CancellationToken.None);
        var (cs, _) = await RunAsync("pnputil.exe", "/scan-devices", CancellationToken.None);
        return ReinstallVerdict(c1, cs, LastLine(o1));
    }

    // ------------------------------------------------------------------ pacotes no driver store

    public static async Task<(List<SerialDriverPackage> Packages, bool ReadFailed)> DriverPackagesAsync(IEnumerable<SerialDeviceRow> connected, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var (code, xml) = await RunAsync("pnputil.exe", "/enum-drivers /format xml", ct);
        var list = new List<SerialDriverPackage>();
        if (code != 0 || !xml.TrimStart().StartsWith('<'))
        {
            // Lista vazia por falha não é driver store vazio: sem o
            // registro, o diagnóstico depois é impossível.
            AppLog.WarnOnce("maker", $"Enumeração de pacotes do pnputil falhou (código {code}); lista de pacotes indisponível.");
            return (list, true); // falha sinalizada: vazio aqui não é "sem pacotes"
        }
        var used = new HashSet<string>(connected.Select(r => r.Inf ?? ""), StringComparer.OrdinalIgnoreCase);
        foreach (var d in SafeXml.Parse(xml, 2_000_000).Root?.Elements("Driver") ?? Enumerable.Empty<XElement>())
        {
            string orig = d.Element("OriginalName")?.Value ?? "", prov = d.Element("ProviderName")?.Value ?? "";
            var chip = Chips.FirstOrDefault(c => c.Infs.Contains(orig, StringComparer.OrdinalIgnoreCase)
                                              || c.Providers.Any(p => prov.Contains(p, StringComparison.OrdinalIgnoreCase)) && d.Element("ClassName")?.Value is "Ports" or "USB");
            if (chip == null) continue;
            var (dvDate, dvVersion) = SplitDriverVersion(d.Element("DriverVersion")?.Value);
            string name = d.Attribute("DriverName")?.Value ?? "";
            list.Add(new SerialDriverPackage
            {
                PublishedName = name, OriginalName = orig, Provider = prov, Chip = chip,
                Date = dvDate, Version = dvVersion, InUse = used.Contains(name),
            });
        }
        return (list.OrderBy(p => p.Chip.Name).ThenByDescending(p => Version.TryParse(p.Version, out var v) ? v : new Version()).ToList(), false);
    }

    /// <summary>Nome publicado válido do driver store: oem + número + .inf,
    /// nada além disso. Vem do XML do pnputil e vira argumento sem aspas:
    /// espaço/aspas injetaria argumento na remoção.</summary>
    internal static bool IsPublishedName(string? name)
    {
        if (name == null || name.Length < 8) return false;
        if (!name.StartsWith("oem", StringComparison.OrdinalIgnoreCase)
            || !name.EndsWith(".inf", StringComparison.OrdinalIgnoreCase)) return false;
        string digits = name[3..^4];
        return digits.Length > 0 && digits.All(char.IsAsciiDigit);
    }

    /// <summary>Segmento seguro de pasta a partir de texto do XML: só
    /// letras, dígitos, ponto, hífen e sublinhado; o resto vira hífen e
    /// ".." nunca sobrevive para escapar da pasta de backup.</summary>
    internal static string SafeFolderSegment(string? value)
    {
        string raw = (value ?? "").Trim();
        var chars = raw.Select(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '-' or '_' ? c : '-').ToArray();
        string segment = new string(chars).Trim('.', '-');
        while (segment.Contains("..", StringComparison.Ordinal))
            segment = segment.Replace("..", ".", StringComparison.Ordinal);
        return segment.Length == 0 ? "sem-versao" : segment;
    }

    /// <summary>Exporta o pacote para a pasta de backup e o remove do Windows (desinstalando dos dispositivos que o usam).</summary>
    public static async Task<string> RemovePackageAsync(SerialDriverPackage p, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (!IsPublishedName(p.PublishedName))
            return "Nome de pacote inesperado no registro do Windows; nada foi removido.";
        // Subpasta atrás de link exportaria o driver para o alvo.
        string dir = AppSettings.EnsureSubfolder("DriversSeriais",
            $"{DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture)}-{SafeFolderSegment(Path.GetFileNameWithoutExtension(p.OriginalName))}-{SafeFolderSegment(p.Version)}");
        var (ce, oe) = await RunAsync("pnputil.exe", $"/export-driver {p.PublishedName} \"{dir}\"", ct);
        if (ce != 0) return $"Backup falhou, nada foi removido: {LastLine(oe)}";
        // Export com código 0 mas sem nenhum .inf não é backup: remover
        // depois disso deixaria o usuário sem como voltar.
        if (!HasExportedInf(dir))
        {
            AppLog.Warn("maker", "Backup do pacote exportou sem nenhum .inf; remoção cancelada.");
            return "Backup vazio (nenhum .inf exportado), nada foi removido.";
        }
        // Manifesto de integridade do backup: sem ele, restaurar depois
        // aceitaria arquivo corrompido/adulterado só pelo nome. Falha
        // ao gravar = backup incompleto, remoção cancelada.
        try { WriteBackupManifest(dir); }
        catch (Exception ex)
        {
            AppLog.Warn("maker", "Falha ao gravar o manifesto de integridade do backup; remoção cancelada.", ex);
            return "Backup sem manifesto de integridade, nada foi removido.";
        }
        // Cancelar entre o backup e a remoção é limpo: nada foi tirado.
        // A remoção em si não é morta no meio (driver store parcial);
        // ela e a redetecção terminam, o cancelamento vale depois.
        ct.ThrowIfCancellationRequested();
        var (cd, od) = await RunAsync("pnputil.exe", $"/delete-driver {p.PublishedName} /uninstall /force", CancellationToken.None);
        var (cs, _) = await RunAsync("pnputil.exe", "/scan-devices", CancellationToken.None);
        return RemoveVerdict(cd, cs, p.Title, dir, LastLine(od));
    }

    /// <summary>
    /// Candidato legítimo de restauração: .inf de chip conhecido dentro
    /// de pasta de backup com carimbo (yyyyMMdd-HHmmss-...), no máximo
    /// um nível abaixo dela (estrutura do export do pnputil). Pasta
    /// gravável pelo usuário com "*.inf /subdirs" instalaria qualquer
    /// .inf plantado no driver store, elevado e sem a pessoa ver.
    /// </summary>
    internal static bool IsRestoreCandidate(string backupFolder, string path)
    {
        string relative;
        try { relative = Path.GetRelativePath(backupFolder, path); }
        catch (Exception) { return false; }
        string[] parts = relative.Split(
            new[] { Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar },
            StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length is < 2 or > 3) return false;
        string folder = parts[0];
        if (folder.Length < 16 || folder[8] != '-' || folder[15] != '-'
            || !folder[..8].All(char.IsAsciiDigit)
            || !folder[9..15].All(char.IsAsciiDigit)) return false;
        string file = parts[^1];
        return Chips.Any(c => c.Infs.Contains(file, StringComparer.OrdinalIgnoreCase));
    }

    /// <summary>Teto de .inf varridos na busca de backups restauráveis.</summary>
    internal const int MaxInfScan = 10_000;

    // Recursão sem seguir junção/link (Hidden/System preservam o
    // padrão da enumeração): pasta gravável pelo usuário com junção
    // para uma árvore enorme prendia a varredura sem limite.
    private static EnumerationOptions RecursiveNoLink(int maxDepth) => new()
    {
        RecurseSubdirectories = true,
        MaxRecursionDepth = maxDepth,
        IgnoreInaccessible = true,
        AttributesToSkip = FileAttributes.Hidden
            | FileAttributes.System
            | FileAttributes.ReparsePoint,
    };

    /// <summary>Backups restauráveis de verdade (sem link simbólico).</summary>
    public static List<string> RestoreCandidates() =>
        RestoreCandidates(BackupFolder, MaxInfScan);

    internal static List<string> RestoreCandidates(string backupFolder, int maxScan)
    {
        var list = new List<string>();
        if (!Directory.Exists(backupFolder) || maxScan <= 0) return list;
        // Raiz atrás de link: .inf do alvo viraria candidato a
        // instalação elevada no driver store. Sem candidatos.
        if (AppSettings.IsLink(backupFolder)) return list;
        try
        {
            // Estrutura legítima tem no máximo um nível abaixo da
            // pasta com carimbo (IsRestoreCandidate); profundidade 3
            // cobre a estrutura sem varrer árvore plantada inteira.
            int scanned = 0;
            foreach (string path in Directory.EnumerateFiles(
                         backupFolder, "*.inf", RecursiveNoLink(3)))
            {
                if (++scanned > maxScan)
                {
                    AppLog.WarnOnce("maker",
                        "Backups de drivers seriais com .inf demais; busca de restauráveis parou no teto.");
                    break;
                }
                if (!IsRestoreCandidate(backupFolder, path)) continue;
                try
                {
                    if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                        continue;
                }
                catch (Exception ex)
                {
                    AppLog.WarnOnce("maker", "Falha ao inspecionar backup de driver serial.", ex);
                    continue;
                }
                list.Add(path);
            }
        }
        catch (Exception ex)
        {
            AppLog.WarnOnce("maker", "Falha ao listar backups de drivers seriais.", ex);
        }
        // Manifesto obrigatório e conferindo inteiro (conjunto de
        // arquivos e hashes): pasta de backup é gravável pelo usuário,
        // e nome/estrutura sozinhos deixavam .inf plantado entrar na
        // restauração elevada. Backup antigo sem manifesto não restaura
        // pelo programa (driver embutido cobre o chip); fica no log.
        var manifestByFolder = new Dictionary<string, bool?>(
            StringComparer.OrdinalIgnoreCase);
        list.RemoveAll(path =>
        {
            string folder = BackupFolderOf(backupFolder, path);
            if (!manifestByFolder.TryGetValue(folder, out bool? state))
            {
                state = VerifyBackupManifest(folder);
                manifestByFolder[folder] = state;
                if (state == null)
                    AppLog.WarnOnce("maker",
                        "Backup de driver serial sem manifesto de integridade; restauração pelo programa recusada.");
                else if (state == false)
                    AppLog.Warn("maker",
                        "Backup de driver serial com manifesto que não confere; ele não será restaurado.");
            }
            return state != true;
        });
        // Manifesto plantado confere consigo mesmo: a cerca de verdade
        // é o .cat ao lado do .inf assinado pelo fabricante do chip
        // (ou Microsoft WHQL), conferido pelo Windows.
        list.RemoveAll(path =>
        {
            if (CatVerified(path)) return false;
            AppLog.Warn("maker",
                "Backup de driver serial sem .cat assinado pelo fabricante do chip; ele não será restaurado.");
            return true;
        });
        return list.OrderBy(p => p, StringComparer.OrdinalIgnoreCase).ToList();
    }

    /// <summary>Chip dono de um .inf conhecido (null fora da lista).</summary>
    internal static SerialChip? ChipForInf(string? fileName) =>
        string.IsNullOrEmpty(fileName) ? null
        : Chips.FirstOrDefault(c => c.Infs.Contains(fileName, StringComparer.OrdinalIgnoreCase));

    /// <summary>Fabricantes aceitos no .cat de cada chip (nome legal
    /// inteiro, mesma régua do AuthenticodeSigner) + Microsoft WHQL.</summary>
    private static readonly string[] WchPublishers =
        { "Nanjing Qinheng Microelectronics", "WCH" };
    private static readonly string[] SilabsPublishers =
        { "Silicon Laboratories", "Silicon Labs" };
    private static readonly string[] FtdiPublishers =
        { "Future Technology Devices International", "FTDI" };
    private static readonly string[] ProlificPublishers =
        { "Prolific Technology", "Prolific" };
    private static readonly string[] ArduinoPublishers =
        { "Arduino", "Arduino AG" };
    private static readonly string[] MicrosoftPublishers =
        { "Microsoft Windows Hardware Compatibility Publisher", "Microsoft" };

    internal static string[] RestoreSignerPublishers(SerialChip chip)
    {
        string[] vendor = chip.Name switch
        {
            "CH340/CH341" => WchPublishers,
            "CP210x" => SilabsPublishers,
            "FTDI" => FtdiPublishers,
            "Prolific PL2303" => ProlificPublishers,
            "Arduino" => ArduinoPublishers,
            _ => Array.Empty<string>(),
        };
        return vendor.Concat(MicrosoftPublishers).ToArray();
    }

    /// <summary>Assinante do .cat é o fabricante do chip ou a Microsoft.</summary>
    internal static bool CatSignerAllowed(SerialChip chip, string? signer) =>
        RestoreSignerPublishers(chip).Any(p => AuthenticodeSigner.SignerMatches(signer, p));

    /// <summary>Teto de .cat examinados por pasta de backup (o
    /// legítimo tem um ou poucos).</summary>
    internal const int MaxCatScan = 16;

    /// <summary>.cat ao lado do .inf, sem link, com assinatura válida
    /// do fabricante do chip (WinVerifyTrust via AuthenticodeSigner).</summary>
    internal static bool CatVerified(string infPath)
    {
        SerialChip? chip = ChipForInf(Path.GetFileName(infPath));
        string? folder = Path.GetDirectoryName(infPath);
        if (chip == null || string.IsNullOrEmpty(folder)) return false;
        try
        {
            // Teto de .cat examinados: pasta gravável com muitos .cat
            // plantados multiplicava WinVerifyTrust sem limite.
            // Truncar falha fechado (não restaura), com log.
            int examined = 0;
            foreach (string cat in Directory.EnumerateFiles(folder, "*.cat"))
            {
                if (++examined > MaxCatScan)
                {
                    AppLog.WarnOnce("maker",
                        "Backup de driver serial com .cat demais; conferência parou no teto e a restauração foi recusada.");
                    return false;
                }
                if (AppSettings.IsLink(cat)) continue;
                foreach (string publisher in RestoreSignerPublishers(chip))
                    if (AuthenticodeSigner.Verify(cat, publisher).IsValid)
                        return true;
            }
        }
        catch (Exception ex)
        {
            AppLog.WarnOnce("maker", "Falha ao conferir o .cat do backup serial.", ex);
        }
        return false;
    }

    /// <summary>Pasta com carimbo dona do candidato.</summary>
    internal static string BackupFolderOf(string backupFolder, string path)
    {
        string relative = Path.GetRelativePath(backupFolder, path);
        string first = relative.Split(
            new[] { Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar },
            StringSplitOptions.RemoveEmptyEntries)[0];
        return Path.Combine(backupFolder, first);
    }

    public static bool HasBackups => RestoreCandidates().Count > 0;

    /// <summary>Devolve ao Windows só os backups reconhecidos, um a um
    /// por caminho explícito (nunca curinga recursivo).</summary>
    public static async Task<string> RestoreBackupsAsync(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var candidates = RestoreCandidates();
        if (candidates.Count == 0)
            return "Nenhum backup de driver serial reconhecido para restaurar.";
        int restored = 0;
        string lastFailure = "";
        foreach (string path in candidates)
        {
            // PARAR vale entre pacotes: o pnputil em curso termina
            // (matar no meio pode corromper o driver store), mas os
            // próximos não começam e o parcial é dito com clareza.
            if (ct.IsCancellationRequested)
                return $"Restauração cancelada: {restored} de " +
                       $"{PluralText.Count(candidates.Count, "pacote", "pacotes")} " +
                       "restaurados antes do cancelamento.";
            // Reconferência na hora de instalar: arquivo trocado entre
            // listar e restaurar não entra no driver store.
            if (VerifyBackupManifest(BackupFolderOf(BackupFolder, path)) != true
                || !CatVerified(path))
            {
                lastFailure = "backup sem manifesto válido ou sem .cat assinado pelo fabricante";
                AppLog.Warn("maker", "Restauração recusada: manifesto/.cat não conferem na hora de instalar.");
                continue;
            }
            var (c, o) = await RunAsync(
                "pnputil.exe", $"/add-driver \"{path}\" /install", CancellationToken.None);
            if (c is 0 or 259 or 3010) restored++;
            else lastFailure = LastLine(o);
        }
        return restored == candidates.Count
            ? $"Drivers restaurados ({PluralText.Count(restored, "pacote", "pacotes")})."
            : $"Restaurados {restored} de {PluralText.Count(candidates.Count, "pacote", "pacotes")}. Falha: {lastFailure}";
    }

    // ------------------------------------------------------------------ drivers oficiais embutidos no .exe

    private const string ResPrefix = "Drivers/";

    /// <summary>Recursos embutidos de um chip (nomes "Drivers/CH340/CH341SER.INF"; RecursiveDir pode vir com "\").</summary>
    private static List<string> BundleResources(SerialChip c)
    {
        if (c.Bundle == null) return new();
        string prefix = $"{ResPrefix}{c.Bundle}/";
        return typeof(MakerDrivers).Assembly.GetManifestResourceNames()
            .Where(n => n.Replace('\\', '/').StartsWith(prefix, StringComparison.OrdinalIgnoreCase)).ToList();
    }

    public static List<BundledDriver> Bundled(IReadOnlyList<SerialDriverPackage> store)
    {
        var list = new List<BundledDriver>();
        foreach (var c in Chips)
        {
            var res = BundleResources(c);
            var infs = res.Where(n => n.EndsWith(".inf", StringComparison.OrdinalIgnoreCase)).ToList();
            if (infs.Count == 0) continue;
            var versions = infs.Select(n => (Inf: Path.GetFileName(n.Replace('\\', '/')), Ver: InfVersion(n))).ToList();
            // Já instalado = o driver store tem o mesmo .inf original na mesma versão.
            bool installed = versions.All(v => store.Any(p => p.OriginalName.Equals(v.Inf, StringComparison.OrdinalIgnoreCase)
                                                            && SameDriverVersion(p.Version, v.Ver.Version)));
            list.Add(new BundledDriver
            {
                Chip = c, Installed = installed,
                Version = versions.Select(v => DriverVersionKey(v.Ver.Version)).Distinct().Count() == 1 ? versions[0].Ver.Version : $"{versions.Count} pacotes",
                Date = LatestInfDate(versions.Select(v => v.Ver.Date)),
                Files = string.Join(", ", versions.Select(v => v.Inf)),
            });
        }
        return list;
    }

    /// <summary>Chave de versão de driver para comparar: "4.0.2026.02" do
    /// .inf e "4.0.2026.2" do driver store são a mesma versão, e "1.0"
    /// é "1.0.0.0". Texto que não é versão vira a própria chave (trim),
    /// então igualdade continua exigindo o mesmo texto. Vazio não casa
    /// com nada: sem versão lida não há prova de já instalado.</summary>
    internal static string DriverVersionKey(string? version)
    {
        string text = (version ?? "").Trim();
        if (text.Length == 0) return "";
        return Version.TryParse(text, out Version? parsed)
            ? $"{parsed.Major}.{parsed.Minor}.{Math.Max(parsed.Build, 0)}.{Math.Max(parsed.Revision, 0)}"
            : text;
    }

    /// <summary>Mesma versão de driver, com zeros à esquerda e componentes
    /// faltantes normalizados; vazio nunca é igual.</summary>
    internal static bool SameDriverVersion(string? a, string? b)
    {
        string ka = DriverVersionKey(a), kb = DriverVersionKey(b);
        return ka.Length > 0 && ka.Equals(kb, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>"02/11/2026 4.0.2026.2" do pnputil em data e versão,
    /// tolerando espaços repetidos/tabulação e versão sozinha sem data
    /// (antes, espaço duplo esvaziava a versão e o pacote nunca casava
    /// com o embutido).</summary>
    internal static (string Date, string Version) SplitDriverVersion(string? value)
    {
        string[] parts = (value ?? "").Split(
            DriverVersionSeparators, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0) return ("", "");
        if (parts.Length == 1)
            return parts[0].Contains('/', StringComparison.Ordinal) ? (parts[0], "") : ("", parts[0]);
        return (parts[0], parts[1]);
    }

    private static readonly string[] InfDateFormats =
        { "M/d/yyyy", "MM/dd/yyyy", "yyyy-MM-dd" };

    private static readonly char[] DriverVersionSeparators = { ' ', '\t' };

    /// <summary>Data mais recente entre os .inf do pacote, comparada como
    /// data (MM/DD/AAAA do DriverVer), nunca como texto: como texto,
    /// "12/01/2025" venceria "02/11/2026" e a tela mostraria a data velha
    /// como se fosse a do pacote. Sem data legível, devolve a primeira
    /// não vazia; sem nenhuma, vazio.</summary>
    internal static string LatestInfDate(IEnumerable<string?> dates)
    {
        string? best = null;
        DateTime bestDate = DateTime.MinValue;
        string fallback = "";
        foreach (string? raw in dates)
        {
            string text = (raw ?? "").Trim();
            if (text.Length == 0) continue;
            if (fallback.Length == 0) fallback = text;
            if (DateTime.TryParseExact(text, InfDateFormats,
                    CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime parsed)
                && (best == null || parsed > bestDate))
            {
                best = text;
                bestDate = parsed;
            }
        }
        return best ?? fallback;
    }

    /// <summary>Lê "DriverVer = 02/11/2026, 4.0.2026.02" do .inf embutido.</summary>
    private static (string Date, string Version) InfVersion(string resource)
    {
        using var s = typeof(MakerDrivers).Assembly.GetManifestResourceStream(resource);
        if (s == null) return ("", "");
        using var r = new StreamReader(s, Encoding.Default, detectEncodingFromByteOrderMarks: true);
        for (string? line; (line = r.ReadLine()) != null;)
        {
            var m = System.Text.RegularExpressions.Regex.Match(line, @"^\s*DriverVer\s*=\s*([^,]+),\s*([\d.]+)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            if (m.Success) return (m.Groups[1].Value.Trim(), m.Groups[2].Value.Trim());
        }
        return ("", "");
    }

    /// <summary>.inf extraídos cuja assinatura do .cat não conferiu
    /// com o fabricante do chip: qualquer um deles barra a instalação
    /// inteira do pacote embutido (C-27, mesma régua da restauração
    /// de backup, que já reconferia antes do pnputil).</summary>
    internal static List<string> BundledInfsWithoutVerifiedCat(
        IEnumerable<string> infPaths, Func<string, bool> catVerified) =>
        infPaths.Where(p => !catVerified(p)).ToList();

    /// <summary>
    /// Extrai o driver embutido para uma pasta temporária e instala com pnputil (caminho oficial do Windows). Funciona com a placa
    /// desconectada: o driver fica no Windows e é usado quando ela for plugada.
    /// </summary>
    public static async Task<string> InstallBundledAsync(SerialChip c, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var res = BundleResources(c);
        if (res.Count == 0) return $"O driver do {c.Name} não está incluído nesta versão.";
        string root = Path.Combine(Path.GetTempPath(), "ResetExplode-drivers-" + Guid.NewGuid().ToString("N"));
        string dir = Path.Combine(root, c.Bundle!);
        int code; string output;
        try
        {
            foreach (var n in res)
            {
                ct.ThrowIfCancellationRequested();
                string rel = n.Replace('\\', '/')[($"{ResPrefix}{c.Bundle}/").Length..];
                string file = Path.Combine(dir, rel.Replace('/', Path.DirectorySeparatorChar));
                Directory.CreateDirectory(Path.GetDirectoryName(file)!);
                using var src = typeof(MakerDrivers).Assembly.GetManifestResourceStream(n)!;
                using var dst = File.Create(file);
                await src.CopyToAsync(dst, ct);
            }
            // Extração cancela; a instalação no driver store, uma vez
            // começada, termina (matar o pnputil no meio é pior).
            ct.ThrowIfCancellationRequested();
            // Conferir antes de instalar (C-27): cada .inf extraído
            // precisa do .cat ao lado assinado pelo fabricante do
            // chip, como a restauração de backup já exigia. Recurso
            // embutido íntegro confere; pacote adulterado em disco
            // ou extração parcial não entra no driver store.
            var infs = Directory
                .EnumerateFiles(dir, "*.inf", SearchOption.AllDirectories)
                .OrderBy(p => p, StringComparer.OrdinalIgnoreCase).ToList();
            if (infs.Count == 0)
                return $"O driver do {c.Name} não está incluído nesta versão.";
            var unverified = BundledInfsWithoutVerifiedCat(infs, CatVerified);
            if (unverified.Count > 0)
            {
                AppLog.Warn("maker",
                    "Instalação do driver embutido recusada: .cat sem " +
                    "assinatura do fabricante em " +
                    string.Join(", ", unverified.Select(Path.GetFileName)) + ".");
                return $"O driver do {c.Name} não foi instalado: a assinatura " +
                       "do catálogo de drivers (.cat) não confere com o " +
                       "fabricante do chip.";
            }
            (code, output) = await RunAsync("pnputil.exe", $"/add-driver \"{Path.Combine(dir, "*.inf")}\" /subdirs /install", CancellationToken.None);
        }
        finally
        {
            // Cancelamento/falha também limpa: antes a pasta temporária
            // com os drivers vazava quando o pnputil lançava.
            try { BenchTemp.DeleteTreeNoLinks(root); }
            catch (Exception ex) { AppLog.Warn("maker", "Não foi possível apagar os drivers temporários após o pnputil.", ex); }
        }
        return code switch
        {
            0 => $"Driver do {c.Name} instalado.",
            3010 => $"Driver do {c.Name} instalado. Reinicie o PC para finalizar.",
            259 => $"Driver do {c.Name} adicionado ao Windows: será usado quando a placa for plugada.",
            _ => $"O Windows não aceitou o driver do {c.Name}: {LastLine(output)}",
        };
    }

    // ------------------------------------------------------------------ Arduino IDE

    /// <summary>Programas que costumam prender a porta COM (só auxiliares e terminais: a IDE em si não é fechada).</summary>
    public static readonly string[] PortHolders =
        { "serial-monitor", "serial-discovery", "arduino-cli", "putty", "CoolTerm", "ttermpro", "Cura", "UltiMaker-Cura",
          "PrusaSlicer", "Repetier-Host", "pronterface", "MobaXterm", "RealTerm", "Termite" };

    /// <summary>Identidade de um programa que prende a porta: PID, início e nome.</summary>
    public sealed record PortHolder(int Pid, long StartTicksUtc, string Name);

    /// <summary>
    /// Programas conhecidos prendendo portas COM, por identidade (os
    /// objetos Process são descartados aqui; fechar reconfere antes).
    /// Falha ao listar um nome é registrada, não vira "nenhum programa".
    /// </summary>
    public static List<PortHolder> RunningPortHolders()
    {
        var result = new List<PortHolder>();
        foreach (string name in PortHolders)
        {
            Process[] procs;
            try { procs = Process.GetProcessesByName(name); }
            catch (Exception ex)
            {
                AppLog.WarnOnce("maker", "Falha ao listar programas que prendem portas COM.", ex);
                continue;
            }
            foreach (Process p in procs)
            {
                try { result.Add(new PortHolder(p.Id, StartTicksUtc(p), p.ProcessName)); }
                catch (Exception ex) { AppLog.WarnOnce("maker", "Falha ao identificar programa que prende porta COM.", ex); }
                finally { p.Dispose(); }
            }
        }
        return result;
    }

    private static long StartTicksUtc(Process p)
    {
        try { return p.StartTime.ToUniversalTime().Ticks; }
        catch (Exception ex)
        {
            AppLog.WarnOnce("maker", "Início de processo ilegível ao conferir identidade.", ex);
            return 0; // processo de outro usuário: identidade pelo PID+nome
        }
    }

    /// <summary>
    /// Fecha um detentor reconferindo a identidade (PID + início + nome
    /// + sessão) antes de matar a árvore: PID reutilizado entre listar
    /// e confirmar não pode derrubar programa alheio. Só conta como
    /// fechado quem realmente saiu dentro do teto.
    /// </summary>
    public static bool ClosePortHolder(PortHolder holder)
    {
        Process? p = null;
        try
        {
            p = Process.GetProcessById(holder.Pid);
            int session;
            try { using Process self = Process.GetCurrentProcess(); session = self.SessionId; }
            catch (Exception ex)
            {
                AppLog.WarnOnce("maker", "Sessão atual ilegível ao conferir identidade.", ex);
                session = p.SessionId;
            }
            if (!Optimizer.MatchesIdentity(holder.Pid, holder.StartTicksUtc,
                    p.Id, StartTicksUtc(p), p.SessionId, session,
                    p.ProcessName, holder.Name))
                return false;
            if (p.HasExited) return true;
            p.Kill(entireProcessTree: true);
            return p.WaitForExit(3000);
        }
        catch (Exception ex)
        {
            AppLog.Warn("maker", "Falha ao fechar um programa que prendia a porta COM.", ex);
            return false;
        }
        finally { p?.Dispose(); }
    }

    public static bool IdeRunning
    {
        get
        {
            Process[] procs = Process.GetProcessesByName("Arduino IDE");
            foreach (Process p in procs) p.Dispose();
            return procs.Length > 0;
        }
    }

    /// <summary>Teto de subchaves Uninstall examinadas por fonte ao
    /// procurar a Arduino IDE (o normal é centenas; HKCU é gravável
    /// sem administrador, como em AppInstaller.InstalledNames).</summary>
    internal const int MaxIdeScan = 5_000;

    public static string? IdeVersion()
    {
        foreach (var (hive, view) in new[] { (RegistryHive.LocalMachine, RegistryView.Registry64), (RegistryHive.CurrentUser, RegistryView.Default),
                                             (RegistryHive.LocalMachine, RegistryView.Registry32) })
        {
            try
            {
                using var baseKey = RegistryKey.OpenBaseKey(hive, view);
                using var root = baseKey.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall");
                if (root == null) continue;
                var subs = AppInstaller.SubKeyNamesCapped(root,
                    MaxIdeScan, out bool truncated);
                if (truncated)
                    AppLog.WarnOnce("maker",
                        $"Uninstall com entradas demais numa fonte: só as primeiras {MaxIdeScan} foram examinadas ao procurar a Arduino IDE.");
                foreach (var sub in subs)
                {
                    using var k = root!.OpenSubKey(sub);
                    if (k?.GetValue("DisplayName") is string n && n.StartsWith("Arduino IDE", StringComparison.OrdinalIgnoreCase))
                        return k.GetValue("DisplayVersion") as string ?? n;
                }
            }
            catch (Exception ex) { AppLog.WarnOnce("maker", "Falha ao procurar a Arduino IDE no registro.", ex); }
        }
        return null;
    }

    private static string Arduino15 => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Arduino15");

    /// <summary>Teto de itens examinados ao medir a pasta staging.</summary>
    internal const int MaxStagingScan = 100_000;

    /// <summary>Teto de índices examinados ao limpar o cache da
    /// Arduino IDE: a pasta Arduino15 é gravável pelo usuário e
    /// dezenas de milhares de arquivos *_index*.json plantados
    /// prenderiam a limpeza (o normal são poucos índices).</summary>
    internal const int MaxIdeIndexScan = 1_000;

    /// <summary>
    /// Mede a árvore da staging sem seguir junção/link. A soma antiga
    /// (AllDirectories) atravessava junção interna: contava bytes de
    /// fora da pasta, podia prender a limpeza numa árvore enorme ou em
    /// laço para a pasta-mãe, e a exclusão recursiva seguinte não
    /// tinha como saber do link. Link interno (ou teto atingido, sem
    /// conferir a árvore inteira) é reportado para a limpeza recusar
    /// apagar — falha fechada, como já acontece com a raiz.
    /// </summary>
    internal static (long Size, bool HasLink, bool Capped) MeasureStagingTree(
        string root, int maxScan)
    {
        if (maxScan <= 0 || !Directory.Exists(root)) return (0, false, false);
        try
        {
            if ((File.GetAttributes(root) & FileAttributes.ReparsePoint) != 0)
                return (0, true, false);
        }
        catch (Exception ex)
        {
            AppLog.WarnOnce("maker", "Falha ao inspecionar a pasta temporária da Arduino IDE.", ex);
            return (0, false, false);
        }
        long size = 0;
        bool hasLink = false;
        int scanned = 0;
        var pending = new Stack<string>();
        pending.Push(root);
        while (pending.Count > 0)
        {
            string dir = pending.Pop();
            try
            {
                foreach (string entry in Directory.EnumerateFileSystemEntries(dir))
                {
                    if (++scanned > maxScan) return (size, hasLink, true);
                    FileAttributes attrs;
                    try { attrs = File.GetAttributes(entry); }
                    catch (Exception ex)
                    {
                        AppLog.WarnOnce("maker", "Item ilegível ao medir a pasta temporária da Arduino IDE.", ex);
                        continue;
                    }
                    if ((attrs & FileAttributes.ReparsePoint) != 0)
                    {
                        hasLink = true;
                        continue;
                    }
                    if ((attrs & FileAttributes.Directory) != 0)
                    {
                        pending.Push(entry);
                        continue;
                    }
                    try
                    {
                        long length = new FileInfo(entry).Length;
                        size = length > long.MaxValue - size
                            ? long.MaxValue : size + length;
                    }
                    catch (Exception ex)
                    {
                        AppLog.WarnOnce("maker", "Arquivo ilegível ao medir a pasta temporária da Arduino IDE.", ex);
                    }
                }
            }
            catch (Exception ex)
            {
                AppLog.WarnOnce("maker", "Falha ao medir a pasta temporária da Arduino IDE.", ex);
            }
        }
        return (size, hasLink, false);
    }

    /// <summary>
    /// Apaga os índices baixados (package_index/library_index) e a pasta staging do Arduino15. Resolve a IDE travada em
    /// "Downloading index" ou erro ao instalar placas/bibliotecas. As placas e bibliotecas instaladas ficam.
    /// </summary>
    public static string ClearIdeCache()
    {
        if (!Directory.Exists(Arduino15)) return "Pasta Arduino15 não encontrada (a IDE ainda não foi aberta neste usuário).";
        // Junction/symlink aqui faria a limpeza apagar fora da pasta
        // pretendida (mesma guarda do BenchTemp): recusa honesta.
        if ((File.GetAttributes(Arduino15) & FileAttributes.ReparsePoint) != 0)
            return "A pasta Arduino15 é um link (junction/symlink); por segurança, nada foi apagado.";
        int n = 0, failed = 0;
        var indexFiles = AppInstaller.TakeCapped(
            Directory.EnumerateFiles(Arduino15, "*_index*.json*"),
            MaxIdeIndexScan, out bool indexTruncated);
        if (indexTruncated)
        {
            failed++;
            AppLog.WarnOnce("maker",
                $"Arduino15 com índices demais: só os primeiros {MaxIdeIndexScan} foram examinados na limpeza do cache.");
        }
        foreach (var f in indexFiles)
            try { File.Delete(f); n++; }
            catch (Exception ex) { failed++; AppLog.Warn("maker", "Falha ao apagar um índice do cache da Arduino IDE.", ex); }
        string staging = Path.Combine(Arduino15, "staging");
        long freed = 0;
        string note = "";
        if (Directory.Exists(staging)
            && (File.GetAttributes(staging) & FileAttributes.ReparsePoint) != 0)
        {
            failed++;
            AppLog.Warn("maker", "Pasta staging da Arduino IDE é link; limpeza dela recusada.");
        }
        else if (Directory.Exists(staging))
        {
            var (size, hasLink, capped) =
                MeasureStagingTree(staging, MaxStagingScan);
            if (hasLink)
            {
                failed++;
                AppLog.Warn("maker", "Pasta staging da Arduino IDE contém link interno; limpeza dela recusada.");
                note = " A pasta temporária contém um link (junction/symlink) dentro dela; por segurança, ela não foi apagada — remova o link manualmente e tente de novo.";
            }
            else if (capped)
            {
                failed++;
                AppLog.Warn("maker", "Pasta staging da Arduino IDE passou do teto de varredura; limpeza dela recusada.");
                note = " A pasta temporária é grande demais para conferir com segurança (teto de varredura); por segurança, ela não foi apagada.";
            }
            else
            {
                // Apagar sem seguir link: conferir antes e apagar
                // recursivo depois deixava corrida (subpasta trocada
                // por junction entre medir e apagar).
                if (BenchTemp.DeleteTreeNoLinks(staging, MaxStagingScan))
                    freed = size;
                else
                {
                    failed++;
                    AppLog.Warn("maker", "Falha ao apagar a pasta temporária da Arduino IDE.");
                }
            }
        }
        return FormatClearIdeCache(n, failed, freed, note);
    }

    /// <summary>Texto da limpeza de cache da IDE com plural certo:
    /// "1 índice apagado", "1 item não pôde ser apagado".</summary>
    internal static string FormatClearIdeCache(
        int indices, int failed, long freedBytes, string note)
    {
        string result =
            $"{PluralText.Count(indices, "índice apagado", "índices apagados")} e " +
            $"{freedBytes / 1048576.0:0} MB de downloads temporários liberados. " +
            "A IDE baixa os índices de novo ao abrir.";
        return (failed == 0 ? result
            : result + $" {PluralText.Count(failed, "item não pôde", "itens não puderam")} ser apagado{(failed == 1 ? "" : "s")} (em uso?).") + note;
    }

    // ------------------------------------------------------------------ vereditos do pnputil (puros)

    /// <summary>3010 = sucesso com reinicialização pendente
    /// (ERROR_SUCCESS_REBOOT_REQUIRED), não falha: tratar como falha
    /// convida a repetir uma operação destrutiva já concluída.</summary>
    internal static bool PnputilSuccess(int code) => code is 0 or 3010;

    /// <summary>Reinstalar: remoção e redetecção são etapas distintas;
    /// sem redetecção confirmada não se afirma que detectou de novo.</summary>
    internal static string ReinstallVerdict(int removeCode, int scanCode, string lastLine)
    {
        if (!PnputilSuccess(removeCode))
            return $"pnputil não conseguiu remover: {SafeLine(lastLine)}";
        if (!PnputilSuccess(scanCode))
            return "Dispositivo removido, mas a redetecção falhou: desconecte e reconecte a placa ou reinicie o PC.";
        return "Reinstalado: o Windows detectou o dispositivo de novo."
               + (removeCode == 3010 || scanCode == 3010 ? " Reinicie o PC para finalizar." : "");
    }

    /// <summary>Remover pacote: idem, sem prometer redetecção que falhou.</summary>
    internal static string RemoveVerdict(int deleteCode, int scanCode, string title, string dir, string lastLine)
    {
        if (!PnputilSuccess(deleteCode))
            return $"Não foi possível remover: {SafeLine(lastLine)}";
        string baseText = $"{title} removido (backup em {dir}).";
        if (!PnputilSuccess(scanCode))
            return baseText + " A redetecção falhou: reconecte a placa ou reinicie o PC.";
        return baseText + (deleteCode == 3010 || scanCode == 3010 ? " Reinicie o PC para finalizar." : "");
    }

    /// <summary>Restaurar: 259 (ERROR_NO_MORE_ITEMS) é o mesmo
    /// sucesso-adicionado da instalação embutida — pacotes de volta ao
    /// driver store, usados quando a placa for conectada.</summary>
    internal static string RestoreVerdict(int code, string lastLine) => code switch
    {
        0 => "Drivers restaurados.",
        3010 => "Drivers restaurados. Reinicie o PC para finalizar.",
        259 => "Drivers devolvidos ao Windows: serão usados quando a placa for conectada.",
        _ => $"Falhou: {SafeLine(lastLine)}",
    };

    // ------------------------------------------------------------------ manifesto de integridade do backup

    internal const string ManifestName = "reset-explode-manifesto.txt";
    internal const int MaxManifestFiles = 1_000;
    private const int MaxManifestBytes = 256_000;

    /// <summary>Arquivos do backup (relativos, com "/"), sem seguir
    /// link e com teto; link interno ou profundidade além da estrutura
    /// do export são sinalizados para recusar.</summary>
    internal static List<string> BackupFiles(
        string dir, int maxFiles, out bool hasLink, out bool capped)
    {
        var files = new List<string>();
        hasLink = false;
        capped = false;
        if (maxFiles <= 0 || !Directory.Exists(dir)) return files;
        var pending = new Stack<(string Dir, int Depth)>();
        pending.Push((dir, 0));
        while (pending.Count > 0 && !hasLink && !capped)
        {
            var (current, depth) = pending.Pop();
            foreach (string entry in Directory.EnumerateFileSystemEntries(current))
            {
                FileAttributes attrs = File.GetAttributes(entry);
                // Link, profundidade ou teto recusam o backup inteiro
                // nos chamadores: seguir enumerando uma pasta gravável
                // com centenas de milhares de entradas só prendia a
                // janela sem mudar o resultado. Para na hora.
                if ((attrs & FileAttributes.ReparsePoint) != 0)
                {
                    hasLink = true;
                    break;
                }
                if ((attrs & FileAttributes.Directory) != 0)
                {
                    if (depth >= 2) { capped = true; break; }
                    pending.Push((entry, depth + 1));
                    continue;
                }
                string relative = Path.GetRelativePath(dir, entry)
                    .Replace('\\', '/');
                if (relative.Equals(ManifestName, StringComparison.OrdinalIgnoreCase))
                    continue;
                if (files.Count >= maxFiles) { capped = true; break; }
                files.Add(relative);
            }
        }
        files.Sort(StringComparer.OrdinalIgnoreCase);
        return files;
    }

    /// <summary>Grava "&lt;sha256&gt;  &lt;caminho relativo&gt;" de cada
    /// arquivo exportado. Lança em link/teto/falha de leitura.</summary>
    internal static void WriteBackupManifest(string dir)
    {
        List<string> files = BackupFiles(
            dir, MaxManifestFiles, out bool hasLink, out bool capped);
        if (hasLink || capped || files.Count == 0)
            throw new IOException(
                "Backup com link, arquivos demais ou vazio; manifesto não gravado.");
        var lines = files.Select(relative =>
            $"{AppUpdateService.Sha256OfFile(Path.Combine(dir, relative.Replace('/', Path.DirectorySeparatorChar)))}  {relative}");
        AtomicFile.WriteText(Path.Combine(dir, ManifestName),
            string.Join("\n", lines) + "\n");
    }

    /// <summary>Manifesto estrito: hash hex de 64, caminho relativo sem
    /// escape, sem duplicado. Fora disso, null.</summary>
    internal static Dictionary<string, string>? ParseBackupManifest(string? text)
    {
        if (string.IsNullOrWhiteSpace(text) || text.Length > MaxManifestBytes)
            return null;
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (string raw in text.Split('\n'))
        {
            string line = raw.TrimEnd('\r');
            if (line.Length == 0) continue;
            if (line.Length < 67 || line[64] != ' ' || line[65] != ' ')
                return null;
            string hash = line[..64];
            string relative = line[66..];
            if (!hash.All(c => char.IsAsciiHexDigit(c) && !char.IsAsciiLetterUpper(c)))
                return null;
            if (relative.Length == 0 || relative.StartsWith('/')
                || relative.Contains('\\', StringComparison.Ordinal)
                || relative.Split('/').Any(s => s is "" or "." or "..")
                || relative.Equals(ManifestName, StringComparison.OrdinalIgnoreCase))
                return null;
            if (!map.TryAdd(relative, hash)) return null;
            if (map.Count > MaxManifestFiles) return null;
        }
        return map.Count == 0 ? null : map;
    }

    /// <summary>true = manifesto confere inteiro; false = presente mas
    /// não confere (arquivo faltando, sobrando, hash diverso, link);
    /// null = sem manifesto (backup antigo).</summary>
    internal static bool? VerifyBackupManifest(string dir)
    {
        string manifestPath = Path.Combine(dir, ManifestName);
        try
        {
            if (!File.Exists(manifestPath)) return null;
            if (AppSettings.IsLink(manifestPath)) return false;
            Dictionary<string, string>? expected = ParseBackupManifest(
                LocalFiles.ReadTextCapped(manifestPath, MaxManifestBytes));
            if (expected == null) return false;
            List<string> actual = BackupFiles(
                dir, MaxManifestFiles, out bool hasLink, out bool capped);
            if (hasLink || capped || actual.Count != expected.Count)
                return false;
            foreach (string relative in actual)
            {
                if (!expected.TryGetValue(relative, out string? hash))
                    return false;
                string full = Path.Combine(dir,
                    relative.Replace('/', Path.DirectorySeparatorChar));
                if (!string.Equals(AppUpdateService.Sha256OfFile(full), hash,
                        StringComparison.Ordinal))
                    return false;
            }
            return true;
        }
        catch (Exception ex)
        {
            AppLog.Warn("maker", "Falha ao conferir o manifesto do backup de driver serial.", ex);
            return false;
        }
    }

    /// <summary>Backup exportado de verdade tem ao menos um .inf
    /// perto da raiz (estrutura do export do pnputil: na pasta ou um
    /// nível abaixo); pasta ausente/ilegível conta como vazio.
    /// Profundidade com teto: sem .inf perto da raiz, árvore profunda
    /// plantada na pasta de backup não prende a conferência — e
    /// .inf só fundo demais não conta como backup (falha fechada,
    /// a remoção é cancelada).</summary>
    internal static bool HasExportedInf(string dir)
    {
        try
        {
            return Directory.Exists(dir)
                   && Directory.EnumerateFiles(dir, "*.inf",
                          RecursiveNoLink(3)).Any();
        }
        catch (Exception ex)
        {
            AppLog.Warn("maker", "Falha ao conferir o backup exportado do pacote.", ex);
            return false;
        }
    }

    // ------------------------------------------------------------------ utilidades

    private static async Task<(int Code, string Output)> RunAsync(string exe, string args, CancellationToken ct)
    {
        ExternalProcessResult result = await ExternalProcess.RunAsync(
            exe, args, TimeSpan.FromMinutes(10), maxOutputChars: 2_000_000, ct: ct);
        // Só o verbo da operação e o código: argumentos carregam
        // identificador de dispositivo e caminhos do usuário.
        string verb = args.Split(' ')[0];
        if (result.TimedOut)
            AppLog.Warn("maker", ExternalProcess.TimeoutText(
                $"pnputil {verb}", result.KillConfirmed));
        else if (result.ExitCode is not (0 or 3010 or 259))
            AppLog.Warn("maker", $"pnputil {verb} falhou (código {result.ExitCode}).");
        string output = result.Output + result.Error;
        if (result.TimedOut && output.Trim().Length == 0)
            output = result.KillConfirmed
                ? "a operação demorou demais e foi encerrada"
                : "a operação demorou demais; o encerramento foi pedido, mas não confirmado";
        return (result.ExitCode, output);
    }

    private static string LastLine(string s) => SafeLine(
        s.Split('\n', '\r').Select(l => l.Trim()).LastOrDefault(l => l.Length > 0) ?? "");

    internal static string SafeLine(string? line) =>
        string.IsNullOrWhiteSpace(line) ? "" : UserErrorText.Sanitize(line);
}

