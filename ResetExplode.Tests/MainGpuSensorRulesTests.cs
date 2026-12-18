using LibreHardwareMonitor.Hardware;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>Seleção dos sensores da GPU principal.</summary>
public sealed class MainGpuSensorRulesTests
{
    private static SensorRow Row(string hardware, string name, SensorType type, float? value)
    {
        var row = new SensorRow { Hardware = hardware, Name = name, Type = type };
        row.Update(value, null, null);
        return row;
    }

    [Fact]
    public void Temp_PrefereGpuCore()
    {
        var rows = new[]
        {
            Row("RTX", "GPU Hot Spot", SensorType.Temperature, 80f),
            Row("RTX", "GPU Core", SensorType.Temperature, 65f),
            Row("Outra", "GPU Core", SensorType.Temperature, 40f),
        };
        Assert.Equal(65f, MainGpuSensorRules.Temp(rows, "RTX"));
    }

    [Fact]
    public void Temp_SemGpuCoreUsaPrimeira()
    {
        var rows = new[]
        {
            Row("RTX", "GPU Memory", SensorType.Temperature, 70f),
            Row("RTX", "GPU Hot Spot", SensorType.Temperature, 80f),
        };
        Assert.Equal(70f, MainGpuSensorRules.Temp(rows, "RTX"));
        Assert.Null(MainGpuSensorRules.Temp(rows, null));
        Assert.Null(MainGpuSensorRules.Temp(rows, "Inexistente"));
        Assert.Null(MainGpuSensorRules.Temp(Array.Empty<SensorRow>(), "RTX"));
    }

    [Fact]
    public void Temp_LinhaEscolhidaSemValor_NaoProcuraOutra()
    {
        var rows = new[]
        {
            Row("RTX", "GPU Core", SensorType.Temperature, null),
            Row("RTX", "GPU Hot Spot", SensorType.Temperature, 80f),
        };
        Assert.Null(MainGpuSensorRules.Temp(rows, "RTX"));
    }

    [Fact]
    public void CoreLoad_SoNucleoDaGpu()
    {
        var rows = new[]
        {
            Row("RTX", "GPU Memory Controller", SensorType.Load, 30f),
            Row("RTX", "GPU Core", SensorType.Load, 98f),
            Row("RTX", "GPU Core", SensorType.Temperature, 65f),
        };
        Assert.Equal(98f, MainGpuSensorRules.CoreLoad(rows, "RTX"));
        Assert.Null(MainGpuSensorRules.CoreLoad(rows, null));
    }

    [Fact]
    public void Power_NvmlVenceInclusiveZero()
    {
        var rows = new[] { Row("RTX", "GPU Power", SensorType.Power, 200f) };
        Assert.Equal(320.5f, MainGpuSensorRules.Power(320500, rows, "RTX"));
        Assert.Equal(0f, MainGpuSensorRules.Power(0, rows, "RTX"));
        Assert.Equal(200f, MainGpuSensorRules.Power(null, rows, "RTX"));
        Assert.Null(MainGpuSensorRules.Power(1000, rows, null));
        Assert.Null(MainGpuSensorRules.Power(null, Array.Empty<SensorRow>(), "RTX"));
    }

    [Fact]
    public void PerfCap_PrimeiroPrefixoOuVazio()
    {
        var extras = new List<KeyValuePair<string, string>>
        {
            new("Estado de desempenho", "P0"),
            new("PerfCap (limitador)", "Potência"),
            new("PerfCap outro", "ignorado"),
        };
        Assert.Equal("Potência", MainGpuSensorRules.PerfCap(extras));
        Assert.Equal("", MainGpuSensorRules.PerfCap(
            new List<KeyValuePair<string, string>>()));
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(-5f)]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    public void Temp_ZeroOuNaoFinitoNaoEhLeitura(float valor)
    {
        var rows = new[] { Row("RTX", "GPU Core", SensorType.Temperature, valor) };
        Assert.Null(MainGpuSensorRules.Temp(rows, "RTX"));
    }

    private static SensorRow StaleRow(string hardware, string name, SensorType type, float? value)
    {
        var row = new SensorRow { Hardware = hardware, Name = name, Type = type };
        // Carimbo bem no passado: a linha nao e fresca em "agora".
        row.Update(value, null, null, 1);
        return row;
    }

    [Fact]
    public void CoreLoad_LinhaVelhaNaoEhLeituraViva()
    {
        long now = System.Diagnostics.Stopwatch.GetTimestamp();
        var stale = new[] { StaleRow("RTX", "GPU Core", SensorType.Load, 98f) };
        Assert.Null(MainGpuSensorRules.CoreLoad(stale, "RTX", now));
        var fresh = new[] { Row("RTX", "GPU Core", SensorType.Load, 98f) };
        Assert.Equal(98f, MainGpuSensorRules.CoreLoad(fresh, "RTX",
            System.Diagnostics.Stopwatch.GetTimestamp()));
    }

    [Fact]
    public void Power_SensorVelhoNaoEhLeituraViva()
    {
        long now = System.Diagnostics.Stopwatch.GetTimestamp();
        var stale = new[] { StaleRow("RTX", "GPU Power", SensorType.Power, 200f) };
        Assert.Null(MainGpuSensorRules.Power(null, stale, "RTX", now));
        var fresh = new[] { Row("RTX", "GPU Power", SensorType.Power, 200f) };
        Assert.Equal(200f, MainGpuSensorRules.Power(null, fresh, "RTX",
            System.Diagnostics.Stopwatch.GetTimestamp()));
        // NVML segue vencendo, inclusive com linha de sensor velha.
        Assert.Equal(150f, MainGpuSensorRules.Power(150000, stale, "RTX", now));
    }

}
