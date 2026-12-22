using System.Diagnostics;
using LibreHardwareMonitor.Hardware;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>Clock da CPU: média dos núcleos trabalhando, Intel híbrido e sensores estranhos.</summary>
public sealed class CpuClockMathTests
{
    private static SensorRow Row(string name, SensorType type, float? value,
                                 HardwareType hardware = HardwareType.Cpu)
    {
        var row = new SensorRow { Name = name, Type = type, HardwareType = hardware };
        row.Update(value, null, null);
        return row;
    }

    [Fact]
    public void Stats_MediaSoDosNucleosTrabalhando()
    {
        var rows = new[]
        {
            Row("Core #1", SensorType.Clock, 5000),
            Row("Core #2", SensorType.Clock, 4800),
            Row("Core #3", SensorType.Clock, 800), // parado: fora da média
            Row("CPU Core #1", SensorType.Load, 90),
            Row("CPU Core #2", SensorType.Load, 10), // fronteira: conta
            Row("CPU Core #3", SensorType.Load, 2),
        };
        var (active, max) = CpuClockMath.Stats(rows);
        Assert.Equal(4900, active);
        Assert.Equal(5000, max);
    }

    [Fact]
    public void Stats_TodosOciososUsaMaisRapido()
    {
        var rows = new[]
        {
            Row("Core #1", SensorType.Clock, 800),
            Row("Core #2", SensorType.Clock, 1200),
            Row("CPU Core #1", SensorType.Load, 1),
            Row("CPU Core #2", SensorType.Load, 1),
        };
        Assert.Equal((1200f, 1200f), CpuClockMath.Stats(rows));
        // sem sensores de carga, idem
        Assert.Equal((1200f, 1200f), CpuClockMath.Stats(rows.Take(2)));
    }

    [Fact]
    public void Stats_IntelHibrido()
    {
        var rows = new[]
        {
            Row("P-Core #1", SensorType.Clock, 5400),
            Row("E-Core #9", SensorType.Clock, 4200),
            Row("CPU Core #1", SensorType.Load, 100),
            Row("CPU Core #9", SensorType.Load, 100),
        };
        Assert.Equal((4800f, 5400f), CpuClockMath.Stats(rows));
    }

    private static SensorRow RowVencida(string name, SensorType type, float? value)
    {
        var row = new SensorRow { Name = name, Type = type, HardwareType = HardwareType.Cpu };
        // 10 s sem visita: muito além da janela de frescor de 3 s da CPU.
        row.Update(value, null, null, Stopwatch.GetTimestamp() - Stopwatch.Frequency * 10);
        return row;
    }

    [Fact]
    public void Stats_ClockVencidoForaDaMediaEDoMaximo()
    {
        var rows = new[]
        {
            Row("Core #1", SensorType.Clock, 4000),
            RowVencida("Core #2", SensorType.Clock, 5000), // núcleo que parou de atualizar
            Row("CPU Core #1", SensorType.Load, 100),
            Row("CPU Core #2", SensorType.Load, 100),
        };
        var (active, max) = CpuClockMath.Stats(rows);
        Assert.Equal(4000, active);
        Assert.Equal(4000, max);
    }

    [Fact]
    public void Stats_CargaVencidaNaoMarcaNucleoComoTrabalhando()
    {
        var rows = new[]
        {
            Row("Core #1", SensorType.Clock, 3000),
            Row("Core #2", SensorType.Clock, 5000),
            Row("CPU Core #1", SensorType.Load, 100),
            RowVencida("CPU Core #2", SensorType.Load, 100), // carga velha não prova trabalho atual
        };
        var (active, max) = CpuClockMath.Stats(rows);
        Assert.Equal(3000, active);
        Assert.Equal(5000, max);
    }

    [Fact]
    public void Stats_TudoVencidoSemLeitura()
    {
        var rows = new[]
        {
            RowVencida("Core #1", SensorType.Clock, 5000),
            RowVencida("CPU Core #1", SensorType.Load, 100),
        };
        Assert.Equal(((float?)null, (float?)null), CpuClockMath.Stats(rows));
    }

    [Fact]
    public void Stats_IgnoraEstranhos()
    {
        var rows = new[]
        {
            Row("Core #1", SensorType.Clock, 5000, HardwareType.GpuNvidia), // não é CPU
            Row("CPU Package", SensorType.Clock, 5000),                     // nome fora do padrão
            Row("Core #2", SensorType.Clock, 0),                            // clock zerado
            Row("Core #3", SensorType.Clock, null),
            Row("Core #4", SensorType.Clock, float.NaN),
            Row("CPU Core #1 Thread #1", SensorType.Load, 100),             // thread não é núcleo
        };
        Assert.Equal(((float?)null, (float?)null), CpuClockMath.Stats(rows));
        Assert.Equal(((float?)null, (float?)null), CpuClockMath.Stats(Array.Empty<SensorRow>()));
    }
}
