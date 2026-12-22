using System.Globalization;
using System.Diagnostics;
using System.IO;
using Microsoft.Win32;

namespace ResetExplode;

/// <summary>Programa que abre junto com o Windows (chave Run do registro ou atalho na pasta Inicializar).</summary>
public sealed class StartupEntry
{
    public string Name { get; init; } = "";
    public string Command { get; init; } = "";
    public string Source { get; init; } = "";          // ex.: "Registro · usuário"
    public bool Machine { get; init; }                 // HKLM / pasta comum: precisa de administrador
    public bool Enabled { get; set; }
    public string Detail { get; init; } = "";          // descrição · fabricante
    private string _friendlyName = "";
    /// <summary>Nome amigável exibido como título da linha (régua de
    /// StartupManager.FriendlyNameFor). Nunca vazio na prática: sem nome
    /// amigável gravado, cai para o nome cru (Name) — a linha nunca
    /// nasce sem título.</summary>
    public string FriendlyName
    {
        get => string.IsNullOrWhiteSpace(_friendlyName) ? Name : _friendlyName;
        init => _friendlyName = value ?? "";
    }
    /// <summary>Nome cru como detalhe secundário, pronto para a tela:
    /// só aparece quando difere do título amigável; vazio quando é o
    /// mesmo (a comparação mora aqui, fora do XAML — §1.2.3 da spec).</summary>
    public string SecondaryName =>
        string.Equals(FriendlyName, Name, StringComparison.OrdinalIgnoreCase) ? "" : Name;
    public bool FileMissing { get; init; }

    /// <summary>Ícone real do executável (#31 da S11), extraído fora
    /// da UI durante a varredura e congelado; nulo quando não há
    /// executável conhecido ou o arquivo não tem ícone — nesse caso a
    /// tela mostra o monograma de reserva, nunca um logo de terceiro.</summary>
    public System.Windows.Media.ImageSource? Icon { get; init; }

    /// <summary>Iniciais do monograma de reserva do tile, pela régua
    /// da casa (a mesma da Biblioteca e dos Apps).</summary>
    public string Initials => LauncherPresentation.Initials(FriendlyName);

    /// <summary>Degradê do monograma de reserva do tile.</summary>
    public System.Windows.Media.Brush MonogramBrush => LauncherPresentation.MonogramBrush(FriendlyName);
    internal bool Unreadable { get; init; }          // valor Run não textual: não remover (backup não reproduz)
    internal bool ApprovalUnreadable { get; init; }  // estado de ativação não lido: nunca exibido como ATIVADO (C-13)

    internal string Kind { get; init; } = "";          // Run | Run32 | Folder
    internal string? FilePath { get; init; }           // só para Folder

    public string State => Unreadable ? "ILEGÍVEL" : ApprovalUnreadable ? "NÃO LIDO" : FileMissing ? "ARQUIVO NÃO EXISTE" : Enabled ? "ATIVADO" : "DESATIVADO";
}

/// <summary>Item removido, guardado para "Restaurar removidos".</summary>
public sealed class StartupBackup
{
    public string Kind { get; set; } = "";
    public bool Machine { get; set; }
    public string Name { get; set; } = "";
    public string? Command { get; set; }   // registro
    public string? Backup { get; set; }    // pasta: cópia do atalho em %AppData%\ResetExplode\Startup
    public string? Original { get; set; }  // pasta: caminho original
}

/// <summary>
/// Lista, ativa/desativa e remove programas de inicialização. Desativar usa as mesmas chaves StartupApproved do
/// Gerenciador de Tarefas (a entrada continua lá e pode ser religada); remover apaga a entrada, com cópia para desfazer.
/// </summary>
public static class StartupManager
{
    private const string RunPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ApprovedPath = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\";
    public static string BackupFolder => Path.Combine(AppSettings.Folder, "Startup");

    /// <summary>Teto de itens examinados por fonte (o normal é dezenas).</summary>
    internal const int MaxStartupScan = 1_000;

    /// <summary>Primeiros <paramref name="max"/> itens da fonte, parando
    /// de enumerar ao detectar o excedente. Teto zero/negativo não
    /// examina nada.</summary>
    internal static List<string> TakeCapped(
        IEnumerable<string> source, int max, out bool truncated)
    {
        truncated = false;
        var list = new List<string>();
        foreach (string item in source)
        {
            if (list.Count >= max) { truncated = true; break; }
            list.Add(item);
        }
        return list;
    }

    private static List<string> RegistryValuesCapped(Microsoft.Win32.RegistryKey key, string fonte)
    {
        var list = AppInstaller.ValueNamesCapped(key, MaxStartupScan, out bool truncated);
        if (truncated)
            AppLog.WarnOnce("inicializacao",
                $"Fonte de inicialização ({fonte}) com itens demais: só os primeiros {MaxStartupScan} foram examinados.");
        return list;
    }

    private static List<string> SourceCapped(IEnumerable<string> source, string fonte)
    {
        var list = TakeCapped(source, MaxStartupScan, out bool truncated);
        if (truncated)
            AppLog.WarnOnce("inicializacao",
                $"Fonte de inicialização ({fonte}) com itens demais: só os primeiros {MaxStartupScan} foram examinados.");
        return list;
    }

    public static List<StartupEntry> List() => List(out _);

    /// <summary>Lista com as fontes que falharam ao ler (C-13): lista
    /// parcial não pode parecer completa no resumo da aba.</summary>
    public static List<StartupEntry> List(out IReadOnlyList<string> failedSources)
    {
        var list = new List<StartupEntry>();
        var failed = new List<string>();
        if (!ReadRun(list, RegistryHive.CurrentUser, RegistryView.Default, "Run", false, "Registro · usuário"))
            failed.Add("Registro · usuário");
        if (!ReadRun(list, RegistryHive.LocalMachine, RegistryView.Registry64, "Run", true, "Registro · todos os usuários"))
            failed.Add("Registro · todos os usuários");
        if (!ReadRun(list, RegistryHive.LocalMachine, RegistryView.Registry32, "Run32", true, "Registro · todos os usuários (32 bits)"))
            failed.Add("Registro · todos os usuários (32 bits)");
        if (!ReadFolder(list, Environment.GetFolderPath(Environment.SpecialFolder.Startup), false, "Pasta Inicializar · usuário"))
            failed.Add("Pasta Inicializar · usuário");
        if (!ReadFolder(list, Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup), true, "Pasta Inicializar · todos os usuários"))
            failed.Add("Pasta Inicializar · todos os usuários");
        failedSources = failed;
        return list.OrderBy(e => e.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    /// <summary>Comando da chave Run só quando é texto: REG_MULTI_SZ/
    /// BINARY/DWORD virava "System.String[]" via ToString, era exibido
    /// como comando e, ao remover/restaurar, o valor original se perdia
    /// e o backup gravava esse lixo. Não textual = ilegível (nulo).</summary>
    internal static string? CommandText(object? value) => value as string;

    private static bool ReadRun(List<StartupEntry> list, RegistryHive hive, RegistryView view, string kind, bool machine, string source)
    {
        try
        {
            using var baseKey = RegistryKey.OpenBaseKey(hive, view);
            using var key = baseKey.OpenSubKey(RunPath);
            if (key == null) return true;
            foreach (var name in RegistryValuesCapped(key, source))
            {
                if (string.IsNullOrEmpty(name)) continue;
                string? cmd = CommandText(key.GetValue(name));
                string? exe = ExeFromCommand(cmd);
                var approval = Approval(machine, kind, name);
                var info = cmd == null ? ("", name) : DescribeEntry(exe, name);
                list.Add(new StartupEntry
                {
                    Name = name, Command = cmd ?? "", Source = source, Machine = machine, Kind = kind,
                    Enabled = approval.Enabled, ApprovalUnreadable = approval.Unreadable,
                    Detail = cmd == null
                        ? "valor ilegível no registro (tipo não textual) — não removido pelo app"
                        : info.Item1,
                    FriendlyName = info.Item2,
                    FileMissing = exe != null && !File.Exists(exe),
                    Icon = StartupIcon.Load(exe),
                    Unreadable = cmd == null,
                });
            }
        }
        catch (Exception ex) { AppLog.Warn("inicializacao", "Falha ao ler uma fonte de programas da inicialização (registro).", ex); return false; }
        return true;
    }

    private static bool ReadFolder(List<StartupEntry> list, string folder, bool machine, string source)
    {
        try
        {
            if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) return true;
            foreach (var file in SourceCapped(Directory.EnumerateFiles(folder), source))
            {
                string fn = Path.GetFileName(file);
                if (fn.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase)) continue;
                string? target = file.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) ? ShortcutTarget(file) : null;
                string? exe = target != null ? ExeFromCommand(target) : file;
                var approval = Approval(machine, "StartupFolder", fn);
                string rawName = Path.GetFileNameWithoutExtension(fn);
                var info = DescribeEntry(exe, rawName);
                list.Add(new StartupEntry
                {
                    Name = rawName, Command = target ?? file, Source = source, Machine = machine,
                    Kind = "Folder", FilePath = file,
                    Enabled = approval.Enabled,
                    ApprovalUnreadable = approval.Unreadable,
                    Detail = info.Item1, FriendlyName = info.Item2,
                    Icon = StartupIcon.Load(exe),
                    FileMissing = target != null && exe != null && !File.Exists(exe),
                });
            }
        }
        catch (Exception ex) { AppLog.Warn("inicializacao", "Falha ao ler uma fonte de programas da inicialização (pasta).", ex); return false; }
        return true;
    }

    // ----- ativar / desativar (StartupApproved, como o Gerenciador de Tarefas) -----

    private static string ApprovedKind(StartupEntry e) => e.Kind == "Folder" ? "StartupFolder" : e.Kind;
    private static string ApprovedName(StartupEntry e) => e.Kind == "Folder" ? Path.GetFileName(e.FilePath!) : e.Name;

    /// <summary>Estado de ativação lido do StartupApproved. Falha de
    /// leitura NÃO vira "ativado" (C-13): devolve não lido, e a tela
    /// mostra NÃO LIDO em vez de ATIVADO.</summary>
    private static (bool Enabled, bool Unreadable) Approval(bool machine, string kind, string name)
    {
        try
        {
            using var key = (machine ? Registry.LocalMachine : Registry.CurrentUser).OpenSubKey(ApprovedPath + kind);
            return (ApprovedState(key?.GetValue(name) as byte[]), false);
        }
        catch (Exception ex)
        {
            AppLog.WarnOnce("inicializacao",
                "Falha ao ler o estado de ativação de um programa da inicialização; estado exibido como não lido.", ex);
            return (false, true);
        }
    }

    /// <summary>StartupApproved: 02/06 = ativado, 03/07 = desativado; sem valor = ativado (como o Gerenciador de Tarefas).</summary>
    internal static bool ApprovedState(byte[]? data) =>
        data is not { Length: > 0 } || (data[0] & 1) == 0;

    /// <summary>Valor binário do StartupApproved: 12 bytes, primeiro byte 2 (ativado) ou 3 (desativado, com o instante).</summary>
    internal static byte[] ApprovedData(bool enabled, DateTime utcNow)
    {
        var data = new byte[12];
        data[0] = enabled ? (byte)2 : (byte)3;
        if (!enabled) BitConverter.GetBytes(utcNow.ToFileTimeUtc()).CopyTo(data, 4);
        return data;
    }

    public static void SetEnabled(StartupEntry e, bool enabled)
    {
        var data = ApprovedData(enabled, DateTime.UtcNow);
        using var key = (e.Machine ? Registry.LocalMachine : Registry.CurrentUser).CreateSubKey(ApprovedPath + ApprovedKind(e));
        key.SetValue(ApprovedName(e), data, RegistryValueKind.Binary);
        e.Enabled = enabled;
    }

    // ----- remover / restaurar -----

    public static StartupBackup Remove(StartupEntry e)
    {
        if (e.Unreadable)
            throw new InvalidOperationException(
                "Entrada com valor ilegível no registro não é removida pelo app, para o valor original não se perder.");
        StartupBackup b;
        if (e.Kind == "Folder")
        {
            // Subpasta atrás de link moveria o atalho para o alvo.
            string backupFolder = AppSettings.EnsureSubfolder("Startup");
            string copy = Path.Combine(backupFolder, $"{DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture)}-{Path.GetFileName(e.FilePath!)}");
            File.Move(e.FilePath!, copy);
            b = new StartupBackup { Kind = e.Kind, Machine = e.Machine, Name = e.Name, Backup = copy, Original = e.FilePath };
        }
        else
        {
            using var baseKey = RegistryKey.OpenBaseKey(e.Machine ? RegistryHive.LocalMachine : RegistryHive.CurrentUser,
                                                    e.Kind == "Run32" ? RegistryView.Registry32 : e.Machine ? RegistryView.Registry64 : RegistryView.Default);
            using var key = baseKey.OpenSubKey(RunPath, writable: true)
                            ?? throw new InvalidOperationException("Chave Run não encontrada.");
            key.DeleteValue(e.Name);
            b = new StartupBackup { Kind = e.Kind, Machine = e.Machine, Name = e.Name, Command = e.Command };
        }
        try
        {
            using var ap = (e.Machine ? Registry.LocalMachine : Registry.CurrentUser).OpenSubKey(ApprovedPath + ApprovedKind(e), writable: true);
            ap?.DeleteValue(ApprovedName(e), throwOnMissingValue: false);
        }
        catch (Exception ex)
        {
            AppLog.Warn("inicializacao", "Falha ao limpar o estado ativado/desativado da entrada removida.", ex);
        }
        return b;
    }

    /// <summary>
    /// Backup de inicialização só é restaurável no formato que o próprio
    /// Remove produz: tipo fechado, comando com teto, cópia dentro da
    /// pasta de backup com o carimbo de data e original como filho direto
    /// da pasta Inicializar correspondente. settings.json plantado não
    /// vira persistência em HKLM nem sobrescrita de arquivo arbitrário
    /// quando a pessoa eleva o programa e clica em restaurar.
    /// </summary>
    internal static bool IsRestorable(StartupBackup b, string backupFolder,
        string userStartupFolder, string commonStartupFolder)
    {
        if (b == null || string.IsNullOrWhiteSpace(b.Name) ||
            b.Name.Length > 255 || b.Name.Contains('\0', StringComparison.Ordinal)) return false;
        if (b.Kind is "Run" or "Run32")
        {
            if (b.Kind == "Run32" && !b.Machine) return false;
            return b.Backup == null && b.Original == null &&
                !string.IsNullOrWhiteSpace(b.Command) &&
                b.Command.Length <= 4096 && !b.Command.Contains('\0', StringComparison.Ordinal);
        }
        if (b.Kind != "Folder" || b.Command != null ||
            string.IsNullOrEmpty(b.Backup) || string.IsNullOrEmpty(b.Original))
            return false;
        string startupFolder = b.Machine ? commonStartupFolder : userStartupFolder;
        if (string.IsNullOrEmpty(backupFolder) ||
            string.IsNullOrEmpty(startupFolder)) return false;
        // Pasta de backup atrás de link: o arquivo "dentro" dela é do
        // alvo, não um backup nosso — restaurar moveria arquivo alheio
        // para a pasta de inicialização.
        if (AppSettings.IsLink(backupFolder)) return false;
        string backupFull, originalFull;
        try
        {
            backupFull = Path.GetFullPath(b.Backup);
            originalFull = Path.GetFullPath(b.Original);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException
            or PathTooLongException) { return false; }
        if (!IsDirectChild(backupFull, backupFolder) ||
            !IsDirectChild(originalFull, startupFolder)) return false;
        string originalName = Path.GetFileName(originalFull);
        if (originalName.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase))
            return false;
        // A cópia do Remove é "yyyyMMdd-HHmmss-<nome original>".
        string backupName = Path.GetFileName(backupFull);
        return backupName.Length == 16 + originalName.Length &&
            backupName[8] == '-' && backupName[15] == '-' &&
            backupName[..8].All(char.IsAsciiDigit) &&
            backupName[9..15].All(char.IsAsciiDigit) &&
            backupName[16..].Equals(originalName, StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsDirectChild(string fullPath, string folder)
    {
        string parent = Path.GetDirectoryName(fullPath) ?? "";
        string expected = Path.GetFullPath(folder)
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        return parent.Equals(expected, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Validação com as pastas reais desta máquina.</summary>
    internal static bool IsRestorable(StartupBackup b) => IsRestorable(b,
        BackupFolder,
        Environment.GetFolderPath(Environment.SpecialFolder.Startup),
        Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup));

    /// <summary>Motivo que impede restaurar um atalho da pasta
    /// Inicializar, ou nulo quando pode restaurar. Destino já ocupado
    /// bloqueia: o programa pode ter recriado o atalho depois da
    /// remoção, e sobrescrever apagaria o atalho novo em silêncio —
    /// o backup fica guardado para a pessoa decidir (C-14).</summary>
    internal static string? FolderRestoreBlockReason(
        bool backupExists, bool originalExists) =>
        !backupExists
            ? "Arquivo de backup não encontrado; nada foi restaurado."
            : originalExists
                ? "Já existe um atalho com esse nome na pasta Inicializar; " +
                  "nada foi restaurado e o backup continua guardado."
                : null;

    public static void Restore(StartupBackup b)
    {
        if (!IsRestorable(b))
            throw new InvalidOperationException(
                "Backup de inicialização fora do formato esperado; nada foi restaurado.");
        if (b.Kind == "Folder")
        {
            if (b.Backup == null || b.Original == null)
                throw new InvalidOperationException(
                    "Arquivo de backup não encontrado; nada foi restaurado.");
            if (FolderRestoreBlockReason(
                    File.Exists(b.Backup), File.Exists(b.Original)) is { } block)
                throw new InvalidOperationException(block);
            Directory.CreateDirectory(Path.GetDirectoryName(b.Original)!);
            File.Move(b.Backup, b.Original, overwrite: false);
            return;
        }
        using var baseKey = RegistryKey.OpenBaseKey(b.Machine ? RegistryHive.LocalMachine : RegistryHive.CurrentUser,
                                                b.Kind == "Run32" ? RegistryView.Registry32 : b.Machine ? RegistryView.Registry64 : RegistryView.Default);
        using var key = baseKey.CreateSubKey(RunPath);
        key.SetValue(b.Name, b.Command ?? "", RegistryValueKind.String);
    }

    // ----- utilidades -----

    /// <summary>Extrai o executável da linha de comando ("C:\x\a.exe" -min  →  C:\x\a.exe).</summary>
    public static string? ExeFromCommand(string? cmd)
    {
        if (string.IsNullOrWhiteSpace(cmd)) return null;
        cmd = Environment.ExpandEnvironmentVariables(cmd.Trim());
        if (cmd.Length == 0) return null;
        string path;
        if (cmd[0] == '"')
        {
            int end = cmd.IndexOf('"', 1);
            if (end <= 1) return null;
            path = cmd[1..end];
        }
        else
        {
            int exe = cmd.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
            int sp = cmd.IndexOf(' ', StringComparison.Ordinal);
            path = exe > 0 ? cmd[..(exe + 4)] : sp > 0 ? cmd[..sp] : cmd;
        }
        if (Path.IsPathRooted(path)) return path;
        // "rundll32.exe ..." e afins: procura no System32; se não achar, não dá para saber onde está
        string sys = Path.Combine(Environment.SystemDirectory, path);
        return File.Exists(sys) ? sys : null;
    }

    /// <summary>Uma única leitura de metadados por entrada: devolve o
    /// Detail (FileDescription · CompanyName, como sempre) e o
    /// FriendlyName juntos — nada de chamar GetVersionInfo duas vezes
    /// nem de fatiar o Detail (o Distinct funde descrição igual ao
    /// fabricante e " · " pode ocorrer dentro da descrição).</summary>
    private static (string Detail, string FriendlyName) DescribeEntry(string? exe, string rawName)
    {
        string? description = null, product = null, company = null;
        try
        {
            if (exe != null && File.Exists(exe))
            {
                var v = FileVersionInfo.GetVersionInfo(exe);
                description = v.FileDescription;
                product = v.ProductName;
                company = v.CompanyName;
            }
        }
        catch { /* metadado ilegível: Detail vazio e a régua cai nos degraus seguintes */ }
        string detail = string.Join(" · ", new[] { description, company }
            .Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s!.Trim()).Distinct());
        return (detail, FriendlyNameFor(description, product, exe, rawName));
    }

    /// <summary>Régua do nome amigável da Inicialização (§1.2.1 da spec
    /// executável), na ordem: 1) FileDescription; 2) ProductName (leitura
    /// nova NESTE fluxo — o ProductName de MainWindow.Driver.cs é do
    /// fluxo de Drivers e não é tocado); 3) nome do executável sem
    /// extensão, primeira letra maiúscula, só com exe conhecido;
    /// 4) nome cru do registro/arquivo. Nunca devolve vazio: sem nenhum
    /// degrau, cai no rótulo genérico.</summary>
    internal static string FriendlyNameFor(
        string? fileDescription, string? productName, string? exe, string? rawName)
    {
        if (!string.IsNullOrWhiteSpace(fileDescription)) return fileDescription.Trim();
        if (!string.IsNullOrWhiteSpace(productName)) return productName.Trim();
        if (!string.IsNullOrWhiteSpace(exe))
        {
            string exeName = Path.GetFileNameWithoutExtension(exe);
            if (!string.IsNullOrWhiteSpace(exeName)) return CapitalizeFirst(exeName);
        }
        if (!string.IsNullOrWhiteSpace(rawName)) return rawName.Trim();
        return "Programa de inicialização";
    }

    internal static string CapitalizeFirst(string text)
    {
        text = text.Trim();
        return text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text[1..];
    }

    private static string? ShortcutTarget(string lnk)
    {
        try
        {
            var type = Type.GetTypeFromProgID("WScript.Shell");
            if (type == null) return null;
            dynamic shell = Activator.CreateInstance(type)!;
            dynamic sc = shell.CreateShortcut(lnk);
            string target = sc.TargetPath;
            string args = sc.Arguments;
            if (string.IsNullOrEmpty(target)) return null;
            return string.IsNullOrEmpty(args) ? target : $"\"{target}\" {args}";
        }
        catch (Exception ex)
        {
            AppLog.WarnOnce("inicializacao",
                "Falha ao ler o destino de um atalho da inicialização.", ex);
            return null;
        }
    }
}

