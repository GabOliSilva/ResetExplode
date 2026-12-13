using System.Diagnostics;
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
    public bool IsSteam => Store == "Steam";
}

/// <summary>Procura jogos instalados: Steam, Epic Games, GOG, Ubisoft Connect e os adicionados manualmente. Só lê arquivos e registro.</summary>
public static class GameLibrary
{
    public static List<LibGame> Scan(IEnumerable<CustomGame> custom)
    {
        var all = new List<LibGame>();
        try { all.AddRange(Steam()); } catch (Exception ex) { AppLog.Warn("jogos", "Falha ao ler a biblioteca Steam.", ex); }
        try { all.AddRange(Epic()); } catch (Exception ex) { AppLog.Warn("jogos", "Falha ao ler a biblioteca Epic.", ex); }
        try { all.AddRange(Gog()); } catch (Exception ex) { AppLog.Warn("jogos", "Falha ao ler a biblioteca Gog.", ex); }
        try { all.AddRange(Ubisoft()); } catch (Exception ex) { AppLog.Warn("jogos", "Falha ao ler a biblioteca Ubisoft.", ex); }
        foreach (var c in custom)
        {
            if (!File.Exists(c.Exe)) continue;
            all.Add(new LibGame
            {
                Store = "Manual", Id = c.Exe, Name = string.IsNullOrWhiteSpace(c.Name) ? Path.GetFileNameWithoutExtension(c.Exe) : c.Name,
                InstallDir = Path.GetDirectoryName(c.Exe) ?? "", ExePath = c.Exe, Args = c.Args,
            });
        }
        return SortByName(all);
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
            foreach (var acf in Directory.EnumerateFiles(apps, "appmanifest_*.acf"))
            {
                LibGame? g = null;
                try
                {
                    var st = Vdf.Parse(File.ReadAllText(acf)).Child("AppState");
                    if (st == null) continue;
                    string? id = st.Get("appid"), name = st.Get("name"), dir = st.Get("installdir");
                    if (id == null || name == null || dir == null) continue;
                    if (!IsFullyInstalled(st.Get("StateFlags"))) continue;
                    if (IsSteamTool(id, name)) continue;
                    string full = Path.Combine(apps, "common", dir);
                    if (!Directory.Exists(full)) continue;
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
        foreach (var f in Directory.EnumerateFiles(dir, "*.item"))
        {
            LibGame? g = null;
            try
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(f));
                var r = doc.RootElement;
                string? S(string k) => r.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
                string? name = S("DisplayName"), loc = S("InstallLocation"), app = S("AppName"), ns = S("CatalogNamespace"), cat = S("CatalogItemId"), exe = S("LaunchExecutable");
                if (name == null || loc == null || app == null || !Directory.Exists(loc)) continue;
                string? exePath = !string.IsNullOrEmpty(exe) ? Path.Combine(loc, exe) : null;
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
        foreach (var sub in root.GetSubKeyNames())
        {
            LibGame? g = null;
            try
            {
                using var k = root.OpenSubKey(sub);
                string? name = k?.GetValue("gameName") as string, path = k?.GetValue("path") as string, exe = k?.GetValue("exe") as string;
                if (name == null || path == null || !Directory.Exists(path)) continue;
                g = new LibGame
                {
                    Store = "GOG", Id = sub, Name = name, InstallDir = path,
                    ExePath = exe != null && File.Exists(exe) ? exe : null,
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
        foreach (var sub in root.GetSubKeyNames())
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

    /// <summary>StateFlags da Steam: bit 4 = instalado por completo. Ausente/ilegível não exclui.</summary>
    internal static bool IsFullyInstalled(string? stateFlags) =>
        !long.TryParse(stateFlags, out long flags) || (flags & 4) != 0;

    /// <summary>Ferramentas/runtimes da Steam que não são jogos.</summary>
    internal static bool IsSteamTool(string? id, string? name) =>
        id == "228980"
        || (name?.StartsWith("Steamworks Common", StringComparison.OrdinalIgnoreCase) ?? false)
        || (name?.StartsWith("Proton", StringComparison.OrdinalIgnoreCase) ?? false)
        || (name?.StartsWith("Steam Linux Runtime", StringComparison.OrdinalIgnoreCase) ?? false);

    /// <summary>URI de lançamento da Epic; sem namespace/catálogo/app não há URI.</summary>
    internal static string? EpicLaunchUri(string? ns, string? catalogItemId, string? app) =>
        string.IsNullOrEmpty(ns) || string.IsNullOrEmpty(catalogItemId) || string.IsNullOrEmpty(app)
            ? null
            : $"com.epicgames.launcher://apps/{ns}%3A{catalogItemId}%3A{app}?action=launch&silent=true";

    internal static string UbisoftLaunchUri(string id) => $"uplay://launch/{id}/0";

    /// <summary>Normaliza pasta vinda do registro (barras e barra final).</summary>
    internal static string? NormalizeInstallDir(string? dir) => dir?.Replace('/', '\\').TrimEnd('\\');
}

/// <summary>Informações da instalação da Steam e edição das "Opções de inicialização" (localconfig.vdf).</summary>
public static class SteamInfo
{
    public static string? SteamPath()
    {
        try
        {
            string? p = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam")?.GetValue("SteamPath") as string;
            p ??= Registry.LocalMachine.OpenSubKey(@"SOFTWARE\WOW6432Node\Valve\Steam")?.GetValue("InstallPath") as string;
            if (p != null) p = Path.GetFullPath(p.Replace('/', '\\'));
            if (p != null && Directory.Exists(p)) return p;
        }
        catch (Exception ex) { AppLog.WarnOnce("jogos", "Falha ao ler o caminho da Steam no registro.", ex); }
        string def = @"C:\Program Files (x86)\Steam";
        return Directory.Exists(def) ? def : null;
    }

    public static List<string> LibraryFolders(string steam)
    {
        var list = new List<string> { steam };
        try
        {
            string f = Path.Combine(steam, "steamapps", "libraryfolders.vdf");
            if (File.Exists(f))
            {
                var root = Vdf.Parse(File.ReadAllText(f)).Child("libraryfolders");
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

    public static bool IsRunning => Process.GetProcessesByName("steam").Length > 0;

    /// <summary>localconfig.vdf mais recente (a conta que usou a Steam por último).</summary>
    private static string? LocalConfig()
    {
        string? steam = SteamPath();
        if (steam == null) return null;
        string ud = Path.Combine(steam, "userdata");
        if (!Directory.Exists(ud)) return null;
        return Directory.GetDirectories(ud).Select(d => Path.Combine(d, "config", "localconfig.vdf")).Where(File.Exists)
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
            return AppsNode(Vdf.Parse(File.ReadAllText(f)), false)?.Child(appId)?.Get("LaunchOptions");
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
            var root = Vdf.Parse(File.ReadAllText(f));
            var apps = AppsNode(root, true)!;
            var app = apps.GetOrAddChild(appId);
            if (string.IsNullOrWhiteSpace(options)) app.Remove("LaunchOptions"); else app.Set("LaunchOptions", options.Trim());
            File.Copy(f, f + ".resetexplode.bak", true); // cópia de segurança do arquivo original
            File.WriteAllText(f, Vdf.Serialize(root), new System.Text.UTF8Encoding(false));
            return null;
        }
        catch (Exception ex) { return "Não consegui gravar: " + ex.Message; }
    }

    /// <summary>Pede à Steam para fechar (steam.exe -shutdown) e espera até 25 s.</summary>
    public static async Task<bool> ShutdownAsync()
    {
        string? steam = SteamPath();
        if (steam == null) return false;
        try { Process.Start(new ProcessStartInfo(Path.Combine(steam, "steam.exe"), "-shutdown") { UseShellExecute = true }); }
        catch (Exception ex) { AppLog.Warn("jogos", "Falha ao pedir o fechamento da Steam.", ex); }
        for (int i = 0; i < 50 && IsRunning; i++) await Task.Delay(500);
        return !IsRunning;
    }
}

