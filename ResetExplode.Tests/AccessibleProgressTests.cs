using Xunit;

namespace ResetExplode.Tests;

/// <summary>Progresso acessível: fração interna para percentual consultável.</summary>
public sealed class AccessibleProgressTests
{
    [Theory]
    [InlineData(0, 0)]
    [InlineData(0.25, 25)]
    [InlineData(0.5, 50)]
    [InlineData(1, 100)]
    [InlineData(-0.5, 0)]
    [InlineData(1.5, 100)]
    public void Percentual_ConverteELimita(double fraction, double expected) =>
        Assert.Equal(expected, AccessibleProgress.Percent(fraction));

    [Fact]
    public void Percentual_ValoresNaoFinitosSaoSeguros()
    {
        Assert.Equal(0, AccessibleProgress.Percent(double.NaN));
        Assert.Equal(100, AccessibleProgress.Percent(double.PositiveInfinity));
        Assert.Equal(0, AccessibleProgress.Percent(double.NegativeInfinity));
    }

    [Fact]
    public void NomeDaAcao_AcompanhaOEstado()
    {
        Assert.Equal("INICIAR benchmark de CPU",
            AccessibleProgress.ActionName("INICIAR benchmark de CPU", "PARAR benchmark de CPU", false));
        Assert.Equal("PARAR benchmark de CPU",
            AccessibleProgress.ActionName("INICIAR benchmark de CPU", "PARAR benchmark de CPU", true));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(0.24, 0)]
    [InlineData(0.25, 25)]
    [InlineData(0.74, 50)]
    [InlineData(0.99, 75)]
    [InlineData(1, 100)]
    [InlineData(double.NaN, 0)]
    public void Marco_Quartos(double fraction, int expected) =>
        Assert.Equal(expected, AccessibleProgress.Milestone(fraction));

    [Fact]
    public void Anuncio_SoEmMarcoNovoSemSpam()
    {
        Assert.False(AccessibleProgress.ShouldAnnounce(0, 0.10));
        Assert.True(AccessibleProgress.ShouldAnnounce(0, 0.30));
        Assert.False(AccessibleProgress.ShouldAnnounce(25, 0.30));
        Assert.False(AccessibleProgress.ShouldAnnounce(25, 0.10)); // regressão não anuncia
        Assert.False(AccessibleProgress.ShouldAnnounce(75, 1.0));  // fim é texto terminal
        Assert.Equal("Instalação de aplicativos: 50% concluído.",
            AccessibleProgress.AnnouncementText("Instalação de aplicativos", 0.62));
    }
}
