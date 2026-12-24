using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Revalidação de 2026-12-24, defeito 3 da revisão das capturas
/// (nomes de grupo quebrados): em Sensores, os grupos dos módulos
/// de memória aparecem como "Kingston - (#0)" e "- (#1)" — o
/// segundo sem nome nenhum, um traço solto por título.
/// Causa com evidência: o título do grupo é o nome cru do hardware
/// do LibreHardwareMonitor passado direto por
/// SensorRow.HardwareDisplayNameFor; os módulos chegam da
/// biblioteca como "Fabricante - (#N)", e "- (#N)" quando o
/// fabricante não foi lido.
/// Correção: o ordinal vira sufixo limpo ("Kingston (#0)") e o
/// módulo sem fabricante ganha o nome honesto da categoria
/// ("Módulo de memória (#1)") — nunca o traço solto.
/// </summary>
public sealed class RevalidacaoGrupoMemoriaGuardTests
{
    [Theory]
    [InlineData("Kingston - (#0)", "Kingston (#0)")]
    [InlineData("Kingston - (#1)", "Kingston (#1)")]
    [InlineData("- (#1)", "Módulo de memória (#1)")]
    [InlineData("- (#0)", "Módulo de memória (#0)")]
    public void ModuloDeMemoria_OrdinalComoSufixoLimpo(
        string hardware, string esperado) =>
        Assert.Equal(esperado, SensorRow.HardwareDisplayNameFor(hardware));

    [Theory]
    [InlineData("Memory", "Memória RAM")]
    [InlineData("Total Memory", "Memória RAM")]
    [InlineData("Virtual Memory", "Memória virtual")]
    [InlineData("Radeon RX 570 Series", "Radeon RX 570 Series")]
    [InlineData("AMD Ryzen 5 3600", "AMD Ryzen 5 3600")]
    [InlineData(null, "Hardware")]
    [InlineData("", "Hardware")]
    [InlineData("   ", "Hardware")]
    public void DemaisHardwares_TituloIntacto(
        string? hardware, string esperado) =>
        Assert.Equal(esperado, SensorRow.HardwareDisplayNameFor(hardware));
}
