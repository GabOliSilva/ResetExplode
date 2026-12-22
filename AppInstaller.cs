using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text;
using Microsoft.Win32;

namespace ResetExplode;

/// <summary>App do catálogo "Instalar apps" (pós-formatação), instalado pelo winget.</summary>
public sealed class InstallableApp : INotifyPropertyChanged
{
    public string Name { get; init; } = "";
    public string Description { get; init; } = "";
    public string WingetId { get; init; } = "";
    /// <summary>Começo do nome em "Aplicativos instalados" (Painel de Controle), para saber se já está instalado.</summary>
    public string DisplayPrefix { get; init; } = "";
    /// <summary>Pré-selecionado ao abrir a página. Padrão: não — quem escolhe é o usuário (MARCAR TODOS continua disponível).</summary>
    public bool PreSelect { get; init; }

    private bool _selected, _installed, _selectionLocked;
    private string _status = "";

    public bool Selected { get => _selected; set => Set(ref _selected, value); }
    public bool Installed
    {
        get => _installed;
        set { Set(ref _installed, value); OnChanged(nameof(CanSelect)); }
    }
    /// <summary>Seleção travada durante varredura/instalação: a fila
    /// já foi fechada e marcar/desmarcar no meio não valia nada,
    /// só confundia o que seria instalado.</summary>
    public bool SelectionLocked
    {
        get => _selectionLocked;
        set { Set(ref _selectionLocked, value); OnChanged(nameof(CanSelect)); }
    }
    public bool CanSelect => !Installed && !SelectionLocked;

    /// <summary>Monograma permanente do app (D-S14-1): iniciais e cor
    /// por hash do nome, pelas mesmas funções puras da Biblioteca —
    /// mesmo app, mesmo monograma, sempre; nunca logo de terceiro.</summary>
    public string Initials => LauncherPresentation.Initials(Name);
    public System.Windows.Media.Brush MonogramBrush => LauncherPresentation.MonogramBrush(Name);
    public string Status { get => _status; set => Set(ref _status, value); }

    public event PropertyChangedEventHandler? PropertyChanged;
    private void OnChanged([CallerMemberName] string? p = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(p));
    private void Set<T>(ref T field, T value, [CallerMemberName] string? p = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return;
        field = value;
        OnChanged(p);
    }
}

/// <summary>
/// Catálogo de apps essenciais e instalação silenciosa pelo winget (Gerenciador de Pacotes do Windows), que baixa
/// sempre a versão oficial mais recente do site do fabricante e confere o hash do instalador.
/// </summary>
public static class AppInstaller
{
    public static List<InstallableApp> Catalog() => new()
    {
        new() { Name = "Steam", Description = "Loja e biblioteca de jogos da Valve.", WingetId = "Valve.Steam", DisplayPrefix = "Steam" },
        new() { Name = "Google Chrome", Description = "Navegador do Google.", WingetId = "Google.Chrome", DisplayPrefix = "Google Chrome" },
        new() { Name = "Discord", Description = "Chat de voz e texto para jogar com os amigos.", WingetId = "Discord.Discord", DisplayPrefix = "Discord" },
        new() { Name = "Lightshot", Description = "Captura de tela rápida com a tecla Print Screen.", WingetId = "Skillbrains.Lightshot", DisplayPrefix = "Lightshot" },
        new() { Name = "7-Zip", Description = "Compactador gratuito (zip, rar, 7z). Abre e cria arquivos compactados.", WingetId = "7zip.7zip", DisplayPrefix = "7-Zip" },
        new() { Name = "WinRAR", Description = "Compactador clássico (pago após o teste). Escolha ele ou o 7-Zip.", WingetId = "RARLab.WinRAR", DisplayPrefix = "WinRAR", PreSelect = false },
        new() { Name = "VLC", Description = "Player de vídeo e música que abre qualquer formato.", WingetId = "VideoLAN.VLC", DisplayPrefix = "VLC media player" },
    };

    public static string WingetPath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\WindowsApps\winget.exe");

    public static bool WingetAvailable => File.Exists(WingetPath);

    /// <summary>Teto de subchaves Uninstall examinadas por fonte (o
    /// normal é centenas; HKCU é gravável sem administrador).</summary>
    internal const int MaxInstalledScan = 5_000;

    /// <summary>Primeiros <paramref name="max"/> itens da fonte,
    /// parando de enumerar ao detectar o excedente. Teto
    /// zero/negativo não examina nada.</summary>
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

    /// <summary>Acima disto a fonte do registro nem é materializada:
    /// GetSubKeyNames/GetValueNames alocam o array inteiro antes de
    /// qualquer teto, então milhões de entradas plantadas (HKCU é
    /// gravável) prendiam memória/tempo apesar do TakeCapped.</summary>
    internal const int MaxRegistryMaterialize = 50_000;

    /// <summary>Regra pura: contagem absurda recusa a fonte sem enumerar.</summary>
    internal static bool RefuseRegistryScan(int count) =>
        count < 0 || count > MaxRegistryMaterialize;

    /// <summary>Subchaves com teto real: confere SubKeyCount antes de
    /// materializar; fonte absurda volta vazia e truncada (honesto).</summary>
    internal static List<string> SubKeyNamesCapped(
        RegistryKey key, int max, out bool truncated)
    {
        if (RefuseRegistryScan(key.SubKeyCount))
        {
            truncated = true;
            return new List<string>();
        }
        return TakeCapped(key.GetSubKeyNames(), max, out truncated);
    }

    /// <summary>Valores com teto real, mesmo desenho das subchaves.</summary>
    internal static List<string> ValueNamesCapped(
        RegistryKey key, int max, out bool truncated)
    {
        if (RefuseRegistryScan(key.ValueCount))
        {
            truncated = true;
            return new List<string>();
        }
        return TakeCapped(key.GetValueNames(), max, out truncated);
    }

    /// <summary>Nomes em "Aplicativos instalados" (máquina 64/32 bits e usuário atual).</summary>
    public static HashSet<string> InstalledNames()
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        const string path = @"Software\Microsoft\Windows\CurrentVersion\Uninstall";
        foreach (var (hive, view) in new[] { (RegistryHive.LocalMachine, RegistryView.Registry64), (RegistryHive.LocalMachine, RegistryView.Registry32),
                                             (RegistryHive.CurrentUser, RegistryView.Default) })
        {
            try
            {
                using var baseKey = RegistryKey.OpenBaseKey(hive, view);
                using var root = baseKey.OpenSubKey(path);
                if (root == null) continue;
                var subs = SubKeyNamesCapped(root,
                    MaxInstalledScan, out bool truncated);
                if (truncated)
                    AppLog.WarnOnce("apps",
                        $"Aplicativos instalados com entradas demais numa fonte: só as primeiras {MaxInstalledScan} foram examinadas.");
                foreach (var sub in subs)
                {
                    using var k = root.OpenSubKey(sub);
                    if (k?.GetValue("DisplayName") is string n && StoredInstalledName(n) is { } stored) names.Add(stored);
                }
            }
            catch (Exception ex) { AppLog.Warn("apps", "Falha ao ler aplicativos instalados de uma fonte do registro.", ex); }
        }
        return names;
    }

    /// <summary>Nome instalado guardado com teto: a chave do
    /// usuário é gravável sem administrador e só o prefixo importa
    /// para casar com o catálogo — nome gigante não aloca à toa.</summary>
    internal static string? StoredInstalledName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return null;
        string trimmed = name.Trim();
        return trimmed.Length <= 512 ? trimmed : trimmed[..512];
    }

    public static void RefreshInstalled(IEnumerable<InstallableApp> apps) =>
        ApplyInstalled(apps, InstalledNames());

    /// <summary>Regra pura: marca instalado pelo prefixo do nome e desmarca a seleção.</summary>
    internal static void ApplyInstalled(IEnumerable<InstallableApp> apps, IEnumerable<string> installedNames)
    {
        var names = installedNames.ToList();
        foreach (var a in apps)
        {
            a.Installed = IsInstalled(names, a.DisplayPrefix);
            if (a.Installed) a.Selected = false;
        }
    }

    /// <summary>
    /// Instalado pelo prefixo do nome com fronteira de palavra: o
    /// caractere seguinte não pode ser letra/dígito, senão outro
    /// programa marca este como instalado ("SteamTools" marcava o
    /// Steam e ele nem podia ser selecionado). Versão/variante após
    /// espaço ou pontuação continua contando ("7-Zip 24.09").
    /// </summary>
    internal static bool IsInstalled(IEnumerable<string> installedNames, string? displayPrefix) =>
        !string.IsNullOrEmpty(displayPrefix)
        && installedNames.Any(n => n != null
            && n.StartsWith(displayPrefix, StringComparison.OrdinalIgnoreCase)
            && (n.Length == displayPrefix.Length
                || !char.IsLetterOrDigit(n[displayPrefix.Length])));

    /// <summary>Instala um app em silêncio. Retorna (ok, mensagem curta).</summary>
    public static async Task<(bool Ok, string Message)> InstallAsync(InstallableApp app, CancellationToken ct, bool upgrade = false)
    {
        // winget mora em pasta gravável pelo usuário (WindowsApps):
        // executá-lo de instância elevada transformaria um winget.exe
        // plantado em código administrador. Instalar app é tarefa
        // sem elevação; o instalador pede UAC sozinho se precisar.
        if (Privilege.IsElevated)
            return (false, "Abra o RESET EXPLODE sem administrador para instalar aplicativos.");
        ExternalProcessResult result = await ExternalProcess.RunAsync(
            WingetPath, WingetArgs(app.WingetId, upgrade),
            TimeSpan.FromMinutes(30), maxOutputChars: 500_000, ct: ct);
        if (result.TimedOut)
            return (false, ExternalProcess.TimeoutText("O winget", result.KillConfirmed));
        var interpreted = InterpretExitCode(result.ExitCode, result.Output + result.Error);
        if (!interpreted.Ok)
            // O detalhe técnico (código e última linha da saída, que pode
            // vir em inglês) fica só no log local; a tela mostra a frase
            // genérica em português de InterpretExitCode.
            AppLog.Warn("apps",
                $"winget encerrou com código 0x{result.ExitCode:X8}: {LastLine(result.Output + result.Error)}");
        return interpreted;
    }

    /// <summary>Argumentos do winget para instalar/atualizar em silêncio.</summary>
    internal static string WingetArgs(string wingetId, bool upgrade) =>
        $"{(upgrade ? "upgrade" : "install")} --id {wingetId} -e --source winget --silent --accept-package-agreements --accept-source-agreements --disable-interactivity";

    /// <summary>Traduz o código de saída do winget em resultado para o usuário: código desconhecido vira frase genérica em português, sem código hexadecimal nem linha crua da saída (o detalhe vai só para o log).</summary>
    internal static (bool Ok, string Message) InterpretExitCode(int exitCode, string? output) => exitCode switch
    {
        0 => (true, "Instalado."),
        unchecked((int)0x8A15002B) or unchecked((int)0x8A150061) => (true, "Já estava instalado."),
        unchecked((int)0x8A150014) => (false, "Pacote não encontrado no winget."),
        unchecked((int)0x8A150008) => (false, "Falha no download: confira a internet e tente de novo."),
        _ => (false, "Não foi possível instalar. Confira a internet e tente de novo."),
    };

    /// <summary>Última linha útil da saída do winget (sem as barras de progresso).</summary>
    internal static string LastLine(string output)
    {
        string line = output.Split('\n', '\r').Select(l => l.Trim())
              .LastOrDefault(l => l.Length > 3 && !l.All(c => "-\\|/█▒ ".Contains(c, StringComparison.Ordinal)) && !l.Contains("KB /", StringComparison.Ordinal) && !l.Contains("MB /", StringComparison.Ordinal)) ?? "";
        return line.Length == 0 ? "" : UserErrorText.Sanitize(line);
    }
}


