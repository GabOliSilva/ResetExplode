using Xunit;

namespace ResetExplode.Tests;

/// <summary>Página oficial só https absoluto sem credencial.</summary>
public sealed class OfficialUrlTests
{
    [Theory]
    [InlineData("https://www.nvidia.com/drivers", true)]
    [InlineData(" https://example.com/pagina ", true)]
    [InlineData("http://example.com", false)]
    [InlineData("file:///C:/Windows/System32/calc.exe", false)]
    [InlineData("ms-windows-store://pdp", false)]
    [InlineData("https://usuario:senha@example.com", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    [InlineData("example.com", false)]
    public void IsAllowed_SoHttpsSemCredencial(string? url, bool expected) =>
        Assert.Equal(expected, OfficialUrl.IsAllowed(url));

    [Fact]
    public void FormatLine_MensagemGiganteLimitadaSemCaminho()
    {
        string message = @"falha em C:\Users\gabriel\arquivo.txt " +
            new string('a', 1_000_000);
        string line = AppLog.FormatLine(DateTimeOffset.UtcNow, "WARN",
            "teste", message, null);
        Assert.True(line.Length <= 2001);
        Assert.DoesNotContain("gabriel", line, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Plan_ElevadoAbrePeloExplorerSemHerdarAdministrador()
    {
        var plan = OfficialUrl.Plan(
            "https://www.nvidia.com/drivers", elevated: true,
            @"C:\Windows\explorer.exe");
        Assert.NotNull(plan);
        Assert.Equal(@"C:\Windows\explorer.exe", plan!.Value.FileName);
        Assert.Equal("\"https://www.nvidia.com/drivers\"", plan.Value.Arguments);
        Assert.False(plan.Value.UseShellExecute);

        var normal = OfficialUrl.Plan(
            "https://www.nvidia.com/drivers", elevated: false,
            @"C:\Windows\explorer.exe");
        Assert.Equal(("https://www.nvidia.com/drivers", "", true), normal!.Value);
    }

    [Theory]
    [InlineData("https://example.com/\"calc")]
    [InlineData("https://example.com/a b")]
    [InlineData("http://example.com")]
    [InlineData("file:///C:/Windows/System32/calc.exe")]
    [InlineData(null)]
    public void Plan_RecusaUrlInsegura(string? url) =>
        Assert.Null(OfficialUrl.Plan(url, elevated: true, @"C:\Windows\explorer.exe"));
}
