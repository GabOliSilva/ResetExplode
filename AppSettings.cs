using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace ResetExplode;

public sealed record BenchRun(DateTime Date, double? Multi, double? Single, bool Sustained, string Cpu);

/// <summary>Resultado dos benchmarks de jogo (Test = "gpu", "sim" ou "mem"). Score é usado para a barra do histórico.</summary>
public sealed record BenchRecord(DateTime Date, string Test, double Score, string Summary);

/// <summary>Programa extra que abre antes do jogo (ex.: ferramenta de comando/monitoramento) e pode fechar junto com ele.</summary>
public sealed class HelperProgram
{
    public string Path { get; set; } = "";
    public string Args { get; set; } = "";
    public bool CloseWithGame { get; set; } = true;
    public string Display => System.IO.Path.GetFileName(Path) + (string.IsNullOrWhiteSpace(Args) ? "" : " " + Args);
}

/// <summary>Perfil de um jogo na aba RESET JOGOS: desempenho, argumentos de gráficos e programas auxiliares.</summary>
public sealed class GameProfile
{
    public string Priority { get; set; } = "normal";   // normal | above | high
    public bool HighPerfPlan { get; set; }
    public bool GpuHigh { get; set; }
    public bool DisableFso { get; set; }
    public string? ExePath { get; set; }
    public string WinMode { get; set; } = "default";   // default | full | borderless | window
    public string Res { get; set; } = "default";       // default | 1280x720 | 1920x1080 | 2560x1440 | 3840x2160
    public int Hz { get; set; }                        // 0 = não definir
    public string Style { get; set; } = "source";      // source | unity | unreal
    public string Extra { get; set; } = "";
    public List<HelperProgram> Helpers { get; set; } = new();
}

/// <summary>Jogo adicionado à mão (qualquer .exe).</summary>
public sealed class CustomGame
{
    public string Name { get; set; } = "";
    public string Exe { get; set; } = "";
    public string Args { get; set; } = "";
}

/// <summary>Configurações em %AppData%\ResetExplode. A chave da API é cifrada com DPAPI (só este usuário do Windows a lê).</summary>
public sealed class AppSettings
{
    /// <summary>Substituição da pasta apenas para testes automatizados; null em produção.</summary>
    internal static string? FolderOverride { get; set; }

    public static string Folder => FolderOverride
        ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ResetExplode");
    private static string FilePath => Path.Combine(Folder, "settings.json");

    public string? HowManyFpsKeyProtected { get; set; }

    // RESET BENCH: últimos resultados (mais recente primeiro)
    public List<BenchRun> BenchRuns { get; set; } = new();
    public List<BenchRecord> BenchRecords { get; set; } = new();

    // RESET OTIMIZA: valores originais dos ajustes do Windows antes da primeira alteração ("<ausente>" = não existia)
    public Dictionary<string, string?> TweakBackup { get; set; } = new();
    /// <summary>ComDB original (reservas de números COM) antes da primeira "liberação".</summary>
    public byte[]? ComDbBackup { get; set; }
    /// <summary>Programas de inicialização removidos, para "Restaurar removidos".</summary>
    public List<StartupBackup> StartupRemoved { get; set; } = new();

    // RESET JOGOS
    public Dictionary<string, GameProfile> GameProfiles { get; set; } = new();
    public List<CustomGame> CustomGames { get; set; } = new();

    // Aparência
    public bool LightTheme { get; set; }

    // Overlay
    public string OverlayCorner { get; set; } = "TL";
    public double OverlayScale { get; set; } = 1.0;
    /// <summary>Itens escolhidos para o overlay (chaves de OverlayMetrics); null = padrão.</summary>
    public List<string>? OverlayItems { get; set; }

    [System.Text.Json.Serialization.JsonIgnore] // nunca gravar a chave em texto puro
    public string? HowManyFpsKey
    {
        get
        {
            if (string.IsNullOrEmpty(HowManyFpsKeyProtected)) return null;
            try
            {
                var bytes = ProtectedData.Unprotect(Convert.FromBase64String(HowManyFpsKeyProtected), null, DataProtectionScope.CurrentUser);
                return Encoding.UTF8.GetString(bytes);
            }
            catch { return null; }
        }
        set
        {
            HowManyFpsKeyProtected = string.IsNullOrWhiteSpace(value)
                ? null
                : Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(value.Trim()), null, DataProtectionScope.CurrentUser));
        }
    }

    private static string BackupPath => FilePath + ".bak";

    /// <summary>True quando Load() recuperou do .bak porque o principal estava corrompido.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    internal bool RecoveredFromBackup { get; private set; }

    /// <summary>
    /// Aviso visível quando configurações anteriores existiam mas não puderam ser lidas.
    /// A UI deve mostrar isto ao usuário (I-9: falha nunca é silenciosa).
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public string? LoadWarning { get; private set; }

    public static AppSettings Load()
    {
        // Nunca descartar em silêncio: settings.json guarda backups de reversibilidade
        // (TweakBackup, ComDbBackup, StartupRemoved). Se o principal estiver corrompido,
        // tenta o .bak da última escrita íntegra e registra a origem, para o próximo
        // Save() não sobrescrever o .bak bom com o principal corrompido.
        bool mainExists = File.Exists(FilePath);
        foreach (string candidate in new[] { FilePath, BackupPath })
        {
            try
            {
                if (File.Exists(candidate))
                {
                    var loaded = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(candidate))
                                 ?? throw new InvalidDataException($"Configuração vazia em {candidate}.");
                    loaded.RecoveredFromBackup = candidate == BackupPath && mainExists;
                    if (loaded.RecoveredFromBackup)
                        loaded.LoadWarning = "O arquivo de configurações estava corrompido e foi recuperado do backup. "
                                             + "O arquivo corrompido será preservado para inspeção.";
                    return loaded;
                }
            }
            catch (Exception ex) when (ex is JsonException or InvalidDataException or IOException)
            {
                System.Diagnostics.Debug.WriteLine($"AppSettings: falha ao ler {candidate}: {ex.Message}");
            }
        }
        var fresh = new AppSettings();
        if (mainExists || File.Exists(BackupPath))
            fresh.LoadWarning = "As configurações anteriores não puderam ser lidas. "
                                + "Os arquivos originais serão preservados com sufixo .corrompido antes de gravar novas configurações.";
        return fresh;
    }

    public void Save()
    {
        // Escrita atômica (I-6/I-9): grava em temporário no mesmo diretório, faz flush
        // para o disco e só então substitui o destino, preservando a versão anterior
        // em .bak. Uma falha no meio nunca deixa settings.json truncado.
        Directory.CreateDirectory(Folder);
        string json = JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true });
        string tmp = Path.Combine(Folder, $".settings.{Guid.NewGuid():N}.tmp");
        try
        {
            using (var fs = new FileStream(tmp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                byte[] bytes = Encoding.UTF8.GetBytes(json);
                fs.Write(bytes, 0, bytes.Length);
                fs.Flush(flushToDisk: true);
            }
            if (RecoveredFromBackup || LoadWarning != null)
            {
                // Recuperação/corrupção: preservar os arquivos ilegíveis como evidência
                // e NÃO tocar no .bak, que pode ser a única cópia íntegra (I-6/I-9).
                PreserveCorrupt(FilePath);
                if (!RecoveredFromBackup) PreserveCorrupt(BackupPath);
                File.Move(tmp, FilePath);
                RecoveredFromBackup = false;
                LoadWarning = null; // já preservado; próximos Saves voltam ao caminho normal
            }
            else if (File.Exists(FilePath))
                File.Replace(tmp, FilePath, BackupPath, ignoreMetadataErrors: true);
            else
                File.Move(tmp, FilePath);
        }
        finally
        {
            try { if (File.Exists(tmp)) File.Delete(tmp); } catch (IOException) { /* temporário órfão é inofensivo */ }
        }
    }

    private static void PreserveCorrupt(string path)
    {
        if (!File.Exists(path)) return;
        string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
        string dest = $"{path}.corrompido-{stamp}";
        for (int i = 1; File.Exists(dest); i++) dest = $"{path}.corrompido-{stamp}-{i}";
        File.Move(path, dest);
    }
}
