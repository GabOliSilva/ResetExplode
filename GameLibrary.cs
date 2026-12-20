using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text.Json;
using Microsoft.Win32;

namespace ResetExplode;

/// <summary>Jogo instalado (de qualquer loja) ou adicionado à mão.</summary>
public sealed class LibGame
{
    public string Store { get; init; } = "";
    public string Id { get; init; } = "";
    public string Name { get; init; } = "";
    public string InstallDir { get; init; } = "";
    public string? ExePath { get; set; }
    public string? LaunchUri { get; init; }
    public string Args { get; init; } = "";
    public string Key => Store + ":" + Id;
    public string Subtitle => Store;
    /// <summary>Iniciais do monograma do item da lista (regra pura em LauncherPresentation).</summary>
    public string Initials => LauncherPresentation.Initials(Name);
    /// <summary>Degradê do monograma: FNV-1a do nome — mesmo jogo, mesma cor, sempre.</summary>
    public System.Windows.Media.Brush MonogramBrush => LauncherPresentation.MonogramBrush(Name);
    public bool IsSteam => Store == "Steam";
}

/// <summary>Procura jogos instalados: Steam, Epic Games, GOG, Ubisoft Connect e os adicionados manualmente. Só lê arquivos e registro.</summary>
public static class GameLibrary
{
    /// <summary>Teto de manifestos/subchaves examinados por loja numa
    /// varredura: as pastas de manifestos são graváveis pelo usuário e
    /// dezenas de milhares de arquivos plantados prenderiam a página
    /// lendo um a um (cada leitura já tem teto de tamanho).</summary>
    internal const int MaxManifestScan = 10_000;


    /// <summary>Primeiros <paramref name="max"/> itens da fonte, parando
    /// de enumerar ao detectar o excedente (nunca materializa a fonte
    /// inteira). Teto zero/negativo não examina nada.</summary>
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

    private static List<string> RegistrySubKeysCapped(Microsoft.Win32.RegistryKey root, string store)
    {
        var list = AppInstaller.SubKeyNamesCapped(root, MaxManifestScan, out bool truncated);
        if (truncated)
            AppLog.WarnOnce("jogos",
                $"Biblioteca {store} com entradas demais no registro: só as primeiras {MaxManifestScan} foram examinadas.");
        return list;
    }

    private static List<string> ManifestsCapped(IEnumerable<string> source, string store)
    {
        var list = TakeCapped(source, MaxManifestScan, out bool truncated);
        if (truncated)
            AppLog.WarnOnce("jogos",
                $"Biblioteca {store} com manifestos demais: só os primeiros {MaxManifestScan} foram examinados.");
        return list;
    }

    public static List<LibGame> Scan(IEnumerable<CustomGame> custom)
    {
        var all = new List<LibGame>();
        try { all.AddRange(Steam()); } catch (Exception ex) { AppLog.Warn("jogos", "Falha ao ler a biblioteca Steam.", ex); }
        try { all.AddRange(Epic()); } catch (Exception ex) { AppLog.Warn("jogos", "Falha ao ler a biblioteca Epic.", ex); }
        try { all.AddRange(Gog()); } catch (Exception ex) { AppLog.Warn("jogos", "Falha ao ler a biblioteca Gog.", ex); }
        try { all.AddRange(Ubisoft()); } catch (Exception ex) { AppLog.Warn("jogos", "Falha ao ler a biblioteca Ubisoft.", ex); }
        foreach (var c in custom ?? Enumerable.Empty<CustomGame>())
        {
            if (!File.Exists(c.Exe)) continue;
            all.Add(new LibGame
            {
                Store = "Manual", Id = c.Exe, Name = string.IsNullOrWhiteSpace(c.Name) ? Path.GetFileNameWithoutExtension(c.Exe) : c.Name,
                InstallDir = Path.GetDirectoryName(c.Exe) ?? "", ExePath = c.Exe, Args = c.Args,
            });
        }
        return SortByName(Deduplicate(all));
    }

    // ---------------- Steam ----------------

    private static IEnumerable<LibGame> Steam()
    {
        string? steam = SteamInfo.SteamPath();
        if (steam == null) yield break;
        foreach (var lib in SteamInfo.LibraryFolders(steam))
        {
            string apps = Path.Combine(lib, "steamapps");
            if (!Directory.Exists(apps)) continue;
            foreach (var acf in ManifestsCapped(Directory.EnumerateFiles(apps, "appmanifest_*.acf"), "Steam"))
            {
                LibGame? g = null;
                try
                {
                    var st = Vdf.Parse(LocalFiles.ReadTextCapped(acf, 1_000_000)).Child("AppState");
                    if (st == null) continue;
                    string? id = st.Get("appid"), name = st.Get("name"), dir = st.Get("installdir");
                    if (id == null || name == null || dir == null) continue;
                    if (!IsSteamAppId(id)) continue;
                    if (!IsFullyInstalled(st.Get("StateFlags"))) continue;
                    if (IsSteamTool(id, name)) continue;
                    string common = Path.Combine(apps, "common");
                    string full = Path.Combine(common, dir);
                    // installdir com "..\" não escapa da pasta de jogos.
                    if (!IsUnderDirectory(common, full) || !Directory.Exists(full)) continue;
                    g = new LibGame { Store = "Steam", Id = id, Name = name, InstallDir = full };
                }
                catch (Exception ex) { AppLog.WarnOnce("jogos", "Um jogo da biblioteca Steam foi ignorado por erro de leitura.", ex); }
                if (g != null) yield return g;
            }
        }
    }

    // ---------------- Epic ----------------

    private static IEnumerable<LibGame> Epic()
    {
        string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Epic", "EpicGamesLauncher", "Data", "Manifests");
        if (!Directory.Exists(dir)) yield break;
        foreach (var f in ManifestsCapped(Directory.EnumerateFiles(dir, "*.item"), "Epic Games"))
        {
            LibGame? g = null;
            try
            {
                using var doc = JsonDocument.Parse(LocalFiles.ReadTextCapped(f, 1_000_000));
                var r = doc.RootElement;
                string? S(string k) => r.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
                string? name = S("DisplayName"), loc = S("InstallLocation"), app = S("AppName"), ns = S("CatalogNamespace"), cat = S("CatalogItemId"), exe = S("LaunchExecutable");
                if (name == null || loc == null || app == null || !Directory.Exists(loc)) continue;
                string? exePath = !string.IsNullOrEmpty(exe) ? Path.Combine(loc, exe) : null;
                if (exePath != null && !IsUnderDirectory(loc, exePath)) exePath = null;
                g = new LibGame
                {
                    Store = "Epic Games", Id = app, Name = name, InstallDir = loc,
                    ExePath = exePath != null && File.Exists(exePath) ? exePath : null,
                    LaunchUri = EpicLaunchUri(ns, cat, app),
                };
            }
            catch (Exception ex) { AppLog.WarnOnce("jogos", "Um jogo da biblioteca Epic Games foi ignorado por erro de leitura.", ex); }
            if (g != null) yield return g;
        }
    }

    // ---------------- GOG ----------------

    private static IEnumerable<LibGame> Gog()
    {
        using var root = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\WOW6432Node\GOG.com\Games");
        if (root == null) yield break;
        foreach (var sub in RegistrySubKeysCapped(root, "registro"))
        {
            LibGame? g = null;
            try
            {
                using var k = root.OpenSubKey(sub);
                string? name = k?.GetValue("gameName") as string, path = k?.GetValue("path") as string, exe = k?.GetValue("exe") as string;
                if (name == null || path == null || !Directory.Exists(path)) continue;
                // Igual à Epic: exe do registro só vale dentro da pasta
                // do jogo e sendo .exe; fora disso, FindMainExe assume.
                string? exePath = exe != null
                    && exe.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
                    && IsUnderDirectory(path, exe) && File.Exists(exe) ? exe : null;
                g = new LibGame
                {
                    Store = "GOG", Id = sub, Name = name, InstallDir = path,
                    ExePath = exePath,
                    Args = k?.GetValue("launchParam") as string ?? "",
                };
            }
            catch (Exception ex) { AppLog.WarnOnce("jogos", "Um jogo da biblioteca GOG foi ignorado por erro de leitura.", ex); }
            if (g != null) yield return g;
        }
    }

    // ---------------- Ubisoft Connect ----------------

    private static IEnumerable<LibGame> Ubisoft()
    {
        using var root = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\WOW6432Node\Ubisoft\Launcher\Installs");
        if (root == null) yield break;
        foreach (var sub in RegistrySubKeysCapped(root, "registro"))
        {
            LibGame? g = null;
            try
            {
                using var k = root.OpenSubKey(sub);
                string? dir = NormalizeInstallDir(k?.GetValue("InstallDir") as string);
                if (dir == null || !Directory.Exists(dir)) continue;
                g = new LibGame { Store = "Ubisoft Connect", Id = sub, Name = Path.GetFileName(dir), InstallDir = dir, LaunchUri = UbisoftLaunchUri(sub) };
            }
            catch (Exception ex) { AppLog.WarnOnce("jogos", "Um jogo da biblioteca Ubisoft Connect foi ignorado por erro de leitura.", ex); }
            if (g != null) yield return g;
        }
    }

    // ---------------- Regras puras (testáveis sem lojas instaladas) ----------------

    /// <summary>Ordena por nome ignorando maiúsculas, como a biblioteca exibe.</summary>
    internal static List<LibGame> SortByName(IEnumerable<LibGame> games) =>
        games.OrderBy(g => g.Name, StringComparer.CurrentCultureIgnoreCase).ToList();

    /// <summary>Mesmo jogo em duas bibliotecas (ou duplicado manual) aparece
    /// uma vez só: a primeira ocorrência vence.</summary>
    internal static List<LibGame> Deduplicate(IEnumerable<LibGame> games)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        return games.Where(g => g != null && seen.Add(g.Key)).ToList();
    }

    /// <summary>Filho está dentro do pai (sem escapar via ".." nem prefixo
    /// de nome parecido, ex.: Jogos2 não está em Jogos).</summary>
    internal static bool IsUnderDirectory(string parent, string child)
    {
        string p = Path.GetFullPath(parent).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        string c = Path.GetFullPath(child);
        return c.StartsWith(p + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>StateFlags da Steam: bit 4 = instalado por completo. Ausente/ilegível não exclui.</summary>
    internal static bool IsFullyInstalled(string? stateFlags) =>
        !long.TryParse(stateFlags, NumberStyles.Integer, CultureInfo.InvariantCulture, out long flags) || (flags & 4) != 0;

    /// <summary>
    /// AppID da Steam é só dígitos (1 a 10). Manifesto .acf corrompido ou
    /// plantado com separadores não vira URI steam:// com parâmetros
    /// injetados nem chave de perfil estranha.
    /// </summary>
    internal static bool IsSteamAppId(string? id) =>
        id is { Length: >= 1 and <= 10 } && id.All(char.IsAsciiDigit);

    /// <summary>URI de lançamento da Steam; appid fora do formato não tem URI.</summary>
    internal static string? SteamLaunchUri(string? id) =>
        IsSteamAppId(id) ? $"steam://rungameid/{id}" : null;

    /// <summary>Ferramentas/runtimes da Steam que não são jogos.
    /// Prefixo só conta com fronteira (fim ou caractere que não é
    /// letra/dígito): os runtimes reais são "Proton 9.0", "Steam
    /// Linux Runtime 3.0" etc., e jogo chamado "Protonaut" não pode
    /// sumir da biblioteca por começar com "Proton".</summary>
    internal static bool IsSteamTool(string? id, string? name) =>
        id == "228980"
        || StartsWithWord(name, "Steamworks Common")
        || StartsWithWord(name, "Proton")
        || StartsWithWord(name, "Steam Linux Runtime");

    private static bool StartsWithWord(string? name, string prefix) =>
        name != null
        && name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
        && (name.Length == prefix.Length
            || !char.IsLetterOrDigit(name[prefix.Length]));

    /// <summary>URI de lançamento da Epic; sem namespace/catálogo/app não há URI.</summary>
    internal static string? EpicLaunchUri(string? ns, string? catalogItemId, string? app) =>
        string.IsNullOrEmpty(ns) || string.IsNullOrEmpty(catalogItemId) || string.IsNullOrEmpty(app)
            ? null
            : $"com.epicgames.launcher://apps/{Uri.EscapeDataString(ns)}%3A{Uri.EscapeDataString(catalogItemId)}%3A{Uri.EscapeDataString(app)}?action=launch&silent=true";

    internal static string UbisoftLaunchUri(string? id) =>
        $"uplay://launch/{Uri.EscapeDataString(id ?? "")}/0";

    /// <summary>Normaliza pasta vinda do registro (barras e barra final).
    /// Raiz de unidade ("C:\\") não vira "C:" relativo; vazio vira null.</summary>
    internal static string? NormalizeInstallDir(string? dir)
    {
        if (string.IsNullOrWhiteSpace(dir)) return null;
        string normalized = dir.Trim().Replace('/', '\\').TrimEnd('\\');
        if (normalized.Length == 2 && normalized[1] == ':') normalized += "\\";
        return normalized.Length == 0 ? null : normalized;
    }
}

/// <summary>Informações da instalação da Steam e edição das "Opções de inicialização" (localconfig.vdf).</summary>
public static class SteamInfo
{

    /// <summary>Teto de contas examinadas na userdata da Steam ao
    /// procurar o localconfig mais recente: a pasta é gravável pelo
    /// usuário e dezenas de milhares de subpastas plantadas
    /// prenderiam a leitura, uma stat por conta.</summary>
    internal const int MaxUserdataScan = 1_000;
    public static string? SteamPath()
    {
        try
        {
            string? p;
            using (var steamKey = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam"))
                p = steamKey?.GetValue("SteamPath") as string;
            if (p == null)
                using (var steamKey = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\WOW6432Node\Valve\Steam"))
                    p = steamKey?.GetValue("InstallPath") as string;
            p = ConfinedSteamPath(p);
            if (p != null && Directory.Exists(p)) return p;
        }
        catch (Exception ex) { AppLog.WarnOnce("jogos", "Falha ao ler o caminho da Steam no registro.", ex); }
        string def = @"C:\Program Files (x86)\Steam";
        return Directory.Exists(def) ? def : null;
    }

    /// <summary>
    /// SteamPath vem do registro do usuário (gravável sem
    /// administrador) e vira execução (steam.exe -shutdown) e escrita
    /// (localconfig.vdf): só pasta local e absoluta vale. UNC ou
    /// caminho relativo resolvido contra a pasta atual é recusado e
    /// a pasta padrão assume.
    /// </summary>
    internal static string? ConfinedSteamPath(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        string p = raw.Trim().Replace('/', '\\');
        if (p.StartsWith(@"\\", StringComparison.Ordinal)) return null;
        if (!Path.IsPathFullyQualified(p)) return null;
        if (p.Contains('"', StringComparison.Ordinal)
            || p.Any(char.IsControl)) return null;
        string full = Path.GetFullPath(p);
        return full.StartsWith(@"\\", StringComparison.Ordinal)
            ? null : full;
    }

    public static List<string> LibraryFolders(string steam)
    {
        var list = new List<string> { steam };
        try
        {
            string f = Path.Combine(steam, "steamapps", "libraryfolders.vdf");
            if (File.Exists(f))
            {
                var root = Vdf.Parse(LocalFiles.ReadTextCapped(f, 2_000_000)).Child("libraryfolders");
                if (root != null)
                    foreach (var (_, c) in root.Children)
                    {
                        string? p = c.Get("path");
                        if (p != null && Directory.Exists(p.Replace('/', '\\')) && !list.Contains(p, StringComparer.OrdinalIgnoreCase)) list.Add(p.Replace('/', '\\'));
                    }
            }
        }
        catch (Exception ex) { AppLog.WarnOnce("jogos", "Falha ao ler as pastas de biblioteca da Steam.", ex); }
        return list;
    }

    public static bool IsRunning
    {
        get
        {
            // Cada Process segura handle até o GC; chamado em laço no
            // fechamento da Steam, descartar todos (padrão MakerDrivers).
            Process[] processes = Process.GetProcessesByName("steam");
            try { return processes.Length > 0; }
            finally { foreach (Process p in processes) p.Dispose(); }
        }
    }

    /// <summary>localconfig.vdf mais recente (a conta que usou a Steam por último).</summary>
    private static string? LocalConfig()
    {
        string? steam = SteamPath();
        if (steam == null) return null;
        string ud = Path.Combine(steam, "userdata");
        if (!Directory.Exists(ud)) return null;
        var accounts = GameLibrary.TakeCapped(
            Directory.EnumerateDirectories(ud), MaxUserdataScan,
            out bool truncated);
        if (truncated)
            AppLog.WarnOnce("jogos",
                $"Userdata da Steam com contas demais: só as primeiras {MaxUserdataScan} foram examinadas.");
        return accounts.Select(d => Path.Combine(d, "config", "localconfig.vdf")).Where(File.Exists)
            .OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault();
    }

    private static VdfNode? AppsNode(VdfNode root, bool create)
    {
        VdfNode? n = root.Child("UserLocalConfigStore");
        foreach (var key in new[] { "Software", "Valve", "Steam", "apps" })
        {
            if (n == null) return null;
            n = create ? n.GetOrAddChild(key) : n.Child(key);
        }
        return n;
    }

    public static string? GetLaunchOptions(string appId)
    {
        try
        {
            string? f = LocalConfig();
            if (f == null) return null;
            return AppsNode(Vdf.Parse(LocalFiles.ReadTextCapped(f, 10_000_000)), false)?.Child(appId)?.Get("LaunchOptions");
        }
        catch (Exception ex)
        {
            AppLog.WarnOnce("jogos", "Falha ao ler as opções de inicialização da Steam.", ex);
            return null;
        }
    }

    /// <summary>Grava as opções de inicialização do jogo. A Steam precisa estar fechada (senão ela sobrescreve ao sair). Devolve null se deu certo, ou o erro.</summary>
    public static string? SetLaunchOptions(string appId, string options)
    {
        if (IsRunning) return "A Steam está aberta. Feche-a para gravar as opções (ela sobrescreve o arquivo ao sair).";
        string? f = LocalConfig();
        if (f == null) return "Não achei o localconfig.vdf da Steam (entre na Steam ao menos uma vez neste PC).";
        try
        {
            var root = Vdf.Parse(LocalFiles.ReadTextCapped(f, 10_000_000), out bool lossy);
            if (lossy)
                return "O localconfig.vdf é grande ou profundo demais para reescrever sem perda; nada foi alterado.";
            var apps = AppsNode(root, true)!;
            var app = apps.GetOrAddChild(appId);
            if (string.IsNullOrWhiteSpace(options)) app.Remove("LaunchOptions"); else app.Set("LaunchOptions", options.Trim());
            string backup = f + ".resetexplode.bak";
            if (!File.Exists(backup))
                File.Copy(f, backup, overwrite: false); // preserva o original da primeira gravação
            string temp = f + ".tmp-" + Guid.NewGuid().ToString("N");
            try
            {
                using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    byte[] bytes = new System.Text.UTF8Encoding(false).GetBytes(Vdf.Serialize(root));
                    stream.Write(bytes, 0, bytes.Length);
                    stream.Flush(flushToDisk: true);
                }
                if (IsRunning)
                    return "A Steam abriu durante a gravação. Feche-a e tente de novo; nada foi alterado.";
                File.Move(temp, f, overwrite: true);
            }
            finally { AtomicFile.TryDeleteTemp(temp, "jogos"); }
            return null;
        }
        catch (Exception ex) { return "Não consegui gravar: " + UserErrorText.From(ex); }
    }

    /// <summary>Pede à Steam para fechar (steam.exe -shutdown) e espera até 25 s.</summary>
    public static async Task<bool> ShutdownAsync(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        string? steam = SteamPath();
        if (steam == null) return false;
        string steamExe = Path.Combine(steam, "steam.exe");
        if (!GameLauncher.IsLaunchableExe(steamExe)) return false;
        try { Process.Start(new ProcessStartInfo(steamExe, "-shutdown") { UseShellExecute = true })?.Dispose(); }
        catch (Exception ex) { AppLog.Warn("jogos", "Falha ao pedir o fechamento da Steam.", ex); }
        for (int i = 0; i < 50 && IsRunning; i++) await Task.Delay(500, ct);
        return !IsRunning;
    }
}

