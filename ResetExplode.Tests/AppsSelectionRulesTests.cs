using Xunit;

namespace ResetExplode.Tests;

public sealed class AppsSelectionRulesTests
{
    [Fact]
    public void ParadaDuranteInstalacao_NaoAfirmaQueNaoInstalou()
    {
        Assert.DoesNotContain("Não instalado", AppsSelectionRules.StoppedText);
        Assert.Contains("pode concluir", AppsSelectionRules.StoppedText);
        Assert.Contains("antes de começar", AppsSelectionRules.NotStartedText);
    }

    [Theory]
    [InlineData(true, false, true)]
    [InlineData(true, true, false)]
    [InlineData(false, false, false)]
    [InlineData(false, true, false)]
    public void PreSelected_SoSugeridoENaoInstalado(bool pre, bool inst, bool expected) =>
        Assert.Equal(expected, AppsSelectionRules.PreSelected(pre, inst));

    [Theory]
    [InlineData(true, false, true)]
    [InlineData(false, true, false)]
    [InlineData(true, true, false)]
    [InlineData(false, false, false)]
    public void InQueue_MarcadoENaoInstalado(bool sel, bool inst, bool expected) =>
        Assert.Equal(expected, AppsSelectionRules.InQueue(sel, inst));

    [Fact]
    public void SelectAll_SoQuemFalta() =>
        Assert.True(AppsSelectionRules.SelectAll(false) && !AppsSelectionRules.SelectAll(true));

    [Fact]
    public void ConflitoDeCompactadores()
    {
        Assert.True(AppsSelectionRules.HasCompressorConflict(
            new string?[] { "RARLab.WinRAR", "7zip.7zip" }));
        Assert.False(AppsSelectionRules.HasCompressorConflict(
            new string?[] { "RARLab.WinRAR", null, "Outro.App" }));
        Assert.False(AppsSelectionRules.HasCompressorConflict(Array.Empty<string?>()));
    }

    [Fact]
    public void SummaryEInitialStatus()
    {
        Assert.Equal("2 de 3 instalados.", AppsSelectionRules.Summary(
            2, 3, Array.Empty<string>(), false));
        Assert.Equal("1 de 3 instalados. Falharam: App A (veja o motivo na lista). Instalação interrompida.",
            AppsSelectionRules.Summary(1, 3, new[] { "App A" }, true));
        Assert.Contains("1 de 4 já instalados", AppsSelectionRules.InitialStatus(true, 1, 4));
        Assert.Contains("winget não foi encontrado", AppsSelectionRules.InitialStatus(false, 0, 4));
    }

    [Theory]
    [InlineData(0, 4, 0.0)]
    [InlineData(2, 4, 0.5)]
    [InlineData(4, 4, 1.0)]
    [InlineData(5, 4, 1.0)] // feito além do total satura em 100%
    [InlineData(-1, 4, 0.0)] // negativo satura em 0%
    [InlineData(1, 0, 0.0)]
    [InlineData(1, -2, 0.0)]
    public void ProgressFraction_SempreEntreZeroEUm(int done, int total, double expected) =>
        Assert.Equal(expected, AppsSelectionRules.ProgressFraction(done, total));
}
