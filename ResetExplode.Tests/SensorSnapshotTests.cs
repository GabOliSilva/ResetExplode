using LibreHardwareMonitor.Hardware;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// MF-SNAPSHOT-IMUTAVEL (C8): a fotografia de sensores congela os
/// valores no instante em que é tirada na thread dona. Atualizar a
/// linha viva depois não alcança a fotografia — é ela que os
/// leitores de fundo (DiskHealth/BatteryInfo) e o relatório consomem.
/// </summary>
public sealed class SensorSnapshotTests
{
    private static SensorRow Row(float value)
    {
        var row = new SensorRow
        {
            Hardware = "SSD X",
            Category = "Armazenamento",
            Name = "Temperature",
            Type = SensorType.Temperature,
            HardwareType = HardwareType.Storage,
        };
        row.Update(value, value, value);
        return row;
    }

    [Fact]
    public void Snapshot_NaoMudaQuandoALinhaVivaAtualiza()
    {
        SensorRow row = Row(50);
        SensorSnapshot snap = SensorSnapshot.FromRow(row);

        row.Update(99, 99, 99);

        Assert.Equal(50f, snap.RawValue);
        Assert.NotEqual(row.Value, snap.Value);
        Assert.Equal("SSD X", snap.Hardware);
        Assert.Equal(SensorType.Temperature, snap.Type);
        Assert.Equal(HardwareType.Storage, snap.HardwareType);
    }

    [Fact]
    public void SnapshotOf_PreservaOrdemECampos()
    {
        SensorRow a = Row(40);
        SensorRow b = Row(60);
        var snaps = SensorSnapshot.SnapshotOf(new[] { a, b });

        Assert.Equal(2, snaps.Count);
        Assert.Equal(40f, snaps[0].RawValue);
        Assert.Equal(60f, snaps[1].RawValue);
        Assert.Equal(a.Min, snaps[0].Min);
        Assert.Equal(a.Max, snaps[0].Max);
    }
}
