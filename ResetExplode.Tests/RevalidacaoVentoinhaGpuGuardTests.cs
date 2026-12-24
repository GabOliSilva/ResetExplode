using LibreHardwareMonitor.Hardware;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Revalidação de 2026-12-24, defeito 4 da revisão das capturas
/// ("Ventoinha da GPU" duplicado): em Sensores e em Componentes há
/// dois cartões "Ventoinha da GPU" lado a lado — um em RPM
/// (SensorType.Fan) e outro em % (SensorType.Control).
/// Causa com evidência: SensorRow.DisplayNameFor mapeia
/// ("GPU Fan", _) para "Ventoinha da GPU" para TODO tipo, e o
/// ordinal de instância da frente dos D3D não desambigua porque o
/// agrupamento de gêmeos é por (hardware, TIPO, nome) — tipos
/// diferentes não viram gêmeos.
/// Correção: o sensor de controle ganha o sufixo fiel ao dado,
/// "Ventoinha da GPU (controle)"; o de rotação segue
/// "Ventoinha da GPU". Nenhuma leitura escondida nem fundida.
/// </summary>
public sealed class RevalidacaoVentoinhaGpuGuardTests
{
    [Fact]
    public void GpuFan_ControleGanhaSufixoFielAoDado() =>
        Assert.Equal("Ventoinha da GPU (controle)",
            SensorRow.DisplayNameFor("GPU Fan", null, SensorType.Control));

    [Fact]
    public void GpuFan_RotacaoSegueNomePuro() =>
        Assert.Equal("Ventoinha da GPU",
            SensorRow.DisplayNameFor("GPU Fan", null, SensorType.Fan));

    [Fact]
    public void GpuFan_OsDoisCartoesNaoCompartilhamNome() =>
        Assert.NotEqual(
            SensorRow.DisplayNameFor("GPU Fan", null, SensorType.Fan),
            SensorRow.DisplayNameFor("GPU Fan", null, SensorType.Control));
}
