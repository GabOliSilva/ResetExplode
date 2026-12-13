using Xunit;

namespace ResetExplode.Tests;

public sealed class PrivilegeTests
{
    [Fact]
    public void Decide_SoPermiteQuandoElevado()
    {
        Assert.Equal(ElevationDecision.Allowed, Privilege.Decide(isElevated: true));
        Assert.Equal(ElevationDecision.NeedsElevation, Privilege.Decide(isElevated: false));
    }

    [Fact]
    public void Relancamento_IdaEVoltaParaTodasAsAcoes()
    {
        foreach (AdminAction action in Enum.GetValues<AdminAction>())
        {
            string arg = Privilege.RelaunchArgument(action);
            Assert.Equal(action, Privilege.ParseRelaunchAction(new[] { arg }));
            Assert.False(string.IsNullOrWhiteSpace(Privilege.Describe(action)));
        }
    }

    [Fact]
    public void Tokens_SaoUnicos()
    {
        string[] tokens = Enum.GetValues<AdminAction>().Select(Privilege.Token).ToArray();
        Assert.Equal(tokens.Length, tokens.Distinct(StringComparer.Ordinal).Count());
    }

    [Theory]
    [InlineData("")]
    [InlineData("--admin-action=")]
    [InlineData("--admin-action=desconhecida")]
    [InlineData("--admin-action=APPLY-ADMIN-TWEAK")]
    [InlineData("--admin-action=apply-admin-tweak ")]
    [InlineData("apply-admin-tweak")]
    public void Parse_RejeitaTokenForaDaListaFechada(string arg)
    {
        Assert.Null(Privilege.ParseRelaunchAction(new[] { arg }));
    }

    [Fact]
    public void Parse_RejeitaArgumentosExtrasOuDuplicados()
    {
        string valido = Privilege.RelaunchArgument(AdminAction.RestoreTweaks);
        Assert.Null(Privilege.ParseRelaunchAction(Array.Empty<string>()));
        Assert.Null(Privilege.ParseRelaunchAction(new[] { valido, valido }));
        Assert.Null(Privilege.ParseRelaunchAction(new[] { valido, "--outro" }));
    }

    [Fact]
    public void BuildRelaunch_SoProprioExecutavelComRunasETokenTipado()
    {
        var psi = Privilege.BuildRelaunchStartInfo(@"C:\Apps\ResetExplode.exe", AdminAction.FreeComNumbers);
        Assert.Equal(@"C:\Apps\ResetExplode.exe", psi.FileName);
        Assert.Equal("runas", psi.Verb);
        Assert.True(psi.UseShellExecute);
        Assert.Equal("--admin-action=free-com-numbers", psi.Arguments);
    }

    [Fact]
    public void BuildRelaunch_SemExecutavelFalhaFechado()
    {
        Assert.Throws<InvalidOperationException>(
            () => Privilege.BuildRelaunchStartInfo("", AdminAction.RestoreTweaks));
    }
}
