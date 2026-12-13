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
}
