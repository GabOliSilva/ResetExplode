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

    private static readonly string[] IgnoredExe =
        { "unins", "crash", "redist", "vc_", "vcredist", "dxsetup", "dotnet", "easyanticheat", "beservice", "cef", "setup", "uninstall", "launcher_helper", "notification" };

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
                if (!IgnoredExe.Any(i => f.Name.Contains(i, StringComparison.OrdinalIgnoreCase)))
                    exes.Add(f);
            }
            if (exes.Count == 0) return null;
            string norm = Regex.Replace(gameName.ToLowerInvariant(), "[^a-z0-9]", "");
            var match = exes.Where(f => { string n = Regex.Replace(Path.GetFileNameWithoutExtension(f.Name).ToLowerInvariant(), "[^a-z0-9]", ""); return n.Length >= 3 && (norm.Contains(n, StringComparison.Ordinal) || n.Contains(norm, StringComparison.Ordinal)); })
                            .OrderByDescending(f => f.Length).FirstOrDefault();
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

    private static Process? FindGameProcess(string dir, string? exe)
    {
        Process? found = null;
        foreach (var pr in Process.GetProcesses())
        {
            bool keep = false;
            try
            {
                using ProcessModule? module = pr.MainModule;
                string? path = module?.FileName;
                if (found == null && path != null &&
                    ((exe != null && path.Equals(exe, StringComparison.OrdinalIgnoreCase)) || path.StartsWith(dir.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase)))
                { found = pr; keep = true; }
            }
            catch { } // sonda por processo: acesso negado é esperado na maioria
            if (!keep) pr.Dispose();
        }
        return found;
    }

    /// <summary>
    /// Aplica o perfil, inicia o jogo e acompanha o processo até ele fechar. Ao terminar (ou cancelar) desfaz o que for temporário.
    /// <paramref name="learnedExe"/> é chamado quando o .exe real do jogo é descoberto.
    /// </summary>
    public static async Task RunAsync(LibGame g, GameProfile p, Action<string> status, Action<string> learnedExe, CancellationToken ct)
    {
        string? oldPlan = null;
        var helpers = new List<(Process Proc, bool Close)>();
        try
        {
            status("Aplicando o perfil…");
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
                AppLog.Warn("jogos", "Falha ao aplicar o plano de alto desempenho do perfil.", ex);
                status("Não consegui aplicar o plano de alto desempenho; o jogo segue sem ele.");
              }
            }

            ct.ThrowIfCancellationRequested();
            string? exe = p.ExePath ?? g.ExePath ??
                await Task.Run(() => FindMainExe(g.InstallDir, g.Name), ct);
            if (exe != null && File.Exists(exe))
            {
                try { SetGpuPreference(exe, p.GpuHigh); } catch (Exception ex) { AppLog.Warn("jogos", "Falha ao aplicar preferência de GPU do perfil.", ex); }
                try { SetDisableFso(exe, p.DisableFso); } catch (Exception ex) { AppLog.Warn("jogos", "Falha ao aplicar otimização de tela cheia do perfil.", ex); }
            }

            foreach (var h in p.Helpers.Where(h => File.Exists(h.Path)))
            {
                status($"Abrindo {Path.GetFileName(h.Path)}…");
                try
                {
                    var proc = Process.Start(new ProcessStartInfo(h.Path, h.Args) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(h.Path) ?? "" });
                    if (proc != null) helpers.Add((proc, h.CloseWithGame));
                }
                catch (Exception ex) { AppLog.Warn("jogos", "Falha ao abrir programa auxiliar do perfil.", ex); }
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
            Process? game = null;
            for (int i = 0; i < 120 && game == null; i++)
            {
                await Task.Delay(1500, ct);
                game = FindGameProcess(g.InstallDir, p.ExePath ?? g.ExePath);
            }
            if (game == null) { status("Não detectei o processo do jogo (ele pode ter demorado a abrir). Os ajustes continuam aplicados."); return; }

            while (game != null)
            {
                try
                {
                    using ProcessModule? module = game.MainModule;
                    string? real = module?.FileName;
                    if (real != null) { learnedExe(real); }
                    game.PriorityClass = p.Priority switch { "high" => ProcessPriorityClass.High, "above" => ProcessPriorityClass.AboveNormal, _ => ProcessPriorityClass.Normal };
                }
                catch (Exception ex) { AppLog.Warn("jogos", "Falha ao identificar o processo do jogo ou aplicar a prioridade do perfil.", ex); }
                status($"{g.Name} em execução" + (p.Priority != "normal" ? $" · prioridade {(p.Priority == "high" ? "alta" : "acima do normal")}" : "") + ".");
                try { await game.WaitForExitAsync(ct); }
                catch (OperationCanceledException) { throw; }
                catch (Exception ex) { AppLog.Warn("jogos", "Falha ao aguardar o encerramento do jogo.", ex); }
                game.Dispose();
                game = null;
                // alguns jogos fecham um launcher e abrem o jogo de verdade: espera mais um pouco
                for (int i = 0; i < 6 && game == null; i++)
                {
                    await Task.Delay(1000, ct);
                    game = FindGameProcess(g.InstallDir, p.ExePath ?? g.ExePath);
                }
            }
            status($"{g.Name} encerrado. Ajustes temporários desfeitos.");
        }
        catch (OperationCanceledException) { status("Acompanhamento cancelado."); }
        catch (Exception ex) { status("Falhou: " + ex.Message); }
        finally
        {
            // Restaurar roda mesmo após cancelamento (token nenhum) e
            // sem congelar a janela: espera assíncrona com teto.
            if (oldPlan != null)
            {
                try { await PowerCfgAsync($"/setactive {oldPlan}", CancellationToken.None); }
                catch (Exception ex) { AppLog.Warn("jogos", "Falha ao restaurar o plano de energia original após o jogo.", ex); }
            }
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
                            proc.Kill(entireProcessTree: true);
                    }
                }
                catch (Exception ex) { AppLog.Warn("jogos", "Falha ao fechar um programa auxiliar do perfil.", ex); }
                finally { proc.Dispose(); }
            }
        }
    }
}
