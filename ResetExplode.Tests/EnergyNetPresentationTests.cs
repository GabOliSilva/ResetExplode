using System.Globalization;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>Apresentação pura de Energia, Rede e tema.</summary>
public sealed class EnergyNetPresentationTests
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    private static readonly DateTime When = new(2026, 12, 13, 8, 5, 9);

    [Fact]
    public void Energia_BateriaEStatus()
    {
        Assert.False(EnergyNetPresentation.HasBattery(0));
        Assert.False(EnergyNetPresentation.HasBattery(1));
        Assert.True(EnergyNetPresentation.HasBattery(2));
        Assert.Equal("Nenhuma bateria (PC de mesa) · lido às 08:05:09",
            EnergyNetPresentation.EnergyStatus(1, When, Inv));
        Assert.Equal("Bateria detectada · lido às 08:05:09",
            EnergyNetPresentation.EnergyStatus(3, When, Inv));
        // WMI falhando não é PC de mesa; bateria lida vence a falha parcial.
        Assert.Equal("Não foi possível verificar a bateria · lido às 08:05:09",
            EnergyNetPresentation.EnergyStatus(1, When, Inv, batteryReadFailed: true));
        Assert.Equal("Bateria detectada · lido às 08:05:09",
            EnergyNetPresentation.EnergyStatus(2, When, Inv, batteryReadFailed: true));
    }

    [Fact]
    public void Energia_EstadoVazioSoSemCartaoETextoPorFase()
    {
        Assert.True(EnergyNetPresentation.ShowEnergyEmpty(0));
        Assert.True(EnergyNetPresentation.ShowEnergyEmpty(-1));
        Assert.False(EnergyNetPresentation.ShowEnergyEmpty(1));
        Assert.False(EnergyNetPresentation.ShowEnergyEmpty(3));
        Assert.Contains("Lendo bateria e energia", EnergyNetPresentation.EnergyEmptyText(reading: true));
        Assert.Contains("ATUALIZAR", EnergyNetPresentation.EnergyEmptyText(reading: false));
        Assert.NotEqual(EnergyNetPresentation.EnergyEmptyText(reading: true),
            EnergyNetPresentation.EnergyEmptyText(reading: false));
    }

    [Fact]
    public void Rede_ProgressoEConclusao()
    {
        Assert.Equal(0, EnergyNetPresentation.ClampFraction(double.NaN));
        Assert.Equal(0, EnergyNetPresentation.ClampFraction(-0.5));
        Assert.Equal(1, EnergyNetPresentation.ClampFraction(1.5));
        Assert.Equal(0.5, EnergyNetPresentation.ClampFraction(0.5));
        Assert.Equal("Concluído às 08:05:09. O resultado entra no relatório exportado.",
            EnergyNetPresentation.NetCompleted(When, Inv));
    }

    [Fact]
    public void Tema_IconeDicaELogoApontamParaODestino()
    {
        Assert.Equal("\uE708", EnergyNetPresentation.ThemeIcon(true));
        Assert.Equal("\uE706", EnergyNetPresentation.ThemeIcon(false));
        Assert.Equal("Modo escuro", EnergyNetPresentation.ThemeTooltip(true));
        Assert.Equal("Modo claro", EnergyNetPresentation.ThemeTooltip(false));
        Assert.EndsWith("logo-dark.png", EnergyNetPresentation.ThemeLogoUri(true));
        Assert.EndsWith("/logo.png", EnergyNetPresentation.ThemeLogoUri(false));
    }

    [Fact]
    public void NomesAcessiveisDeTemaEJanelaDizemAAcao()
    {
        Assert.Equal("Usar tema claro", EnergyNetPresentation.ThemeAccessibleName(light: false));
        Assert.Equal("Usar tema escuro", EnergyNetPresentation.ThemeAccessibleName(light: true));
        Assert.Equal("Maximizar janela", EnergyNetPresentation.MaximizeAccessibleName(maximized: false));
        Assert.Equal("Restaurar janela", EnergyNetPresentation.MaximizeAccessibleName(maximized: true));
    }
}
