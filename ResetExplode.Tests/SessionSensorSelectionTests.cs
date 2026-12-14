using LibreHardwareMonitor.Hardware;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>Seleção das ventoinhas da placa e RAM para a sessão v2.</summary>
public sealed class SessionSensorSelectionTests
{
    private static SensorRow Fan(string name, float? rpm,
        HardwareType hw = HardwareType.Motherboard)
    {
        var row = new SensorRow
        {
            Name = name, Type = SensorType.Fan, HardwareType = hw,
        };
        row.Update(rpm, null, null);
        return row;
    }

    [Fact]
    public void VentoinhasDaPlaca_OrdemNumericaSemRotuloInventado()
    {
        (double? fan1, double? fan2) = SessionSensorSelection.BoardFans(new[]
        {
            Fan("Fan #10", 900), Fan("Fan #2", 0), Fan("GPU Fan", 1500, HardwareType.GpuNvidia),
        });
        Assert.Equal(0, fan1);
        Assert.Equal(900, fan2);
    }

    [Fact]
    public void SemVentoinhaDaPlaca_AusenciaNaoZero()
    {
        (double? fan1, double? fan2) = SessionSensorSelection.BoardFans(
            Array.Empty<SensorRow>());
        Assert.Null(fan1);
        Assert.Null(fan2);
        (double? only, double? missing) = SessionSensorSelection.BoardFans(
            new[] { Fan("Fan #1", null) });
        Assert.Null(only);
        Assert.Null(missing);
    }

    [Fact]
    public void RamLoadPct_SoComTotalValido()
    {
        Assert.Equal(75, SessionSensorSelection.RamLoadPct(16, 4));
        Assert.Null(SessionSensorSelection.RamLoadPct(0, 0));
        Assert.Null(SessionSensorSelection.RamLoadPct(16, 20));
        Assert.Null(SessionSensorSelection.RamLoadPct(16, -1));
    }
}
