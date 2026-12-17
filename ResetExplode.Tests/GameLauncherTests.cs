using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Lançador de jogos: montagem dos argumentos por engine e escolha do
/// executável principal na pasta. Não inicia jogo nem grava o registro.
/// </summary>
public sealed class GameLauncherTests
{
    [Fact]
    public void PickGameProcess_ExatoGanhaDoLauncherDaPasta()
    {
        var paths = new string?[]
        {
            @"C:\Jogos\X\launcher.exe", @"C:\Jogos\X\jogo.exe", null,
        };
        Assert.Equal((1, true),
            GameLauncher.PickGameProcess(paths, @"C:\Jogos\X", @"C:\Jogos\X\jogo.exe"));
        // Sem o exato aberto, o da pasta é fraco (não ensina perfil).
        Assert.Equal((0, false),
            GameLauncher.PickGameProcess(paths, @"C:\Jogos\X", @"C:\Jogos\X\outro.exe"));
        Assert.Equal((-1, false),
            GameLauncher.PickGameProcess(
                new string?[] { @"C:\Outro\jogo.exe" }, @"C:\Jogos\X", null));
    }

    [Fact]
    public void Fraco_TrocaParaExatoEPrioridadeSoNoCerto()
    {
        Assert.True(GameLauncher.ShouldAdoptExact(false, true, 10, 20));
        Assert.False(GameLauncher.ShouldAdoptExact(true, true, 10, 20));
        Assert.False(GameLauncher.ShouldAdoptExact(false, false, 10, 20));
        Assert.False(GameLauncher.ShouldAdoptExact(false, true, 10, 10));
        Assert.False(GameLauncher.ShouldAdoptExact(false, true, 10, 0));
        Assert.False(GameLauncher.ShouldAdoptExact(false, true, 10, -1));

        Assert.True(GameLauncher.ShouldApplyPriority(true, @"C:\Jogos\X\jogo.exe"));
        Assert.False(GameLauncher.ShouldApplyPriority(false, @"C:\Jogos\X\jogo.exe"));
        Assert.True(GameLauncher.ShouldApplyPriority(false, null));
        Assert.True(GameLauncher.ShouldApplyPriority(false, "  "));
    }

    [Theory]
    [InlineData("unity", "full", "1920x1080", 0, "-screen-fullscreen 1 -screen-width 1920 -screen-height 1080")]
    [InlineData("unity", "window", "default", 0, "-screen-fullscreen 0")]
    [InlineData("unity", "borderless", "1280x720", 0, "-popupwindow -screen-width 1280 -screen-height 720")]
    [InlineData("unreal", "full", "2560x1440", 0, "-fullscreen -ResX=2560 -ResY=1440")]
    [InlineData("unreal", "borderless", "default", 0, "-windowed")]
    [InlineData("source", "full", "1920x1080", 240, "-fullscreen -w 1920 -h 1080 -freq 240")]
    [InlineData("source", "borderless", "default", 0, "-windowed -noborder")]
    [InlineData("source", "default", "default", 0, "")]
    public void BuildArgs_PorEngine(string style, string winMode, string res, int hz, string expected)
    {
        var profile = new GameProfile { Style = style, WinMode = winMode, Res = res, Hz = hz };
        Assert.Equal(expected, GameLauncher.BuildArgs(profile));
    }

    [Fact]
    public void BuildArgs_ResolucaoInvalidaIgnoradaEExtraAnexado()
    {
        var profile = new GameProfile
        {
            Style = "source", WinMode = "full", Res = "1920X1080", Extra = "  -novid  ",
        };
        // "1920X1080" (X maiúsculo) não casa com o padrão: resolução fica de fora, sem quebrar.
        Assert.Equal("-fullscreen -novid", GameLauncher.BuildArgs(profile));
    }

    [Theory]
    [InlineData("99999999999999999999x1080")]
    [InlineData("1920x99999999999999999999")]
    [InlineData("1920x0")]
    [InlineData("0x1080")]
    public void BuildArgs_ResolucaoAbsurdaIgnoradaSemEstourar(string res)
    {
        var profile = new GameProfile { Style = "source", WinMode = "full", Res = res };
        Assert.Equal("-fullscreen", GameLauncher.BuildArgs(profile));
    }

    [Fact]
    public void FindMainExe_PrefereNomeParecidoComOJogo()
    {
        string dir = Directory.CreateDirectory(
            Path.Combine(Path.GetTempPath(), "reset-explode-test-" + Guid.NewGuid().ToString("N"))).FullName;
        try
        {
            File.WriteAllBytes(Path.Combine(dir, "MeuJogo.exe"), new byte[10]);
            File.WriteAllBytes(Path.Combine(dir, "outro.exe"), new byte[10000]);
            File.WriteAllBytes(Path.Combine(dir, "unins000.exe"), new byte[20000]);
            Assert.Equal(Path.Combine(dir, "MeuJogo.exe"), GameLauncher.FindMainExe(dir, "Meu Jogo"));
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    [Theory]
    [InlineData("CrashBandicoot.exe", false)] // "crash" solto apagava o jogo
    [InlineData("SpaceForce.exe", false)] // contém "cef" no meio
    [InlineData("Icefall.exe", false)]
    [InlineData("Pokemon.exe", false)]
    [InlineData("unins000.exe", true)]
    [InlineData("GameSetup.exe", true)]
    [InlineData("setup.exe", true)]
    [InlineData("EasyAntiCheat.exe", true)]
    [InlineData("CefSharp.BrowserSubprocess.exe", true)]
    [InlineData("GameCrashHandler.exe", true)]
    [InlineData("crash_handler.exe", true)]
    [InlineData("vc_redist.x64.exe", true)]
    [InlineData("notification_helper.exe", true)]
    public void IsIgnoredExe_PorPalavraInteira(string name, bool expected) =>
        Assert.Equal(expected, GameLauncher.IsIgnoredExe(name));

    [Fact]
    public void FindMainExe_AcentoECurtoNaoCasamErrado()
    {
        string dir = Directory.CreateDirectory(
            Path.Combine(Path.GetTempPath(), "reset-explode-test-" + Guid.NewGuid().ToString("N"))).FullName;
        try
        {
            // Acento removido, não apagado: Pokémon casa Pokemon.exe
            // mesmo havendo .exe maior sem relação.
            File.WriteAllBytes(Path.Combine(dir, "Pokemon.exe"), new byte[10]);
            File.WriteAllBytes(Path.Combine(dir, "outro.exe"), new byte[10000]);
            Assert.Equal(Path.Combine(dir, "Pokemon.exe"),
                GameLauncher.FindMainExe(dir, "Pokémon"));
            // Nome curto só casa exato: "F1" não pode escolher o
            // F1Manager maior; o F1.exe exato vence.
            File.WriteAllBytes(Path.Combine(dir, "F1.exe"), new byte[10]);
            File.WriteAllBytes(Path.Combine(dir, "F1Manager.exe"), new byte[20000]);
            Assert.Equal(Path.Combine(dir, "F1.exe"),
                GameLauncher.FindMainExe(dir, "F1"));
            // Jogo com "crash" no nome não é auxiliar.
            File.WriteAllBytes(Path.Combine(dir, "CrashBandicoot.exe"), new byte[10]);
            Assert.Equal(Path.Combine(dir, "CrashBandicoot.exe"),
                GameLauncher.FindMainExe(dir, "Crash Bandicoot"));
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    [Fact]
    public void FindMainExe_SemParecidoPegaOMaiorEIgorandoAuxiliares()
    {
        string dir = Directory.CreateDirectory(
            Path.Combine(Path.GetTempPath(), "reset-explode-test-" + Guid.NewGuid().ToString("N"))).FullName;
        try
        {
            File.WriteAllBytes(Path.Combine(dir, "pequeno.exe"), new byte[10]);
            File.WriteAllBytes(Path.Combine(dir, "grande.exe"), new byte[5000]);
            File.WriteAllBytes(Path.Combine(dir, "EasyAntiCheat.exe"), new byte[9000]);
            Assert.Equal(Path.Combine(dir, "grande.exe"), GameLauncher.FindMainExe(dir, "Jogo Sem Relação"));
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    [Fact]
    public void FindMainExe_PastaInexistenteOuVaziaRetornaNulo()
    {
        Assert.Null(GameLauncher.FindMainExe(
            Path.Combine(Path.GetTempPath(), "reset-explode-nao-existe-" + Guid.NewGuid().ToString("N")), "Jogo"));
    }

    [Fact]
    public void FindMainExe_TetoDeVarreduraZeroNaoProcura()
    {
        string dir = Directory.CreateDirectory(
            Path.Combine(Path.GetTempPath(), "reset-explode-test-" + Guid.NewGuid().ToString("N"))).FullName;
        try
        {
            File.WriteAllBytes(Path.Combine(dir, "MeuJogo.exe"), new byte[10]);
            Assert.Null(GameLauncher.FindMainExe(dir, "Meu Jogo", maxScan: 0));
            Assert.Null(GameLauncher.FindMainExe(dir, "Meu Jogo", maxScan: -1));
            Assert.Equal(Path.Combine(dir, "MeuJogo.exe"),
                GameLauncher.FindMainExe(dir, "Meu Jogo", maxScan: 10));
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    [Theory]
    [InlineData(@"C:\Jogos\MeuJogo.exe", true)]
    [InlineData(@"D:\Jogos\MEUJOGO.EXE", true)]
    [InlineData(@"C:\Jogos\atalho.bat", false)]
    [InlineData(@"C:\Jogos\script.ps1", false)]
    [InlineData(@"C:\Jogos\atalho.lnk", false)]
    [InlineData(@"C:\Jogos\pagina.url", false)]
    [InlineData(@"\\servidor\share\jogo.exe", false)]
    [InlineData("//servidor/share/jogo.exe", false)]
    [InlineData(@"Jogos\jogo.exe", false)]
    [InlineData(@"\jogo.exe", false)]
    [InlineData(@"C:jogo.exe", false)]
    [InlineData(@"C:\Jogos\jogo.exe.", false)]
    [InlineData(@"C:\Jogos\jogo.exe:oculto", false)]
    [InlineData(@"C:\Jogos\jogo.exe ", false)]
    [InlineData("a", false)]
    [InlineData("C:", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void IsLaunchableExe_SoExeLocalAbsoluto(string? path, bool expected) =>
        Assert.Equal(expected, GameLauncher.IsLaunchableExe(path));

    [Theory]
    [InlineData(@"C:\Ferramentas\monitor.exe", true)]
    [InlineData(@"C:\Ferramentas\abrir.bat", true)]
    [InlineData(@"C:\Ferramentas\abrir.cmd", true)]
    [InlineData(@"C:\Ferramentas\atalho.lnk", true)]
    [InlineData(@"C:\Ferramentas\script.ps1", false)]
    [InlineData(@"C:\Ferramentas\script.vbs", false)]
    [InlineData(@"C:\Ferramentas\instalador.msi", false)]
    [InlineData(@"\\servidor\share\monitor.exe", false)]
    [InlineData(@"monitor.exe", false)]
    [InlineData(null, false)]
    public void IsLaunchableHelper_SoExtensoesDoSeletor(string? path, bool expected) =>
        Assert.Equal(expected, GameLauncher.IsLaunchableHelper(path));

    [Theory]
    [InlineData(@"C:\Ferramentas\atalho.lnk", @"C:\Ferramentas\monitor.exe", "", true)]
    [InlineData(@"C:\Ferramentas\atalho.lnk", @"\\servidor\share\monitor.exe", "", false)]
    [InlineData(@"C:\Ferramentas\atalho.lnk", @"C:\Windows\System32\mshta.exe", "http://x", false)]
    [InlineData(@"C:\Ferramentas\atalho.lnk", @"C:\Ferramentas\monitor.exe", "-oculto", false)]
    [InlineData(@"C:\Ferramentas\atalho.lnk", null, null, false)]
    [InlineData(@"C:\Ferramentas\monitor.exe", null, null, true)]
    public void IsLaunchableHelperTarget_AtalhoSoComAlvoExeLocal(
        string helper, string? target, string? args, bool expected) =>
        Assert.Equal(expected,
            GameLauncher.IsLaunchableHelperTarget(helper, target, args));

    [Theory]
    [InlineData(@"C:\Jogos\MeuJogo.exe", @"C:\Jogos\MeuJogo.exe")]
    [InlineData(@"\\atacante\share\jogo.exe", null)]
    [InlineData(@"C:\Users\x\Downloads\jogo.bat", null)]
    [InlineData(null, null)]
    public void ConfinedExe_FallbackDaPastaPassaPelaMesmaCerca(
        string? found, string? expected) =>
        Assert.Equal(expected, GameLauncher.ConfinedExe(found));

    [Fact]
    public void RunAsync_NaoCongelaJanelaComPowerCfgSincrono()
    {
        string fonte = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "GameLauncher.cs"));
        Assert.DoesNotContain("ExternalProcess.Run(\"powercfg.exe\"", fonte);
        Assert.DoesNotContain("WaitForExit(1500)", fonte);
        Assert.Contains("PowerCfgAsync", fonte);
        Assert.Contains("Task.Run(() => FindMainExe", fonte);
    }

    [Fact]
    public void RunAsync_DiarioSoSomeComAuxiliaresFechados()
    {
        string fonte = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "GameLauncher.cs"));
        // Diário apagado com auxiliar aberto = órfão sem registro.
        Assert.Contains("journalSaved && planRestored && helpersClosed", fonte);
        Assert.Contains("auxiliares fechados", fonte);
        // Cancelamento descarta o Process do jogo; erro sem caminho.
        Assert.Contains("game?.Dispose()", fonte);
        Assert.DoesNotContain("status(\"Falhou: \" + ex.Message)", fonte);
    }

    [Fact]
    public void RestoreStatusText_SoAfirmaDesfeitoComTudoRestaurado()
    {
        Assert.Contains("desfeitos",
            GameLauncher.RestoreStatusText(true, true));
        Assert.Contains("Não consegui restaurar o plano",
            GameLauncher.RestoreStatusText(false, true));
        Assert.Contains("não fechou",
            GameLauncher.RestoreStatusText(true, false));
        Assert.Contains("Não consegui desfazer tudo",
            GameLauncher.RestoreStatusText(false, false));
    }
}
