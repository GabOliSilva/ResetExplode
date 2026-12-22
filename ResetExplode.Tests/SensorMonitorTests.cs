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

    private static SensorRow RowAt(HardwareType hw, SensorType type, string name, float? value, long at)
    {
        var row = new SensorRow { HardwareType = hw, Type = type, Name = name, Hardware = "CPU de teste" };
        row.Update(value, null, null, at);
        return row;
    }

    [Fact]
    public void Snapshot_SelecionaAgregadosDaCpuUmaVez()
    {
        long now = System.Diagnostics.Stopwatch.GetTimestamp();
        var rows = new[]
        {
            RowAt(HardwareType.Cpu, SensorType.Temperature, "CPU Core #1", 90, now),
            RowAt(HardwareType.Cpu, SensorType.Temperature, "CPU Package", 70, now),
            RowAt(HardwareType.Cpu, SensorType.Load, "CPU Total", 42, now),
            RowAt(HardwareType.Cpu, SensorType.Power, "CPU Package", 95, now),
            RowAt(HardwareType.GpuNvidia, SensorType.Temperature, "GPU Core", 99, now),
            RowAt(HardwareType.GpuNvidia, SensorType.Power, "GPU Package", 200, now),
        };
        var snap = SensorMonitor.TakeCpuSnapshot(rows, now);
        Assert.Equal("CPU Package", snap.TempRow?.Name);
        Assert.Equal("CPU de teste", snap.CpuHardware);
        var (temp, load, power) = SensorMonitor.EvaluateCpuSnapshot(snap, now);
        Assert.Equal(70f, temp);
        Assert.Equal(42f, load);
        Assert.Equal(95f, power);
    }

    [Fact]
    public void Snapshot_LinhaVelhaExpiraTemperaturaCargaEConsumo()
    {
        long now = System.Diagnostics.Stopwatch.GetTimestamp();
        long velho = now - System.Diagnostics.Stopwatch.Frequency * 10;
        var rows = new[]
        {
            RowAt(HardwareType.Cpu, SensorType.Temperature, "CPU Package", 70, velho),
            RowAt(HardwareType.Cpu, SensorType.Load, "CPU Total", 42, velho),
            RowAt(HardwareType.Cpu, SensorType.Power, "CPU Package", 95, velho),
        };
        var snap = SensorMonitor.TakeCpuSnapshot(rows, now);
        // EMENDA JUSTIFICADA (MF-FRESCOR-POTENCIA, C6 da revisão do Codex):
        // este teste fixava a potência vencida como leitura válida (95 com
        // linha de 10 s). Era o defeito: temperatura e carga exigiam frescor
        // e a potência não — sensor de potência que some dos lotes deixava o
        // último valor positivo exibido como atual indefinidamente. Agora as
        // três linhas seguem a mesma régua: vencida é sem leitura.
        var (temp, load, power) = SensorMonitor.EvaluateCpuSnapshot(snap, now);
        Assert.Null(temp);
        Assert.Null(load);
        Assert.Null(power);
        // E com o tempo passando, um snapshot fresco também expira:
        var snapFresco = SensorMonitor.TakeCpuSnapshot(new[]
        {
            RowAt(HardwareType.Cpu, SensorType.Temperature, "CPU Package", 70, now),
            RowAt(HardwareType.Cpu, SensorType.Load, "CPU Total", 42, now),
            RowAt(HardwareType.Cpu, SensorType.Power, "CPU Package", 95, now),
        }, now);
        var depois = SensorMonitor.EvaluateCpuSnapshot(
            snapFresco, now + System.Diagnostics.Stopwatch.Frequency * 10);
        Assert.Null(depois.Temp);
        Assert.Null(depois.Load);
        Assert.Null(depois.Power);
    }

    [Fact]
    public void Snapshot_SemCpu_TudoSemLeitura()
    {
        long now = System.Diagnostics.Stopwatch.GetTimestamp();
        var snap = SensorMonitor.TakeCpuSnapshot(Array.Empty<SensorRow>(), now);
        Assert.Null(snap.TempRow);
        Assert.Null(snap.CpuHardware);
        var (temp, load, power) = SensorMonitor.EvaluateCpuSnapshot(snap, now);
        Assert.Null(temp);
        Assert.Null(load);
        Assert.Null(power);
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
