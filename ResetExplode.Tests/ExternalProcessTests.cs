using System.Reflection;
using System.Runtime.InteropServices;
using Xunit;

namespace ResetExplode.Tests;

public sealed class ExternalProcessTests
{
    [Fact]
    public async Task RunAsync_CapturaSaidaEErro()
    {
        ExternalProcessResult result = await ExternalProcess.RunAsync(
            "cmd.exe", "/c echo saida & echo erro 1>&2", TimeSpan.FromSeconds(10));
        Assert.Equal(0, result.ExitCode);
        Assert.Contains("saida", result.Output);
        Assert.Contains("erro", result.Error);
        Assert.False(result.TimedOut);
    }

    [Fact]
    public async Task RunAsync_LimitaSaidaGuardada()
    {
        ExternalProcessResult result = await ExternalProcess.RunAsync(
            "cmd.exe",
            "/c for /L %i in (1,1,200) do @echo xxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxx",
            TimeSpan.FromSeconds(10), maxOutputChars: 100);
        Assert.Equal(0, result.ExitCode);
        Assert.Equal(100, result.Output.Length);
        Assert.True(result.Truncated);
    }

    [Fact]
    public async Task RunAsync_TimeoutMataProcesso()
    {
        ExternalProcessResult result = await ExternalProcess.RunAsync(
            "powershell.exe",
            "-NoProfile -NonInteractive -Command \"Start-Sleep -Seconds 30\"",
            TimeSpan.FromMilliseconds(300));
        Assert.True(result.TimedOut);
        // Morte da árvore confirmada: só assim "encerrado" é verdade.
        Assert.True(result.KillConfirmed);
    }

    [Fact]
    public void TimeoutText_SoAfirmaEncerradoComProva()
    {
        Assert.Equal("O winget demorou demais e foi encerrado.",
            ExternalProcess.TimeoutText("O winget", killConfirmed: true));
        string semProva = ExternalProcess.TimeoutText("O winget", killConfirmed: false);
        Assert.Contains("não foi confirmado", semProva);
        Assert.DoesNotContain("foi encerrado.", semProva);
    }

    [Fact]
    public async Task RunAsync_CancelamentoCarregaProvaDeEncerramento()
    {
        using var cts = new CancellationTokenSource();
        Task<ExternalProcessResult> run = ExternalProcess.RunAsync(
            "powershell.exe",
            "-NoProfile -NonInteractive -Command \"Start-Sleep -Seconds 30\"",
            TimeSpan.FromSeconds(60), ct: cts.Token);
        cts.CancelAfter(TimeSpan.FromMilliseconds(300));
        // Continua sendo OperationCanceledException para os chamadores,
        // mas a prova de encerramento nao se perde no cancelamento.
        var ex = await Assert.ThrowsAsync<ExternalProcessCanceledException>(() => run);
        Assert.True(ex.KillConfirmed);
        Assert.IsAssignableFrom<OperationCanceledException>(ex);
    }

    [Fact]
    public void CancelText_SoAfirmaEncerradoComProva()
    {
        Assert.Equal("A verificação foi cancelado e o processo foi encerrado.",
            ExternalProcess.CancelText("A verificação", killConfirmed: true));
        string semProva = ExternalProcess.CancelText("A verificação", killConfirmed: false);
        Assert.Contains("não foi confirmado", semProva);
        Assert.DoesNotContain("foi encerrado.", semProva);
    }

    [Theory]
    [InlineData("cmd.exe", "cmd.exe")]
    [InlineData("PNPUTIL.EXE", "pnputil.exe")]
    [InlineData("powercfg.exe", "powercfg.exe")]
    public void ResolveSystemTool_FerramentaConhecidaVaiParaSystem32(string nome, string esperado)
    {
        string resolvido = ExternalProcess.ResolveSystemTool(nome, @"C:\Windows\System32");
        Assert.Equal(Path.Combine(@"C:\Windows\System32", esperado), resolvido);
    }

    [Fact]
    public void ResolveSystemTool_PowershellEExplorerNosLugaresCertos()
    {
        Assert.Equal(
            Path.Combine(@"C:\Windows\System32", "WindowsPowerShell", "v1.0", "powershell.exe"),
            ExternalProcess.ResolveSystemTool("powershell.exe", @"C:\Windows\System32"));
        Assert.Equal(
            Path.Combine(@"C:\Windows", "explorer.exe"),
            ExternalProcess.ResolveSystemTool("explorer.exe", @"C:\Windows\System32"));
    }

    [Fact]
    public void ResolveSystemTool_AbsolutoPassaEDesconhecidoRecusa()
    {
        Assert.Equal(@"C:\Ferramentas\winget.exe",
            ExternalProcess.ResolveSystemTool(@"C:\Ferramentas\winget.exe", @"C:\Windows\System32"));
        Assert.Throws<InvalidOperationException>(() =>
            ExternalProcess.ResolveSystemTool("desconhecido.exe", @"C:\Windows\System32"));
        Assert.Throws<InvalidOperationException>(() =>
            ExternalProcess.ResolveSystemTool(@"sub\cmd.exe", @"C:\Windows\System32"));
    }

    [Fact]
    public void PInvoke_SoProcuraDllEmSystem32()
    {
        var atributo = typeof(App).Assembly
            .GetCustomAttribute<DefaultDllImportSearchPathsAttribute>();
        Assert.NotNull(atributo);
        Assert.Equal(DllImportSearchPath.System32, atributo!.Paths);
    }

    [Fact]
    public void Fonte_SaidaRedirecionadaSoNoRunner()
    {
        string root = GuardasContencaoTests.RaizPublica();
        foreach (string file in Directory.GetFiles(root, "*.cs", SearchOption.TopDirectoryOnly))
        {
            if (Path.GetFileName(file) == "ExternalProcess.cs") continue;
            Assert.DoesNotContain("RedirectStandardOutput", File.ReadAllText(file));
        }
    }
    [Fact]
    public void Fonte_DrenoTemTetoAposEncerrar()
    {
        string fonte = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "ExternalProcess.cs"));
        Assert.Contains("DrainWithCapAsync", fonte);
        Assert.DoesNotContain("await Task.WhenAll(drainOut, drainErr);", fonte);
    }

    [Fact]
    public async Task RunAsync_TimeoutInvalidoNaoIniciaProcesso()
    {
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            ExternalProcess.RunAsync(
                "cmd.exe", "/c echo nao-deve-rodar", TimeSpan.FromSeconds(-2)));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            ExternalProcess.RunAsync(
                "cmd.exe", "/c echo nao-deve-rodar", TimeSpan.FromDays(60)));
    }

    [Fact]
    public async Task RunAsync_CallbackDeLinhaQueLancaNaoMataDreno()
    {
        ExternalProcessResult result = await ExternalProcess.RunAsync(
            "cmd.exe", "/c echo um & echo dois", TimeSpan.FromSeconds(10),
            onOutputLine: _ => throw new InvalidOperationException("callback"));
        Assert.Equal(0, result.ExitCode);
        Assert.Contains("dois", result.Output);
    }

    [Fact]
    public void Fonte_EsperaPosKillTemTeto()
    {
        string fonte = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "ExternalProcess.cs"));
        Assert.DoesNotContain(
            "await process.WaitForExitAsync(CancellationToken.None);", fonte);
    }
}

