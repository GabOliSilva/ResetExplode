using LibreHardwareMonitor.Hardware;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Monitor de sensores: seleção da temperatura/carga/consumo da CPU e
/// diagnóstico de ausência, sem abrir hardware algum.
/// </summary>
public sealed class SensorMonitorTests
{
    private static SensorRow Row(HardwareType hw, SensorType type, string name, float? value)
    {
        var row = new SensorRow { HardwareType = hw, Type = type, Name = name };
        row.Update(value, null, null);
        return row;
    }

    [Fact]
    public void CargaCongelada_NaoClassificaGargaloNemCpuLoad()
    {
        long velho = System.Diagnostics.Stopwatch.GetTimestamp()
            - System.Diagnostics.Stopwatch.Frequency * 10;
        using var monitor = new SensorMonitor();
        var total = new SensorRow
        { HardwareType = HardwareType.Cpu, Type = SensorType.Load, Name = "CPU Total" };
        total.Update(99f, null, null, velho);
        var nucleo = new SensorRow
        { HardwareType = HardwareType.Cpu, Type = SensorType.Load, Name = "CPU Core #1" };
        nucleo.Update(99f, null, null, velho);
        var ram = new SensorRow
        { HardwareType = HardwareType.Memory, Type = SensorType.Load, Name = "Memory" };
        ram.Update(99f, null, null, velho);
        monitor.Rows.Add(total); monitor.Rows.Add(nucleo); monitor.Rows.Add(ram);
        Assert.Null(monitor.CpuLoad);
        LoadSample amostra = BottleneckAnalyzer.Sample(monitor, null, null);
        Assert.Null(amostra.CpuTotal);
        Assert.Null(amostra.CpuMaxCore);
        Assert.Null(amostra.RamPct);
        // Leitura fresca volta a valer.
        total.Update(42f, null, null);
        Assert.Equal(42f, monitor.CpuLoad);
    }

    [Fact]
    public void CpuTemperature_PreferePackageTctlTdie()
    {
        var rows = new[]
        {
            Row(HardwareType.Cpu, SensorType.Temperature, "CPU Core #1", 90),
            Row(HardwareType.Cpu, SensorType.Temperature, "CPU Package", 70),
            Row(HardwareType.GpuNvidia, SensorType.Temperature, "GPU Core", 99),
        };
        Assert.Equal(70f, SensorMonitor.SelectCpuTemperature(rows));
        rows[1] = Row(HardwareType.Cpu, SensorType.Temperature, "Tctl/Tdie", 65);
        Assert.Equal(65f, SensorMonitor.SelectCpuTemperature(rows));
    }

    [Fact]
    public void CpuTemperature_SemPrincipalUsaMaiorValida()
    {
        var rows = new[]
        {
            Row(HardwareType.Cpu, SensorType.Temperature, "CPU Core #1", 60),
            Row(HardwareType.Cpu, SensorType.Temperature, "CPU Core #2", 75),
            Row(HardwareType.Cpu, SensorType.Temperature, "CPU Core #3", 0),
            Row(HardwareType.Cpu, SensorType.Temperature, "CPU Core #4", null),
            Row(HardwareType.Cpu, SensorType.Load, "CPU Total", 100),
        };
        Assert.Equal(75f, SensorMonitor.SelectCpuTemperature(rows));
        Assert.Null(SensorMonitor.SelectCpuTemperature(Array.Empty<SensorRow>()));
    }

    [Fact]
    public void SelectCpuSensor_CargaExataEConsumoPackage()
    {
        var rows = new[]
        {
            Row(HardwareType.Cpu, SensorType.Load, "CPU Core #1", 50),
            Row(HardwareType.Cpu, SensorType.Load, "CPU Total", 42),
            Row(HardwareType.Cpu, SensorType.Power, "CPU Package", 95),
            Row(HardwareType.GpuNvidia, SensorType.Power, "GPU Package", 200),
        };
        Assert.Equal(42f, SensorMonitor.SelectCpuSensor(rows, SensorType.Load, "CPU Total", exact: true));
        Assert.Equal(95f, SensorMonitor.SelectCpuSensor(rows, SensorType.Power, "Package"));
        Assert.Null(SensorMonitor.SelectCpuSensor(rows, SensorType.Fan, "CPU"));
    }

    [Theory]
    [InlineData(70f, false, false, SensorMonitor.CpuSensorProblem.None)]
    [InlineData(null, false, false, SensorMonitor.CpuSensorProblem.NotElevated)]
    [InlineData(null, true, false, SensorMonitor.CpuSensorProblem.PawnIOMissing)]
    [InlineData(null, true, true, SensorMonitor.CpuSensorProblem.ReadFailed)]
    public void Diagnose_MotivoMaisProvavelPrimeiro(float? temp, bool elevated, bool pawn,
        SensorMonitor.CpuSensorProblem expected) =>
        Assert.Equal(expected, SensorMonitor.Diagnose(temp, elevated, pawn));

    [Fact]
    public void Explain_TextoPorProblema()
    {
        Assert.Equal("", SensorMonitor.Explain(SensorMonitor.CpuSensorProblem.None));
        Assert.Contains("administrador", SensorMonitor.Explain(SensorMonitor.CpuSensorProblem.NotElevated));
        Assert.Contains("PawnIO", SensorMonitor.Explain(SensorMonitor.CpuSensorProblem.PawnIOMissing));
        Assert.Contains("reinicie", SensorMonitor.Explain(SensorMonitor.CpuSensorProblem.ReadFailed));
    }
}
