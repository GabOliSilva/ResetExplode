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
}
