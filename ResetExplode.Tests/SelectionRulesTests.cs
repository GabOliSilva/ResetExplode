using Xunit;

namespace ResetExplode.Tests;

/// <summary>Argumentos extras do launcher e regras de seleção de apps.</summary>
public sealed class SelectionRulesTests
{
    [Theory]
    [InlineData("", "-novid", "-novid")]
    [InlineData(null, "-novid", "-novid")]
    [InlineData("-high", "-novid", "-high -novid")]
    [InlineData("  -high  ", "-novid", "-high -novid")]
    [InlineData("-novid", "-novid", "-novid")]
    [InlineData("-NOVID -high", "-novid", "-NOVID -high")]
    [InlineData("-novid2", "-novid", "-novid2 -novid")]       // trecho não bloqueia
    [InlineData("+fps_max 01", "+fps_max 0", "+fps_max 01 +fps_max 0")]
    [InlineData("+fps_max", "+fps_max 0", "+fps_max +fps_max 0")]
    [InlineData("-high +fps_max 0", "+fps_max 0", "-high +fps_max 0")]
    [InlineData("-high", "", "-high")]
    [InlineData("-high", null, "-high")]
    public void AppendToken_SemDuplicar(string? current, string? token, string expected) =>
        Assert.Equal(expected, LaunchExtraArgs.AppendToken(current, token));

    [Fact]
    public void ContainsToken_Sequencia()
    {
        Assert.True(LaunchExtraArgs.ContainsToken("-a  +fps_max   0 -b", "+fps_max 0"));
        Assert.False(LaunchExtraArgs.ContainsToken("+fps_max -a 0", "+fps_max 0"));
        Assert.False(LaunchExtraArgs.ContainsToken(null, "-novid"));
    }

    [Theory]
    [InlineData(true, false, true)]
    [InlineData(true, true, false)]
    [InlineData(false, false, false)]
    [InlineData(false, true, false)]
    public void PreSelected_Matriz(bool preSelect, bool installed, bool expected) =>
        Assert.Equal(expected, AppsSelectionRules.PreSelected(preSelect, installed));

    [Fact]
    public void HasCompressorConflict_Ambos()
    {
        Assert.True(AppsSelectionRules.HasCompressorConflict(
            new string?[] { "RARLab.WinRAR", "7zip.7zip" }));
        Assert.False(AppsSelectionRules.HasCompressorConflict(new string?[] { "RARLab.WinRAR" }));
        Assert.False(AppsSelectionRules.HasCompressorConflict(new string?[] { "7zip.7zip", null }));
        Assert.False(AppsSelectionRules.HasCompressorConflict(Array.Empty<string?>()));
    }

    [Fact]
    public void TextosDeEstadoEResumo()
    {
        // Emenda S14 (D-S14-3): InitialStatus em caixa-sentença, como o botão.
        Assert.Equal("3 de 20 já instalados. Marque o que quer e clique em Instalar selecionados.",
                     AppsSelectionRules.InitialStatus(true, 3, 20));
        Assert.StartsWith("O winget não foi encontrado.",
                          AppsSelectionRules.InitialStatus(false, 0, 20));
        Assert.Equal("2 de 2 instalados.",
                     AppsSelectionRules.Summary(2, 2, new List<string>(), false));
        Assert.Equal("1 de 3 instalados. Falharam: A, B (veja o motivo na lista). Instalação interrompida.",
                     AppsSelectionRules.Summary(1, 3, new List<string> { "A", "B" }, true));
    }

    [Fact]
    public void FilaEProgresso()
    {
        Assert.True(AppsSelectionRules.SelectAll(false));
        Assert.False(AppsSelectionRules.SelectAll(true));
        Assert.True(AppsSelectionRules.InQueue(true, false));
        Assert.False(AppsSelectionRules.InQueue(true, true));
        Assert.Contains("2 de 5", AppsSelectionRules.InstallingStatus("App", 2, 5));
        Assert.Equal(0.4, AppsSelectionRules.ProgressFraction(2, 5));
        Assert.Equal(0, AppsSelectionRules.ProgressFraction(0, 0));
    }
}

