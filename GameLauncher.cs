using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace ResetExplode;

/// <summary>
/// Aplica o perfil de um jogo e o inicia. Tudo é reversível: o plano de energia volta ao anterior, os programas auxiliares fecham e
/// as preferências por jogo (GPU, tela cheia) ficam no registro do usuário só para aquele .exe.
/// </summary>
public static class GameLauncher
{
    private const string HighPerformance = "8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c";

    // ---------------- Argumentos de gráficos ----------------

    /// <summary>Monta a linha de argumentos do perfil (modo de janela, resolução, taxa e extras) no estilo da engine escolhida.</summary>
    public static string BuildArgs(GameProfile p)
    {
        var a = new List<string>();
        int w = 0, h = 0;
        // Dígitos com teto e TryParse: resolução absurda vinda de
        // perfil adulterado é ignorada, nunca estoura o int.Parse
        // nem vira argumento com altura zero.
        var m = Regex.Match(p.Res ?? "", @"^(\d{1,5})x(\d{1,5})$");
        if (m.Success
            && int.TryParse(m.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int rw)
            && int.TryParse(m.Groups[2].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int rh)
            && rw > 0 && rh > 0)
        { w = rw; h = rh; }

        switch (p.Style)
        {
            case "unity":
                if (p.WinMode == "full") a.Add("-screen-fullscreen 1");
                else if (p.WinMode == "window") a.Add("-screen-fullscreen 0");
                else if (p.WinMode == "borderless") a.Add("-popupwindow");
                if (w > 0) a.Add($"-screen-width {w} -screen-height {h}");
                break;
            case "unreal":
                if (p.WinMode == "full") a.Add("-fullscreen");
                else if (p.WinMode is "window" or "borderless") a.Add("-windowed");
                if (w > 0) a.Add($"-ResX={w} -ResY={h}");
                break;
            default: // source / CS2
                if (p.WinMode == "full") a.Add("-fullscreen");
                else if (p.WinMode == "window") a.Add("-windowed");
                else if (p.WinMode == "borderless") a.Add("-windowed -noborder");
                if (w > 0) a.Add($"-w {w} -h {h}");
                if (p.Hz > 0) a.Add($"-freq {p.Hz}");
                break;
        }
        if (!string.IsNullOrWhiteSpace(p.Extra)) a.Add(p.Extra.Trim());
        return string.Join(" ", a);
    }

    // ---------------- Executável do jogo ----------------

    /// <summary>
    /// Caminho vindo do perfil/settings só vira execução se for local,
    /// absoluto e .exe: settings.json plantado com .bat/.ps1/.lnk/.url,
    /// caminho relativo ou de rede (UNC) não executa no Jogar — o
    /// seletor da tela só oferece .exe, então nada legítimo se perde.
    /// </summary>
    internal static bool IsLaunchableExe(string? path) =>
        IsLocalAbsolutePath(path)
        && Path.GetExtension(path!).Equals(".exe", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Auxiliar do perfil: mesmas cercas, nas extensões que o seletor
    /// da tela oferece (.exe/.bat/.cmd/.lnk). Script plantado fora
    /// dessa lista (.ps1/.vbs/.js/.url/.msi) não abre junto com o jogo.
    /// </summary>
    internal static bool IsLaunchableHelper(string? path) =>
        IsLocalAbsolutePath(path)
        && Path.GetExtension(path!).ToLowerInvariant() is ".exe" or ".bat" or ".cmd" or ".lnk";

    /// <summary>
    /// Atalho (.lnk) só abre se o ALVO resolvido for .exe local e
    /// absoluto e sem argumentos embutidos: o caminho do atalho
    /// passava na cerca, mas o alvo podia ser UNC, mshta ou
    /// PowerShell com argumentos — execução arbitrária herdando
    /// administrador no Jogar elevado. Quem precisa de argumentos
    /// usa o .exe direto com o campo de argumentos do perfil.
    /// </summary>
    internal static bool IsLaunchableHelperTarget(
        string? helperPath, string? target, string? targetArgs) =>
        !string.Equals(Path.GetExtension(helperPath ?? ""), ".lnk",
            StringComparison.OrdinalIgnoreCase)
        || (IsLaunchableExe(target) && string.IsNullOrWhiteSpace(targetArgs));

    /// <summary>Alvo e argumentos embutidos de um atalho (null se ilegível).</summary>
    internal static (string? Target, string? Args) ShortcutTarget(string lnk)
    {
        try
        {
            var type = Type.GetTypeFromProgID("WScript.Shell");
            if (type == null) return (null, null);
            dynamic shell = Activator.CreateInstance(type)!;
            dynamic sc = shell.CreateShortcut(lnk);
            string target = sc.TargetPath;
            string args = sc.Arguments;
            return (string.IsNullOrEmpty(target) ? null : target, args);
        }
        catch (Exception ex)
        {
            AppLog.WarnOnce("jogos",
                "Falha ao ler o destino de um atalho auxiliar do perfil.", ex);
            return (null, null);
        }
    }

    private static bool HelperTargetOk(string path)
    {
        if (!string.Equals(Path.GetExtension(path), ".lnk",
                StringComparison.OrdinalIgnoreCase)) return true;
        var (target, args) = ShortcutTarget(path);
        return IsLaunchableHelperTarget(path, target, args);
    }

    /// <summary>
    /// A cerca vale também para o executável descoberto varrendo a
    /// pasta do jogo: InstallDir vem do settings/manifesto e pode ser
    /// share de rede ou Downloads — o maior .exe de lá não executa.
    /// Jogo de loja com URI segue abrindo pela loja, sem o exe.
    /// </summary>
    internal static string? ConfinedExe(string? found) =>
        IsLaunchableExe(found) ? found : null;

    private static bool IsLocalAbsolutePath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || path != path.Trim()) return false;
        // Ponto/espaço final e fluxo alternativo (ADS) são truques de
        // extensão: "jogo.exe." e "jogo.exe:oculto" não são o .exe.
        if (path.EndsWith('.') || path.Contains('"', StringComparison.Ordinal)) return false;
        if (path.Any(char.IsControl)) return false;
        if (path.Length > 2 && path.IndexOf(':', 2) >= 0) return false;
        // UNC é caminho de rede: programa de outro computador não
        // entra pelo perfil. Unidade mapeada (letra) segue valendo.
        if (path.StartsWith(@"\\", StringComparison.Ordinal)
            || path.StartsWith("//", StringComparison.Ordinal)) return false;
        return Path.IsPathFullyQualified(path);
    }


    /// <summary>
    /// Auxiliar/instalador conhecido pelo nome, por palavra inteira:
    /// substring solta apagava o jogo de verdade ("CrashBandicoot"
    /// contém "crash", "SpaceForce" e "Icefall" contêm "cef").
    /// Quebra em palavras (separador e camelCase) e só ignora o
    /// padrão de auxiliar: desinstalador, setup, redistribuível,
    /// anti-cheat, CEF, crash handler e afins.
    /// </summary>
    internal static bool IsIgnoredExe(string? fileName)
    {
        string[] tokens = ExeNameTokens(fileName);
        if (tokens.Length == 0) return false;
        string joined = string.Concat(tokens);
        string[] prefixes =
        {
            "unins", "uninstall", "easyanticheat", "beservice",
            "vcredist", "dxsetup", "dotnet", "cefsharp", "libcef",
            "crashhandler", "crashreporter", "crashpad",
            "launcherhelper", "redistributable",
        };
        if (prefixes.Any(x => joined.StartsWith(x, StringComparison.Ordinal)))
            return true;
        string[] wholeWords =
        {
            "setup", "uninstall", "unins", "redist", "vcredist",
            "dxsetup", "dotnet", "easyanticheat", "beservice",
            "cef", "notification",
        };
        if (tokens.Any(t => wholeWords.Contains(t, StringComparer.Ordinal)))
            return true;
        // "GameCrashHandler"/"crash_handler": crash só é auxiliar
        // acompanhado; "CrashBandicoot" é o jogo.
        for (int i = 0; i + 1 < tokens.Length; i++)
            if (tokens[i] == "crash" &&
                tokens[i + 1] is "handler" or "reporter" or "pad")
                return true;
        return false;
    }

    /// <summary>Palavras do nome do .exe: sem acento/caixa, quebrando separador e camelCase.</summary>
    private static string[] ExeNameTokens(string? fileName)
    {
        string name = Path.GetFileNameWithoutExtension(fileName ?? "");
        string plain = SearchFilter.WithoutAccents(name);
        var tokens = new List<string>();
        var current = new System.Text.StringBuilder();
        char previous = '\0';
        foreach (char c in plain)
        {
            if (!char.IsLetterOrDigit(c))
            {
                if (current.Length > 0) { tokens.Add(current.ToString()); current.Clear(); }
                previous = '\0';
                continue;
            }
            if (current.Length > 0 && char.IsUpper(c) && char.IsLower(previous))
            {
                tokens.Add(current.ToString());
                current.Clear();
            }
            current.Append(char.ToLowerInvariant(c));
            previous = c;
        }
        if (current.Length > 0) tokens.Add(current.ToString());
        return tokens.ToArray();
    }

    /// <summary>
    /// Nome comparável do jogo/.exe: sem acento nem caixa, só letras e
    /// dígitos. Antes o acento era apagado ("Pokémon" virava
    /// "pokmon") e nunca casava com "Pokemon.exe".
    /// </summary>
    internal static string NormalizeExeName(string? name) =>
        new(SearchFilter.WithoutAccents(name).ToLowerInvariant()
            .Where(c => c is >= 'a' and <= 'z' or >= '0' and <= '9').ToArray());

    /// <summary>
    /// Pontos do casamento nome do jogo × nome do .exe (-1 = não casa):
    /// exato vale mais; contido só com os dois lados de 3+ caracteres
    /// (nome curto/vazio casava qualquer .exe: Contains("") é sempre
    /// verdadeiro e "F1" está em "F1Manager"). Entre contidos, o de
    /// tamanho mais próximo do nome do jogo vence.
    /// </summary>
    internal static double ExeNameScore(string gameNorm, string exeNorm)
    {
        if (gameNorm.Length == 0 || exeNorm.Length == 0) return -1;
        if (gameNorm == exeNorm) return 100;
        if (gameNorm.Length < 3 || exeNorm.Length < 3) return -1;
        if (!gameNorm.Contains(exeNorm, StringComparison.Ordinal) &&
            !exeNorm.Contains(gameNorm, StringComparison.Ordinal))
            return -1;
        return 50.0 * Math.Min(gameNorm.Length, exeNorm.Length) /
               Math.Max(gameNorm.Length, exeNorm.Length);
    }

    /// <summary>Teto de .exe varridos na busca do executável principal.</summary>
    internal const int MaxExeScan = 10_000;

    /// <summary>Procura o .exe principal na pasta do jogo (nome parecido com o do jogo; senão, o maior arquivo). Pode errar: o usuário pode escolher outro.</summary>
    public static string? FindMainExe(string dir, string gameName) =>
        FindMainExe(dir, gameName, MaxExeScan);

    internal static string? FindMainExe(string dir, string gameName, int maxScan)
    {
        try
        {
            if (!Directory.Exists(dir) || maxScan <= 0) return null;
            // Varredura com teto e sem seguir junção/link: pasta de
            // instalação apontando para uma árvore enorme (ou junção
            // para a pasta-mãe) enumerava sem limite em profundidade
            // 4 e materializava todos os .exe antes de escolher.
            // Hidden/System preservam o padrão da enumeração.
            var exes = new List<FileInfo>();
            int scanned = 0;
            foreach (FileInfo f in new DirectoryInfo(dir).EnumerateFiles("*.exe",
                         new EnumerationOptions
                         {
                             RecurseSubdirectories = true,
                             MaxRecursionDepth = 4,
                             IgnoreInaccessible = true,
                             AttributesToSkip = FileAttributes.Hidden
                                 | FileAttributes.System
                                 | FileAttributes.ReparsePoint,
                         }))
            {
                if (++scanned > maxScan)
                {
                    AppLog.WarnOnce("jogos",
                        "Pasta do jogo com executáveis demais; busca do .exe principal parou no teto.");
                    break;
                }
                if (!IsIgnoredExe(f.Name))
                    exes.Add(f);
            }
            if (exes.Count == 0) return null;
            string norm = NormalizeExeName(gameName);
            var match = exes
                .Select(f => (File: f, Score: ExeNameScore(norm,
                    NormalizeExeName(Path.GetFileNameWithoutExtension(f.Name)))))
                .Where(x => x.Score >= 0)
                .OrderByDescending(x => x.Score)
                .ThenByDescending(x => x.File.Length)
                .Select(x => x.File)
                .FirstOrDefault();
            return (match ?? exes.OrderByDescending(f => f.Length).First()).FullName;
        }
        catch (Exception ex)
        {
            AppLog.WarnOnce("jogos",
                "Falha ao procurar o executável principal na pasta do jogo.", ex);
            return null;
        }
    }

    // ---------------- Preferências por jogo no Windows ----------------

    /// <summary>"Configurações gráficas" do Windows: alto desempenho (GPU dedicada) para este .exe. Remove a preferência quando desligado.</summary>
    public static void SetGpuPreference(string exe, bool high)
    {
        using var k = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\DirectX\UserGpuPreferences");
        if (high) k.SetValue(exe, "GpuPreference=2;", RegistryValueKind.String);
        else if (k.GetValue(exe) is string v && v.StartsWith("GpuPreference=2", StringComparison.Ordinal)) k.DeleteValue(exe, false);
    }

    /// <summary>Desativa as "otimizações de tela cheia" do Windows para este .exe (aba Compatibilidade).</summary>
    public static void SetDisableFso(string exe, bool disable)
    {
        const string flag = "DISABLEDXMAXIMIZEDWINDOWEDMODE";
        using var k = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows NT\CurrentVersion\AppCompatFlags\Layers");
        var tokens = ((k.GetValue(exe) as string) ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries).Where(t => t != "~").ToList();
        if (disable && !tokens.Contains(flag)) tokens.Add(flag);
        if (!disable) tokens.Remove(flag);
        if (tokens.Count == 0) k.DeleteValue(exe, false);
        else k.SetValue(exe, "~ " + string.Join(" ", tokens), RegistryValueKind.String);
    }

    // ---------------- Plano de energia ----------------

    // Assíncrono de verdade: powercfg síncrono na thread da janela
    // congelava a interface por até 5 s por chamada e tornava o
    // cancelamento inalcançável justamente na fase lenta.
    private static async Task<string> PowerCfgAsync(string args, CancellationToken ct) =>
        PowerCfgRules.OutputOrThrow(await ExternalProcess.RunAsync(
            "powercfg.exe", args, TimeSpan.FromSeconds(5), ct: ct),
            "ajustar o plano de energia");

    private static async Task<string?> ActiveSchemeAsync(CancellationToken ct)
    {
        var m = Regex.Match(await PowerCfgAsync("/getactivescheme", ct),
            @"[0-9a-fA-F]{8}(-[0-9a-fA-F]{4}){3}-[0-9a-fA-F]{12}");
        return m.Success ? m.Value : null;
    }

    // ---------------- Iniciar ----------------

    /// <summary>
    /// Escolha pura entre candidatos (caminho, índice): executável
    /// exato ganha de qualquer processo da pasta; sem exato, o
    /// primeiro da pasta serve para acompanhar, mas é correspondência
    /// fraca (launcher/anti-cheat podem vir antes do jogo).
    /// </summary>
    internal static (int Index, bool Exact) PickGameProcess(
        IReadOnlyList<string?> paths, string dir, string? exe)
    {
        string prefix = dir.TrimEnd('\\') + "\\";
        int weak = -1;
        for (int i = 0; i < paths.Count; i++)
        {
            string? path = paths[i];
            if (path == null) continue;
            if (exe != null && path.Equals(exe, StringComparison.OrdinalIgnoreCase))
                return (i, true);
            if (weak < 0 && path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                weak = i;
        }
        return (weak, false);
    }

    /// <summary>Troca o acompanhamento fraco pelo exato quando ele
    /// aparece: launcher/anti-cheat da pasta não é o jogo, e ficar
    /// nele a sessão inteira deixava prioridade/aprendizado no
    /// processo errado.</summary>
    internal static bool ShouldAdoptExact(
        bool currentExact, bool candidateExact, int currentId, int candidateId) =>
        !currentExact && candidateExact && candidateId > 0
        && candidateId != currentId;

    /// <summary>Prioridade do perfil só no processo exato; sem exe
    /// conhecido, o fraco é o melhor palpite disponível. Com exe
    /// conhecido e só fraco aberto, aplicar nele era dar prioridade
    /// alta ao anti-cheat/launcher.</summary>
    internal static bool ShouldApplyPriority(bool exact, string? knownExe) =>
        exact || string.IsNullOrWhiteSpace(knownExe);

    private static (Process? Proc, bool Exact) FindGameProcess(string dir, string? exe)
    {
        var procs = Process.GetProcesses();
        var paths = new string?[procs.Length];
        for (int i = 0; i < procs.Length; i++)
        {
            try
            {
                using ProcessModule? module = procs[i].MainModule;
                paths[i] = module?.FileName;
            }
            catch { } // sonda por processo: acesso negado é esperado na maioria
        }
        var (index, exact) = PickGameProcess(paths, dir, exe);
        for (int i = 0; i < procs.Length; i++)
            if (i != index) procs[i].Dispose();
        return index >= 0 ? (procs[index], exact) : (null, false);
    }

    /// <summary>
    /// Aplica o perfil, inicia o jogo e acompanha o processo até ele fechar. Ao terminar (ou cancelar) desfaz o que for temporário.
    /// <paramref name="learnedExe"/> é chamado quando o .exe real do jogo é descoberto.
    /// </summary>
    public static async Task RunAsync(LibGame g, GameProfile p, Action<string> status, Action<string> learnedExe, CancellationToken ct)
    {
        string? oldPlan = null;
        string? outcome = null;
        var helpers = new List<(Process Proc, bool Close)>();
        Process? game = null;
        // Diário da restauração pendente: fechar o app (ou queda de
        // energia) com o jogo aberto não pode deixar plano/auxiliares
        // para trás sem registro — a abertura seguinte desfaz.
        bool journalSaved = false;
        GameRestorePending? preExisting = null;
        bool preExistingLoaded = false;
        void SaveJournal()
        {
            if (!preExistingLoaded)
            {
                preExistingLoaded = true;
                preExisting = GameRestoreJournal.Load(
                    GameRestoreJournal.DefaultPath);
            }
            var identities = new List<GameHelperIdentity>();
            foreach (var (proc, close) in helpers)
            {
                if (!close) continue;
                try
                {
                    identities.Add(new GameHelperIdentity(
                        proc.Id, StartTicksUtc(proc), proc.ProcessName));
                }
                catch (Exception ex)
                {
                    AppLog.Warn("jogos", "Auxiliar do perfil sem identidade para o diário de restauração.", ex);
                }
            }
            AppSettings.EnsureFolder();
            GameRestoreJournal.Save(GameRestoreJournal.DefaultPath,
                GameRestoreJournal.Merge(preExisting,
                    new GameRestorePending(oldPlan, identities)));
            journalSaved = true;
        }
        try
        {
            status("Aplicando o perfil…");
            // Recuperação da abertura termina antes de aplicar de
            // novo: restaurar o plano antigo por cima do perfil novo
            // desfaria o jogo que está começando.
            if (_recovery != null) await _recovery.WaitAsync(ct);
            if (p.HighPerfPlan)
            {
              try
              {
                oldPlan = await ActiveSchemeAsync(ct);
                if (oldPlan == null)
                {
                    // Sem saber o plano atual, ativar alto desempenho
                    // deixaria o PC nele sem restauração possível.
                    AppLog.Warn("jogos", "Plano de energia atual ilegível; alto desempenho não foi ativado para o jogo.");
                    status("Não consegui ler o plano de energia atual; o jogo segue sem alto desempenho temporário.");
                }
                else if (!string.Equals(oldPlan, HighPerformance, StringComparison.OrdinalIgnoreCase))
                {
                    if (!(await PowerCfgAsync("/list", ct)).Contains(
                            HighPerformance, StringComparison.OrdinalIgnoreCase))
                        await PowerCfgAsync(
                            $"-duplicatescheme {HighPerformance} {HighPerformance}", ct);
                    // Diário antes de ativar: sem registro do plano
                    // anterior, ativar deixaria o PC em Alto desempenho
                    // se o app fechar com o jogo aberto. Falha ao
                    // gravar = plano não aplicado (o catch abaixo).
                    SaveJournal();
                    await PowerCfgAsync($"/setactive {HighPerformance}", ct);
                }
                else oldPlan = null; // já estava em Alto desempenho: nada a restaurar
              }
              catch (OperationCanceledException) { throw; }
              catch (Exception ex)
              {
                // Falha do powercfg não impede o jogo, mas também não
                // vira "ajuste aplicado": registra e segue sem o plano.
                oldPlan = null;
                if (journalSaved)
                {
                    // Só o desta partida sai; pendência antiga continua.
                    if (preExisting == null)
                        GameRestoreJournal.Clear(GameRestoreJournal.DefaultPath);
                    else
                        GameRestoreJournal.Save(
                            GameRestoreJournal.DefaultPath, preExisting);
                    journalSaved = false;
                }
                AppLog.Warn("jogos", "Falha ao aplicar o plano de alto desempenho do perfil.", ex);
                status("Não consegui aplicar o plano de alto desempenho; o jogo segue sem ele.");
              }
            }

            ct.ThrowIfCancellationRequested();
            // Exe gravado no perfil/biblioteca fora das cercas é
            // ignorado (busca na pasta assume), nunca executado.
            if (!string.IsNullOrWhiteSpace(p.ExePath) && !IsLaunchableExe(p.ExePath))
                AppLog.WarnOnce("jogos",
                    "Executável gravado no perfil recusado: só .exe local e absoluto é iniciado pelo Jogar.");
            if (!string.IsNullOrWhiteSpace(g.ExePath) && !IsLaunchableExe(g.ExePath))
                AppLog.WarnOnce("jogos",
                    "Executável gravado na biblioteca recusado: só .exe local e absoluto é iniciado pelo Jogar.");
            string? exe = (IsLaunchableExe(p.ExePath) ? p.ExePath : null)
                ?? (IsLaunchableExe(g.ExePath) ? g.ExePath : null)
                ?? ConfinedExe(await Task.Run(() => FindMainExe(g.InstallDir, g.Name), ct));
            if (exe == null && !g.IsSteam && g.LaunchUri == null
                && !string.IsNullOrWhiteSpace(g.InstallDir))
                AppLog.WarnOnce("jogos",
                    "Executável descoberto na pasta do jogo recusado ou ausente: só .exe local e absoluto é iniciado pelo Jogar.");
            if (exe != null && File.Exists(exe))
            {
                try { SetGpuPreference(exe, p.GpuHigh); } catch (Exception ex) { AppLog.Warn("jogos", "Falha ao aplicar preferência de GPU do perfil.", ex); }
                try { SetDisableFso(exe, p.DisableFso); } catch (Exception ex) { AppLog.Warn("jogos", "Falha ao aplicar otimização de tela cheia do perfil.", ex); }
            }

            if (p.Helpers.Any(h => !string.IsNullOrWhiteSpace(h.Path)
                    && (!IsLaunchableHelper(h.Path)
                        || (File.Exists(h.Path) && !HelperTargetOk(h.Path)))))
                AppLog.WarnOnce("jogos",
                    "Programa auxiliar do perfil recusado: só .exe/.bat/.cmd/.lnk locais e absolutos abrem junto com o jogo, e atalho só com alvo .exe local sem argumentos embutidos.");
            foreach (var h in p.Helpers.Where(h => IsLaunchableHelper(h.Path) && File.Exists(h.Path) && HelperTargetOk(h.Path)))
            {
                status($"Abrindo {Path.GetFileName(h.Path)}…");
                try
                {
                    var proc = Process.Start(new ProcessStartInfo(h.Path, h.Args) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(h.Path) ?? "" });
                    if (proc != null) helpers.Add((proc, h.CloseWithGame));
                }
                catch (Exception ex) { AppLog.Warn("jogos", "Falha ao abrir programa auxiliar do perfil.", ex); }
            }
            if (helpers.Any(h => h.Close))
            {
                try { SaveJournal(); }
                catch (Exception ex)
                {
                    // Auxiliar sem diário viraria órfão se o app fechar
                    // com o jogo aberto: fecha agora (falha fechada,
                    // como o plano de energia sem diário não ativa).
                    AppLog.Warn("jogos", "Falha ao gravar os auxiliares no diário de restauração do jogo; auxiliares fechados.", ex);
                    foreach (var (proc, close) in helpers)
                    {
                        if (!close) continue;
                        try
                        {
                            if (!proc.HasExited)
                            {
                                proc.CloseMainWindow();
                                Task exited = proc.WaitForExitAsync(CancellationToken.None);
                                if (await Task.WhenAny(exited,
                                        Task.Delay(1500, CancellationToken.None)) != exited)
                                    proc.Kill(entireProcessTree: true);
                            }
                        }
                        catch (Exception closeEx)
                        {
                            AppLog.Warn("jogos", "Falha ao fechar auxiliar sem diário de restauração.", closeEx);
                        }
                    }
                    status("Não consegui registrar os programas auxiliares; eles foram fechados e o jogo segue sem eles.");
                }
            }
            if (helpers.Count > 0) await Task.Delay(1500, ct);

            status($"Iniciando {g.Name}…");
            string args = (g.Args + " " + BuildArgs(p)).Trim();
            if (g.IsSteam)
            {
                string uri = GameLibrary.SteamLaunchUri(g.Id)
                    ?? throw new InvalidOperationException(
                        "Identificador Steam inválido; o jogo não foi iniciado.");
                Process.Start(new ProcessStartInfo(uri) { UseShellExecute = true })?.Dispose();
            }
            else if (g.LaunchUri != null) Process.Start(new ProcessStartInfo(g.LaunchUri) { UseShellExecute = true })?.Dispose();
            else if (exe != null)
            {
                if (args.Length == 0) Process.Start(ExternalProcess.ResolveSystemTool("explorer.exe"), $"\"{exe}\"")?.Dispose(); // abre sem privilégio de administrador
                else Process.Start(new ProcessStartInfo(exe, args) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(exe) ?? "" })?.Dispose();
            }
            else throw new InvalidOperationException("Não achei o executável deste jogo. Escolha o .exe na seção Desempenho.");

            // Espera o processo do jogo aparecer (até 3 min) e acompanha até fechar
            bool gameExact = false;
            for (int i = 0; i < 120 && game == null; i++)
            {
                await Task.Delay(1500, ct);
                (game, gameExact) = FindGameProcess(g.InstallDir, exe);
            }
            if (game == null) { outcome = "Não detectei o processo do jogo (ele pode ter demorado a abrir)."; return; }

            while (game != null)
            {
                try
                {
                    using ProcessModule? module = game.MainModule;
                    string? real = module?.FileName;
                    // Só aprende o .exe de correspondência exata (ou
                    // quando nenhum era conhecido): processo fraco da
                    // pasta pode ser launcher/anti-cheat e gravar ele
                    // no perfil quebrava os próximos acompanhamentos.
                    if (real != null && (gameExact || exe == null))
                        learnedExe(real);
                    if (ShouldApplyPriority(gameExact, exe))
                        game.PriorityClass = p.Priority switch { "high" => ProcessPriorityClass.High, "above" => ProcessPriorityClass.AboveNormal, _ => ProcessPriorityClass.Normal };
                }
                catch (Exception ex) { AppLog.Warn("jogos", "Falha ao identificar o processo do jogo ou aplicar a prioridade do perfil.", ex); }
                bool priorityApplied = ShouldApplyPriority(gameExact, exe);
                status(priorityApplied
                    ? $"{g.Name} em execução" + (p.Priority != "normal" ? $" · prioridade {(p.Priority == "high" ? "alta" : "acima do normal")}" : "") + "."
                    : $"{g.Name} iniciando: aguardando o processo do jogo aparecer para aplicar o perfil.");
                if (!gameExact && exe != null)
                {
                    // Fraco com exe conhecido: procura o exato em vez
                    // de esperar o launcher/anti-cheat fechar (ele
                    // pode ficar a sessão inteira).
                    bool adopted = false;
                    while (!game.HasExited)
                    {
                        await Task.Delay(3000, ct);
                        var (candidate, candidateExact) =
                            FindGameProcess(g.InstallDir, exe);
                        if (candidate != null && ShouldAdoptExact(
                                gameExact, candidateExact, game.Id, candidate.Id))
                        {
                            game.Dispose();
                            game = candidate;
                            gameExact = true;
                            adopted = true;
                            break;
                        }
                        candidate?.Dispose();
                    }
                    if (adopted) continue;
                }
                else
                {
                    try { await game.WaitForExitAsync(ct); }
                    catch (OperationCanceledException) { throw; }
                    catch (Exception ex) { AppLog.Warn("jogos", "Falha ao aguardar o encerramento do jogo.", ex); }
                }
                game.Dispose();
                game = null;
                // alguns jogos fecham um launcher e abrem o jogo de verdade: espera mais um pouco
                for (int i = 0; i < 6 && game == null; i++)
                {
                    await Task.Delay(1000, ct);
                    (game, gameExact) = FindGameProcess(g.InstallDir, exe);
                }
            }
            outcome = $"{g.Name} encerrado.";
        }
        catch (OperationCanceledException) { status("Acompanhamento cancelado."); }
        catch (Exception ex)
        {
            AppLog.Warn("jogos", "Falha ao iniciar/acompanhar o jogo do perfil.", ex);
            status("Falhou: " + UserErrorText.From(ex));
        }
        finally
        {
            // Restaurar roda mesmo após cancelamento (token nenhum) e
            // sem congelar a janela: espera assíncrona com teto.
            bool planRestored = oldPlan == null;
            if (oldPlan != null)
            {
                try
                {
                    await PowerCfgAsync($"/setactive {oldPlan}", CancellationToken.None);
                    planRestored = true;
                }
                catch (Exception ex) { AppLog.Warn("jogos", "Falha ao restaurar o plano de energia original após o jogo.", ex); }
            }
            bool helpersClosed = true;
            foreach (var (proc, close) in helpers)
            {
                try
                {
                    if (close && !proc.HasExited)
                    {
                        proc.CloseMainWindow();
                        Task exited = proc.WaitForExitAsync(CancellationToken.None);
                        // Árvore inteira: auxiliar .bat/.cmd é um cmd cujo
                        // filho real sobreviveria ao fechamento do jogo.
                        if (await Task.WhenAny(exited, Task.Delay(1500, CancellationToken.None)) != exited)
                        {
                            proc.Kill(entireProcessTree: true);
                            // Kill nao e prova: espera a saida com teto
                            // antes de dizer que o auxiliar fechou.
                            await Task.WhenAny(exited,
                                Task.Delay(1500, CancellationToken.None));
                        }
                    }
                    if (close && !proc.HasExited) helpersClosed = false;
                }
                catch (Exception ex)
                {
                    if (close) helpersClosed = false;
                    AppLog.Warn("jogos", "Falha ao fechar um programa auxiliar do perfil.", ex);
                }
                finally { proc.Dispose(); }
            }
            // Cancelar durante WaitForExitAsync não descartava o
            // Process do jogo (handle vazado a cada cancelamento).
            game?.Dispose();
            // Diário só some com tudo desfeito: plano restaurado E
            // auxiliares fechados. Auxiliar que resistiu fica
            // registrado para a abertura seguinte tentar de novo.
            if (journalSaved && planRestored && helpersClosed)
            {
                if (preExisting == null)
                    GameRestoreJournal.Clear(GameRestoreJournal.DefaultPath);
                else
                    GameRestoreJournal.Save(
                        GameRestoreJournal.DefaultPath, preExisting);
            }
            // Desfecho so depois de desfazer: antes, a tela afirmava
            // "ajustes desfeitos" e a restauracao ainda podia falhar.
            if (outcome != null)
                status(outcome + " " +
                    RestoreStatusText(planRestored, helpersClosed));
        }
    }

    /// <summary>Texto honesto da restauracao pos-jogo.</summary>
    internal static string RestoreStatusText(
        bool planRestored, bool helpersClosed) =>
        planRestored && helpersClosed
            ? "Ajustes temporários desfeitos."
            : !planRestored && !helpersClosed
                ? "Não consegui desfazer tudo: plano de energia e " +
                  "programas auxiliares seguem para a próxima abertura."
                : !planRestored
                    ? "Não consegui restaurar o plano de energia; " +
                      "a próxima abertura tenta de novo."
                    : "Um programa auxiliar não fechou; " +
                      "a próxima abertura tenta de novo.";

    private static long StartTicksUtc(Process p)
    {
        try { return p.StartTime.ToUniversalTime().Ticks; }
        catch (Exception ex)
        {
            AppLog.WarnOnce("jogos", "Início de processo ilegível ao conferir identidade do auxiliar.", ex);
            return 0;
        }
    }

    /// <summary>
    /// Abertura do app: desfaz o que um fechamento com o jogo aberto
    /// (ou queda de energia) deixou para trás — plano de energia de
    /// volta ao anterior (só se o atual ainda é o Alto desempenho do
    /// perfil) e auxiliares ainda abertos fechados por identidade.
    /// Sem diário, não faz nada. Falha mantém o diário para a próxima
    /// abertura; nada aqui impede o programa de abrir.
    /// </summary>
    private static Task? _recovery;
    private static readonly object _recoveryGate = new();

    /// <summary>Dispara a recuperação uma vez, na abertura do app.
    /// A trava (MF-NVML-INICIALIZACAO) impede duas aberturas simultâneas
    /// de dispararem a recuperação em duplicidade pelo ??= sem
    /// sincronização.</summary>
    public static void StartRecovery()
    {
        lock (_recoveryGate)
            _recovery ??= Task.Run(RecoverPendingRestoreAsync);
    }

    public static async Task RecoverPendingRestoreAsync()
    {
        try
        {
            GameRestorePending? pending =
                GameRestoreJournal.Load(GameRestoreJournal.DefaultPath);
            if (pending == null) return;
            AppLog.Info("jogos", "Restauração pendente do perfil de jogo encontrada; desfazendo o que ficou.");
            bool done = true;
            if (pending.OldPlan != null)
            {
                string? current = await ActiveSchemeAsync(CancellationToken.None);
                if (GameRestoreJournal.ShouldRestorePlan(
                        current, pending.OldPlan, HighPerformance))
                {
                    await PowerCfgAsync(
                        $"/setactive {pending.OldPlan}", CancellationToken.None);
                    AppLog.Info("jogos", "Plano de energia restaurado após fechamento com o jogo aberto.");
                }
                else if (current == null)
                {
                    // Sem ler o plano atual não dá para saber se ainda
                    // é o do perfil: mantém o diário e tenta depois.
                    done = false;
                    AppLog.Warn("jogos", "Plano de energia atual ilegível na recuperação; diário mantido.");
                }
            }
            foreach (GameHelperIdentity helper in pending.Helpers)
            {
                if (!await CloseHelperByIdentityAsync(helper)) done = false;
            }
            if (done) GameRestoreJournal.Clear(GameRestoreJournal.DefaultPath);
        }
        catch (Exception ex)
        {
            AppLog.Warn("jogos", "Falha ao desfazer a restauração pendente do perfil de jogo; diário mantido.", ex);
        }
    }

    /// <summary>Fecha o auxiliar só se ainda é o mesmo processo
    /// (PID+início+sessão+nome); já fechado ou PID reusado conta como
    /// resolvido, nunca fecha programa alheio.</summary>
    private static async Task<bool> CloseHelperByIdentityAsync(GameHelperIdentity helper)
    {
        Process? p = null;
        try
        {
            p = Process.GetProcessById(helper.Pid);
            int session;
            using (Process self = Process.GetCurrentProcess())
                session = self.SessionId;
            if (!Optimizer.MatchesIdentity(helper.Pid, helper.StartTicksUtc,
                    p.Id, StartTicksUtc(p), p.SessionId, session,
                    p.ProcessName, helper.Name))
                return true; // não é mais o auxiliar aberto pelo perfil
            if (p.HasExited) return true;
            p.CloseMainWindow();
            Task exited = p.WaitForExitAsync(CancellationToken.None);
            if (await Task.WhenAny(exited,
                    Task.Delay(1500, CancellationToken.None)) == exited)
                return true;
            p.Kill(entireProcessTree: true);
            return await Task.WhenAny(exited,
                Task.Delay(3000, CancellationToken.None)) == exited;
        }
        catch (ArgumentException)
        {
            return true; // processo já não existe
        }
        catch (Exception ex)
        {
            AppLog.Warn("jogos", "Falha ao fechar auxiliar do perfil na recuperação.", ex);
            return false;
        }
        finally { p?.Dispose(); }
    }
}
