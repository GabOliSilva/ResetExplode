using System.IO;
using System.Globalization;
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
    public static string Folder { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ResetExplode");

    /// <summary>O caminho existe e é junção/symlink (regra pura).</summary>
    internal static bool IsLink(string path) =>
        (Directory.Exists(path) || File.Exists(path))
        && (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0;

    /// <summary>A pasta de dados é um link: escrever nela gravaria fora dela.</summary>
    internal static bool FolderIsLink() => IsLink(Folder);

    /// <summary>
    /// Cria a pasta de dados recusando link: se %AppData%\ResetExplode
    /// for junção/symlink, configurações, histórico, diário, CSV da
    /// sentinela, cache e DLL do Corsair iriam parar no alvo do link
    /// (e a rotação da sentinela apagaria arquivos de lá). Falha
    /// fechado com explicação, igual às outras guardas de link.
    /// </summary>
    internal static void EnsureFolder()
    {
        if (FolderIsLink())
            throw new IOException(
                "A pasta de dados do RESET EXPLODE é um link (junction/symlink); por segurança, nada foi gravado nela. Remova o link e abra o programa de novo.");
        Directory.CreateDirectory(Folder);
    }

    /// <summary>
    /// Cria subpasta da pasta de dados recusando link em cada nível:
    /// a pasta de dados limpa não basta se "Startup", "DriversSeriais"
    /// ou "atualizacao" for junção/symlink — backup, exportação de
    /// driver e executável de atualização iriam parar no alvo.
    /// Segmento inválido (separador, "."/"..", caractere proibido,
    /// ponto/espaço no fim, que o Windows apara) falha fechado.
    /// Devolve o caminho criado.
    /// </summary>
    internal static string EnsureSubfolder(params string[] parts) =>
        EnsureSubfolderIn(Folder, parts);

    internal static string EnsureSubfolderIn(string root, params string[] parts)
    {
        if (parts.Length == 0)
            throw new ArgumentException("Subpasta sem nome.", nameof(parts));
        foreach (string part in parts)
        {
            if (string.IsNullOrWhiteSpace(part)
                || part is "." or ".."
                || part.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0
                || part.EndsWith('.') || part.EndsWith(' '))
                throw new ArgumentException(
                    $"Nome de subpasta inválido: '{part}'.", nameof(parts));
        }
        if (IsLink(root))
            throw new IOException(
                "A pasta de dados do RESET EXPLODE é um link (junction/symlink); por segurança, nada foi gravado nela. Remova o link e abra o programa de novo.");
        Directory.CreateDirectory(root);
        string current = root;
        foreach (string part in parts)
        {
            current = Path.Combine(current, part);
            if (IsLink(current))
                throw new IOException(
                    $"A subpasta '{part}' da pasta de dados do RESET EXPLODE é um link (junction/symlink); por segurança, nada foi gravado nela. Remova o link e abra o programa de novo.");
            Directory.CreateDirectory(current);
        }
        return current;
    }
    /// <summary>
    /// Arquivo de dados como link: gravar nele (append, cópia por
    /// cima, Replace) pode parar no alvo. Falha fechado com o nome
    /// do arquivo; quem chama decide se avisa ou só não grava.
    /// </summary>
    internal static void EnsureNotLinkFile(string path)
    {
        if (IsLink(path))
            throw new IOException(
                $"O arquivo '{Path.GetFileName(path)}' da pasta de dados do RESET EXPLODE é um link (junction/symlink); por segurança, nada foi gravado nele. Remova o link e abra o programa de novo.");
    }
    private static string FilePath => Path.Combine(Folder, "settings.json");

    /// <summary>Versão do formato do settings.json que esta versão grava.</summary>
    internal const int CurrentSchemaVersion = 1;

    /// <summary>Versão do formato lida do arquivo; 0 = arquivo anterior
    /// ao carimbo (migra no Sanitize). Âncora para migrações futuras,
    /// como o histórico já tem.</summary>
    public int SchemaVersion { get; set; }

    public string? HowManyFpsKeyProtected { get; set; }

    // RESET BENCH: últimos resultados (mais recente primeiro)
    public List<BenchRun> BenchRuns { get; set; } = new();
    public List<BenchRecord> BenchRecords { get; set; } = new();

    // RESET OTIMIZA: valores originais dos ajustes do Windows antes da primeira alteração ("<ausente>" = não existia)
    public Dictionary<string, string?> TweakBackup { get; set; } = new();

    // RESET OTIMIZA: retrato do estado de cada ajuste do perfil
    // "Antes de jogar" ANTES de o perfil ser aplicado (chave = Id do
    // ajuste); vazio = perfil não aplicado. Restaurar o perfil volta a
    // ESTE estado via Tweak.Write, sem tocar no TweakBackup (os
    // originais pré-app continuam guardados para o RESTAURAR ORIGINAIS).
    public Dictionary<string, bool> PlayProfileSnapshot { get; set; } = new();

    // O backup é mutado em thread de fundo (aplicar/restaurar ajuste,
    // com powercfg) enquanto Save serializa na UI: sem trava, a
    // serialização enumerava o dicionário em mutação e derrubava o
    // salvamento. Toda leitura/escrita do backup passa por estes
    // métodos, com trava curta (nunca durante powercfg/registro);
    // a serialização trava o mesmo gate.
    private readonly object _tweakBackupGate = new();

    internal int TweakBackupCount
    {
        get { lock (_tweakBackupGate) return TweakBackup.Count; }
    }

    internal bool HasTweakBackup(string key)
    {
        lock (_tweakBackupGate) return TweakBackup.ContainsKey(key);
    }

    /// <summary>Algum backup do ajuste (a chave exata ou chave com sufixo,
    /// como gamedvr.a e mouse.MouseSpeed).</summary>
    internal bool HasAnyTweakBackupFor(string id)
    {
        lock (_tweakBackupGate)
            return TweakBackup.Keys.Any(k =>
                string.Equals(k, id, StringComparison.Ordinal)
                || k.StartsWith(id + ".", StringComparison.Ordinal));
    }

    internal string? GetTweakBackup(string key)
    {
        lock (_tweakBackupGate) return TweakBackup.GetValueOrDefault(key);
    }

    internal void SetTweakBackup(string key, string? value)
    {
        lock (_tweakBackupGate) TweakBackup[key] = value;
    }

    internal void ClearTweakBackup()
    {
        lock (_tweakBackupGate) TweakBackup.Clear();
    }

    /// <summary>Serializa com o gate do backup travado (Save e testes).</summary>
    internal string SerializeForSave()
    {
        lock (_tweakBackupGate)
            return JsonSerializer.Serialize(this, JsonOptions.Indented);
    }
    /// <summary>ComDB original (reservas de números COM) antes da primeira "liberação".</summary>
    public byte[]? ComDbBackup { get; set; }
    /// <summary>Programas de inicialização removidos, para "Restaurar removidos".</summary>
    public List<StartupBackup> StartupRemoved { get; set; } = new();

    // RESET JOGOS
    public Dictionary<string, GameProfile> GameProfiles { get; set; } = new();
    public List<CustomGame> CustomGames { get; set; } = new();

    // Aparência
    public bool LightTheme { get; set; }

    // Modo Low (apresentação simples para quem está começando):
    // desligado por padrão — o modo completo atual é o padrão.
    public bool LowModeEnabled { get; set; }

    /// <summary>Verdadeiro depois que a escolha de perfil (Low ou
    /// completo) foi feita; a pergunta da primeira abertura só
    /// aparece enquanto isto for falso.</summary>
    public bool LowModeChoiceMade { get; set; }

    /// <summary>Grupos de sensores recolhidos na página Sensores
    /// (emenda de 2026-12-20): a chave é o nome interno do hardware
    /// (nunca o de exibição, que pode mudar com tradução); lista
    /// vazia = todos expandidos, que é o padrão. Recolher é só
    /// apresentação: a coleta continua em todos os grupos.</summary>
    public List<string> SensorCollapsedGroups { get; set; } = new();

    // Alertas de temperatura sustentada (CPU/GPU): ligados por padrão.
    public bool ThermalAlertsEnabled { get; set; } = true;

    // Alertas de bateria (carga baixa fora da tomada, desgaste): ligados por padrão.
    public bool BatteryAlertsEnabled { get; set; } = true;

    // Alertas de recurso (RAM sustentada, disco quase cheio): ligados por padrão.
    public bool ResourceAlertsEnabled { get; set; } = true;

    // Sentinela (caixa-preta automática da sessão): opt-in, desligada por
    // padrão porque grava 1 linha/s em disco enquanto o programa está aberto.
    public bool SentinelEnabled { get; set; }

    // Atualização automática (GAB-7): desligada por padrão e dormente até
    // a primeira publicação manual (decisão F20/C-34). Quando o usuário
    // liga o interruptor, confere a release oficial no máximo uma vez por
    // dia ao abrir e só baixa/instala com confirmação. O botão manual de
    // verificar continua disponível independentemente deste interruptor.
    public bool AutoUpdateEnabled { get; set; }

    /// <summary>MF-MIGRACAO-AUTOUPDATE (E1-04): a migração única do
    /// padrão antigo da atualização automática (ligado até a PR #1322,
    /// 2026-12-22) já foi considerada nesta instalação. Sem o carimbo,
    /// o valor herdado no arquivo se perpetuaria a cada Save sem nunca
    /// ter sido escolha de ninguém.</summary>
    public bool AutoUpdateDefaultMigrated { get; set; }

    /// <summary>Aviso único da migração aguardando exibição na
    /// interface; quem exibe limpa a chave e salva (nunca é silenciosa).</summary>
    public bool AutoUpdateMigrationNoticePending { get; set; }

    /// <summary>Chaves que o usuário mudou pela interface (ou que uma
    /// importação confirmada aplicou): migração de padrão nunca
    /// reescreve o que está aqui — é o registro que separa "foi o
    /// usuário" de "foi migração". A fiação dos handlers é da
    /// MF-GUARDA-PROVENIENCIA-PREFS; a migração já respeita o conjunto.</summary>
    public HashSet<string> UserSetKeys { get; set; } = new();
    /// <summary>Última verificação automática (UTC), para o intervalo de 24 h.</summary>
    public DateTime? LastUpdateCheckUtc { get; set; }
    /// <summary>Versão que o usuário recusou: não oferecer de novo no
    /// automático (só versão mais nova, ou verificação manual).</summary>
    public string? SkippedUpdateVersion { get; set; }
    /// <summary>Versão cuja instalação falhou e foi revertida: não
    /// reoferecer no automático para não entrar em ciclo de falha.</summary>
    public string? FailedUpdateVersion { get; set; }
    /// <summary>Maior versão já executada nesta instalação: release abaixo
    /// dela nunca é oferecida (anti-rollback).</summary>
    public string? HighestSeenVersion { get; set; }

    // Checklist experimental de energia (diagnóstico de desligamentos)
    public List<PowerExperimentRun> PowerExperiments { get; set; } = new();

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
            catch (Exception ex) when (ex is FormatException or System.Security.Cryptography.CryptographicException)
            {
                AppLog.Warn("config", "Chave protegida não pôde ser lida.", ex);
                return null;
            }
        }
        set
        {
            HowManyFpsKeyProtected = string.IsNullOrWhiteSpace(value)
                ? null
                : Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(value.Trim()), null, DataProtectionScope.CurrentUser));
        }
    }

    /// <summary>Aviso de recuperação/perda ao carregar; a interface deve mostrá-lo.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public string? LoadWarning { get; private set; }

    public static AppSettings Load()
    {
        if (!File.Exists(FilePath))
            return new AppSettings();
        try
        {
            AppSettings loaded = (JsonSerializer.Deserialize<AppSettings>(LocalFiles.ReadTextCapped(FilePath, 2_000_000))
                ?? throw new JsonException("Configurações vazias.")).Sanitize();
            loaded.ApplyAutoUpdateDefaultMigration();
            return loaded;
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException or InvalidDataException)
        {
            string backup = FilePath + ".bak";
            try
            {
                if (File.Exists(backup) &&
                    JsonSerializer.Deserialize<AppSettings>(LocalFiles.ReadTextCapped(backup, 2_000_000)) is AppSettings recuperado)
                {
                    recuperado.Sanitize();
                    recuperado.ApplyAutoUpdateDefaultMigration();
                    recuperado.LoadWarning =
                        "As configurações estavam corrompidas e foram recuperadas da cópia de segurança.";
                    AppLog.Warn("config", recuperado.LoadWarning, ex);
                    return recuperado;
                }
            }
            catch (Exception backupEx) when (backupEx is JsonException or IOException or UnauthorizedAccessException or InvalidDataException)
            {
                AppLog.Warn("config", "A cópia de segurança das configurações também estava ilegível.", backupEx);
            }
            try
            {
                // Mesma régua do histórico: preservar para diagnóstico
                // não pode virar acúmulo sem fim a cada abertura, nem
                // copiar arquivo gigante (a leitura tem teto de 2 MB).
                if (new FileInfo(FilePath).Length <= 4_000_000)
                    File.Copy(FilePath,
                        FilePath + ".corrompido-" + DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture), overwrite: false);
                HistoryStore.PruneCorruptedCopies(FilePath);
            }
            catch (Exception copyEx) when (copyEx is IOException or UnauthorizedAccessException)
            {
                AppLog.Warn("config", "Não foi possível preservar cópia das configurações corrompidas.", copyEx);
            }
            return new AppSettings
            {
                LoadWarning = "As configurações estavam corrompidas e não puderam ser recuperadas. " +
                              "Uma cópia foi preservada para diagnóstico quando possível.",
            };
        }
    }

    /// <summary>Texto do aviso único da migração (log e interface).</summary>
    internal const string AutoUpdateMigrationNotice =
        "A atualização automática foi desligada: o padrão mudou e o valor ligado era " +
        "herança da versão antiga, sem registro de você ter ligado. Para religar, " +
        "Ajustes → Atualização automática.";

    /// <summary>
    /// MF-MIGRACAO-AUTOUPDATE (E1-04): migração única e datada da chave
    /// AutoUpdateEnabled. A #1322 mudou o padrão em código (ligado →
    /// desligado, decisão F20/C-34), mas não migrou arquivos existentes:
    /// quem tinha o valor herdado serializado seguia ligado sem nunca
    /// ter tocado no interruptor. Aqui: carimbo ausente + chave ligada
    /// + chave fora de <see cref="UserSetKeys"/> → desliga, marca o
    /// aviso único e registra em log. Com proveniência de toque do
    /// usuário, o valor é intocável. Roda só na carga do arquivo local
    /// (a importação tem disciplina própria no SettingsTransfer).
    /// Devolve true quando desligou a chave.
    /// </summary>
    /// <summary>MF-GUARDA-PROVENIENCIA-PREFS: registra que esta chave
    /// foi definida pelo usuário (interface ou importação confirmada).
    /// Migração de padrão nunca reescreve chave registrada aqui.</summary>
    public void MarkUserSet(string key)
    {
        UserSetKeys ??= new();
        UserSetKeys.Add(key);
    }

    internal bool ApplyAutoUpdateDefaultMigration()
    {
        if (AutoUpdateDefaultMigrated) return false;
        AutoUpdateDefaultMigrated = true;
        if (!AutoUpdateEnabled) return false;
        if (UserSetKeys != null && UserSetKeys.Contains(nameof(AutoUpdateEnabled))) return false;
        AutoUpdateEnabled = false;
        AutoUpdateMigrationNoticePending = true;
        AppLog.Warn("config", AutoUpdateMigrationNotice);
        return true;
    }

    /// <summary>Saneia JSON editado à mão ou de versão antiga: coleção nula
    /// vira vazia, item nulo sai, texto nulo vira vazio e valores fora da
    /// faixa voltam ao padrão. Sem isto, "BenchRuns":null ou escala
    /// negativa espalhavam NRE/valores absurdos pela interface.</summary>
    internal AppSettings Sanitize() => Sanitize(DateTime.Now);

    /// <summary>Mesmo saneamento, com o relógio injetado: o teste fixa
    /// a âncora e prova futuro/passado sem ler o relógio real — vale
    /// para o corte de bench, a janela dos experimentos de energia e
    /// o corte de futuro do carimbo de atualização.</summary>
    internal AppSettings Sanitize(DateTime agora)
    {
        static string Text(string? value) => Truncate(value ?? "", 4096);
        // Corte sem partir par de surrogates (emoji na fronteira
        // geraria Unicode inválido no settings.json).
        static string Truncate(string value, int max) =>
            HistoryStore.Truncate(value, max);
        static double? Score(double? value) =>
            value is double v && double.IsFinite(v) && v >= 0 && v <= 10_000_000 ? v : null;
        static string OneOf(string? value, string fallback, params string[] allowed) =>
            value != null && allowed.Contains(value) ? value : fallback;

        UserSetKeys ??= new();

        // Bench com data futura (relógio adiantado/editado) ficaria no
        // topo para sempre e expulsaria medições reais do corte; fora de
        // ordem, o painel lia nota velha como atual. Ordena do mais
        // recente e descarta futuro além da tolerância de 5 min.
        DateTime limiteBench = agora.AddMinutes(5);
        BenchRuns = (BenchRuns ?? new()).Where(x => x != null &&
                x.Date.Year >= 2000 && x.Date <= limiteBench)
            .OrderByDescending(x => x.Date).Take(100)
            .Select(x => x with
            {
                Cpu = Truncate(Text(x.Cpu), 256),
                Multi = Score(x.Multi),
                Single = Score(x.Single),
            }).ToList();
        BenchRecords = (BenchRecords ?? new()).Where(x => x != null &&
                x.Date.Year >= 2000 && x.Date <= limiteBench)
            .OrderByDescending(x => x.Date).Take(200)
            .Select(x => x with
            {
                Test = Truncate(Text(x.Test), 128),
                Summary = Text(x.Summary),
                Score = Score(x.Score) ?? 0,
            }).ToList();
        // TryAdd: duas chaves que só diferem depois do corte colidiriam no
        // ToDictionary e derrubariam a abertura (exceção fora da recuperação).
        var tweakBackup = new Dictionary<string, string?>();
        foreach (var kv in (TweakBackup ?? new()).Take(500))
        {
            string key = Truncate(kv.Key ?? "", 128);
            string? value = kv.Value == null ? null : Truncate(kv.Value, 4096);
            if (ValidTweakBackup(key, value))
                tweakBackup.TryAdd(key, value);
        }
        TweakBackup = tweakBackup;
        // Retrato do perfil: só ids do subconjunto seguro sobrevivem.
        PlayProfileSnapshot = PlayProfile.Sanitize(PlayProfileSnapshot);
        // ComDB real é um bitmap de portas (dezenas de bytes); faixa
        // 32–512 para não gravar blob arbitrário nem truncado no HKLM.
        if (!UsbCleaner.IsValidComDbBackup(ComDbBackup)) ComDbBackup = null;
        if (HowManyFpsKeyProtected is { Length: > 4096 }) HowManyFpsKeyProtected = null;
        StartupRemoved = (StartupRemoved ?? new()).Where(x => x != null).Take(500).ToList();
        foreach (StartupBackup item in StartupRemoved)
        {
            item.Kind = Text(item.Kind);
            item.Name = Text(item.Name);
        }
        // Só o formato que o próprio programa produz sobrevive à carga:
        // o restante não pode ser restaurado de qualquer forma.
        StartupRemoved = StartupRemoved.Where(StartupManager.IsRestorable).ToList();
        CustomGames = (CustomGames ?? new()).Where(x => x != null).Take(500).ToList();
        foreach (CustomGame game in CustomGames)
        {
            game.Name = Text(game.Name);
            game.Exe = Text(game.Exe);
            game.Args = Text(game.Args);
        }
        var gameProfiles = new Dictionary<string, GameProfile>();
        foreach (var kv in (GameProfiles ?? new()).Where(kv => kv.Value != null).Take(1000))
            gameProfiles.TryAdd(Truncate(kv.Key ?? "", 1024), kv.Value);
        GameProfiles = gameProfiles;
        foreach (GameProfile profile in GameProfiles.Values)
        {
            profile.Priority = OneOf(profile.Priority, "normal", "normal", "above", "high");
            profile.WinMode = OneOf(profile.WinMode, "default", "default", "full", "borderless", "window");
            profile.Res = OneOf(profile.Res, "default",
                "default", "1280x720", "1920x1080", "2560x1440", "3840x2160");
            profile.Style = OneOf(profile.Style, "source", "source", "unity", "unreal");
            profile.Extra = Text(profile.Extra);
            // ExePath escapava do saneamento: caminho gigante de
            // settings plantado era regravado a cada Save para sempre.
            profile.ExePath = profile.ExePath == null ? null : Text(profile.ExePath);
            profile.Hz = Math.Clamp(profile.Hz, 0, 1000);
            profile.Helpers = (profile.Helpers ?? new()).Where(h => h != null).Take(20).ToList();
            foreach (HelperProgram helper in profile.Helpers)
            {
                helper.Path = Text(helper.Path);
                helper.Args = Text(helper.Args);
            }
        }
        PowerExperiments = PowerExperiment.Sanitize(PowerExperiments, new DateTimeOffset(agora));
        if (SchemaVersion < 0) SchemaVersion = 0;
        if (SchemaVersion > CurrentSchemaVersion)
            LoadWarning ??= "As configurações vieram de uma versão mais nova do RESET EXPLODE; " +
                            "valores desconhecidos podem ser ignorados ao salvar.";
        else
            SchemaVersion = CurrentSchemaVersion;
        OverlayCorner = OneOf(OverlayCorner, "TL", "TL", "TR", "BL", "BR");
        OverlayScale = double.IsFinite(OverlayScale) ? Math.Clamp(OverlayScale, 0.5, 2.0) : 1.0;
        if (OverlayItems != null)
            OverlayItems = OverlayItems.Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => Truncate(x, 128)).Distinct().Take(100).ToList();
        // Campos da atualização: só versão estrita sobrevive; carimbo de
        // verificação fora da faixa vira ausência (verifica na abertura).
        SkippedUpdateVersion = AppUpdate.TryParseVersion(SkippedUpdateVersion, out _)
            ? SkippedUpdateVersion : null;
        FailedUpdateVersion = AppUpdate.TryParseVersion(FailedUpdateVersion, out _)
            ? FailedUpdateVersion : null;
        HighestSeenVersion = AppUpdate.TryParseVersion(HighestSeenVersion, out _)
            ? HighestSeenVersion : null;
        if (LastUpdateCheckUtc is { } lastCheck &&
            (lastCheck.Year < 2000 || lastCheck > agora.ToUniversalTime().AddDays(2)))
            LastUpdateCheckUtc = null;

        return this;
    }

    /// <summary>Backup de ajuste conhecido só entra com o formato que a
    /// restauração espera: GUID do plano de energia (nunca texto livre que
    /// viraria argumento extra do powercfg), inteiro dos DWORDs e do mouse.
    /// Chave desconhecida (versão futura) é preservada truncada.</summary>
    private static bool ValidTweakBackup(string key, string? value)
    {
        if (value == null) return true;
        return key switch
        {
            "power" => Guid.TryParse(value, out _),
            "gamemode" or "hags" or "gamedvr.a" or "gamedvr.b" =>
                value == "<ausente>" ||
                int.TryParse(value, System.Globalization.NumberStyles.Integer,
                    System.Globalization.CultureInfo.InvariantCulture, out _),
            _ when key.StartsWith("mouse.", StringComparison.Ordinal) =>
                int.TryParse(value, System.Globalization.NumberStyles.Integer,
                    System.Globalization.CultureInfo.InvariantCulture, out int mouse) &&
                mouse is >= 0 and <= 1000,
            _ => true,
        };
    }

    private static readonly object SaveGate = new();

    public void Save()
    {
        // Save vinha da UI e de thread de fundo (ajuste/restaurar) ao
        // mesmo tempo: dois File.Replace no mesmo destino e serialização
        // enumerando coleção mutada derrubavam o salvamento ou revertiam
        // a alteração recém-feita. Gate serializa; chamadores de fundo
        // salvam na UI após o await.
        lock (SaveGate) SaveLocked();
    }

    // MF-SETTINGS-SAVE-FILA: fila de gravação das configurações.
    // Save() é síncrono com Flush(flushToDisk: true) e era chamado de
    // 38 pontos do code-behind: cada clique em interruptor de
    // preferência prendia a thread da janela ao disco/antivírus. A
    // fila segue o desenho já provado da fila do histórico (C3):
    // SaveQueued só marca a pendência e acorda UM laço de fundo; o
    // laço grava o estado inteiro atual a cada passada e marcações
    // durante a gravação ganham UMA passada seguinte (coalescência),
    // nunca um elo novo de cadeia. Save() síncrono continua existindo
    // para os pontos que exigem gravação imediata confirmada
    // (atualização, importação, backup de ajuste, fechamento).
    private readonly object _queueGate = new();
    private bool _saveDirty;
    private bool _saveRunning;
    private Task _saveLoop = Task.CompletedTask;
    private int _queuedSavePasses;

    /// <summary>Gancho de teste: roda no início de cada passada da
    /// fila (prova de coalescência sem relógio nem disco lento).</summary>
    internal Action? QueuedSavePassHookForTests;

    /// <summary>Destino alternativo da gravação, só para testes:
    /// nulo em produção, onde vale o caminho real de %AppData%.</summary>
    internal string? SavePathOverrideForTests;

    /// <summary>Passadas de gravação da fila nesta instância (teste).</summary>
    internal int QueuedSavePassesForTests
    {
        get { lock (_queueGate) return _queuedSavePasses; }
    }

    /// <summary>
    /// Pede a gravação sem gravar o disco na thread de quem chama:
    /// a preferência já vale na memória na hora e a gravação roda em
    /// fila de fundo, em ordem, com o mesmo Flush físico do Save().
    /// Falha de gravação fica contida no laço (registrada em log) e a
    /// pendência NÃO é descartada: fica marcada para a tentativa final
    /// do fechamento (FlushQueuedSavesAsync + Save de fechamento) —
    /// diferente do histórico, preferência não tem rollback honesto:
    /// o interruptor já mudou na tela e desfazê-lo em silêncio seria
    /// pior. Persistência garantida após FlushQueuedSavesAsync()
    /// sem pendência, ou pelo salvamento final do fechamento.
    /// </summary>
    public void SaveQueued()
    {
        lock (_queueGate)
        {
            _saveDirty = true;
            if (!_saveRunning)
            {
                _saveRunning = true;
                _saveLoop = Task.Run(DrainQueuedSaves);
            }
        }
    }

    /// <summary>Laço único de drenagem da fila: cada passada grava o
    /// estado inteiro atual pelo Save() comum (mesmo gate estático,
    /// mesmo Flush). A pendência é limpa ANTES de gravar: marcação
    /// durante a gravação rearma e ganha uma passada seguinte. Falha
    /// contida aqui dentro: registra, REARMA a pendência e encerra o
    /// laço — nunca lança para quem pediu nem gira em repetição
    /// apertada contra um disco que já falhou.</summary>
    private void DrainQueuedSaves()
    {
        while (true)
        {
            QueuedSavePassHookForTests?.Invoke();
            lock (_queueGate)
            {
                if (!_saveDirty)
                {
                    _saveRunning = false;
                    return;
                }
                _saveDirty = false;
                _queuedSavePasses++;
            }
            try
            {
                Save();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException
                or System.Text.Json.JsonException)
            {
                AppLog.Warn("config",
                    "Não foi possível gravar as configurações em segundo plano; " +
                    "a pendência fica marcada para nova tentativa no fechamento.", ex);
                lock (_queueGate)
                {
                    _saveDirty = true;
                    _saveRunning = false;
                }
                return;
            }
        }
    }

    /// <summary>Tarefa da fila de gravação em fundo: aguardar é a
    /// drenagem coordenada (testes e fechamento do programa).</summary>
    internal Task FlushQueuedSavesAsync()
    {
        lock (_queueGate) return _saveLoop;
    }

    /// <summary>Há gravação em fundo pendente ou em voo? O fechamento
    /// usa isto para decidir a tentativa final síncrona.</summary>
    internal bool HasPendingSave
    {
        get { lock (_queueGate) return _saveDirty || _saveRunning; }
    }

    private void SaveLocked()
    {
        if (SchemaVersion < CurrentSchemaVersion) SchemaVersion = CurrentSchemaVersion;
        string filePath = SavePathOverrideForTests ?? FilePath;
        if (SavePathOverrideForTests is null)
        {
            EnsureFolder();
            EnsureNotLinkFile(FilePath);
            EnsureNotLinkFile(FilePath + ".bak");
        }
        else
        {
            Directory.CreateDirectory(Path.GetDirectoryName(filePath)!);
            EnsureNotLinkFile(filePath);
            EnsureNotLinkFile(filePath + ".bak");
        }
        string json = SerializeForSave();
        string temp = filePath + ".tmp-" + Guid.NewGuid().ToString("N");
        try
        {
            using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                byte[] bytes = Encoding.UTF8.GetBytes(json);
                stream.Write(bytes, 0, bytes.Length);
                stream.Flush(flushToDisk: true);
            }
            if (File.Exists(filePath))
                File.Replace(temp, filePath, filePath + ".bak", ignoreMetadataErrors: true);
            else
                File.Move(temp, filePath);
        }
        finally { AtomicFile.TryDeleteTemp(temp, "configuracao"); }
    }
}
