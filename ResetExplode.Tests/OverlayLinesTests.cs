using System.Globalization;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>Montagem das linhas do overlay, predefinições e seleção ordenada.</summary>
public sealed class OverlayLinesTests : IDisposable
{
    private readonly CultureInfo _previous = CultureInfo.CurrentCulture;
    public OverlayLinesTests() => CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
    public void Dispose() => CultureInfo.CurrentCulture = _previous;

    private static OverlaySnapshot Snap(
        float? gpuLoad = null, float? gpuTemp = null, float? hotspot = null,
        uint? gpuClock = null, uint? memClock = null, float? gpuPower = null,
        float? volt = null, float? fanRpm = null, float? fanPct = null, string? perfcap = null,
        double? vramUsed = null, double? vramPct = null, float? vramTemp = null,
        float? cpuTotal = null, float? cpuMax = null, float? cpuTemp = null,
        float? cpuAvg = null, float? cpuMaxClock = null, float? cpuPower = null,
        double? ramUsed = null, float? ramPct = null) =>
        new(gpuLoad, gpuTemp, hotspot, gpuClock, memClock, gpuPower, volt,
            fanRpm, fanPct, perfcap, vramUsed, vramPct, vramTemp,
            cpuTotal, cpuMax, cpuTemp, cpuAvg, cpuMaxClock, cpuPower,
            ramUsed, ramPct);

    private static HashSet<string> Show(params string[] keys) => keys.ToHashSet();

    [Fact]
    public void Build_LinhaGpuCompleta()
    {
        var lines = OverlayLines.Build(
            Show("gpu_load", "gpu_temp", "gpu_hotspot", "gpu_clock", "gpu_memclock",
                 "gpu_power", "gpu_volt", "gpu_fan", "gpu_perfcap"),
            Snap(gpuLoad: 98, gpuTemp: 65, hotspot: 80, gpuClock: 2790, memClock: 10501,
                 gpuPower: 320, volt: 1.05f, fanRpm: 1800, perfcap: "PWR"));
        var line = Assert.Single(lines);
        Assert.Equal("GPU", line.Label);
        Assert.Equal("98%  65 °C  HS 80 °C  2790 MHz  mem 10501 MHz  320 W  1.050 V  1800 RPM  PWR",
                     line.Value);
    }

    [Fact]
    public void Build_SemLeitura_MostraTravessao()
    {
        var lines = OverlayLines.Build(
            Show("gpu_load", "gpu_clock", "gpu_fan", "cpu_clock", "cpu_power", "ram_used"),
            Snap(cpuPower: 0)); // 0 = sem leitura
        Assert.Equal(3, lines.Count);
        Assert.Equal("—  — MHz  fan —", lines[0].Value);
        Assert.Equal("— GHz  — W", lines[1].Value);
        Assert.Equal("—", lines[2].Value);
    }

    [Fact]
    public void Build_VentoinhaSemRpm_UsaPercentual()
    {
        var lines = OverlayLines.Build(Show("gpu_fan"), Snap(fanRpm: 0, fanPct: 45));
        Assert.Equal("fan 45%", Assert.Single(lines).Value);
    }

    [Fact]
    public void Build_PerfCapVazio_NaoApareceNemCriaLinha()
    {
        Assert.Empty(OverlayLines.Build(Show("gpu_perfcap"), Snap(perfcap: "")));
        Assert.Empty(OverlayLines.Build(Show(), Snap(gpuLoad: 50)));
    }

    [Fact]
    public void Build_VramCpuRam()
    {
        var lines = OverlayLines.Build(
            Show("vram_used", "vram_pct", "vram_temp", "cpu_load", "cpu_maxcore",
                 "cpu_temp", "cpu_clock", "cpu_clockmax", "cpu_power", "ram_used", "ram_pct"),
            Snap(vramUsed: 9.26, vramPct: 58, vramTemp: 70,
                 cpuTotal: 40, cpuMax: 85, cpuTemp: 72, cpuAvg: 5200, cpuMaxClock: 5700,
                 cpuPower: 95, ramUsed: 18.5, ramPct: 58));
        Assert.Equal(new[] { "VRAM", "CPU", "RAM" }, lines.Select(l => l.Label));
        Assert.Equal("9.3 GB  58%  70 °C", lines[0].Value);
        Assert.Equal("40%  núcleo 85%  72 °C  5.20 GHz  pico 5.70 GHz  95 W", lines[1].Value);
        Assert.Equal("18.5 GB  58%", lines[2].Value);
    }

    [Fact]
    public void Preset_AllMinPadrao()
    {
        Assert.Equal(OverlayMetrics.All.Length, OverlayLines.Preset("all").Count);
        Assert.Equal(new HashSet<string> { "fps", "frametime", "low1" }, OverlayLines.Preset("min"));
        Assert.Equal(OverlayMetrics.Defaults(), OverlayLines.Preset("outro"));
        Assert.Equal(OverlayMetrics.Defaults(), OverlayLines.Preset(null));
    }

    [Fact]
    public void OrderedSelection_SegueCatalogoEIgonraDesconhecidos()
    {
        var ordered = OverlayLines.OrderedSelection(Show("ram_used", "fps", "inexistente", "gpu_load"));
        Assert.Equal(new[] { "fps", "gpu_load", "ram_used" }, ordered);
    }

    [Fact]
    public void Build_NaoFinitoViraAusencia()
    {
        var lines = OverlayLines.Build(
            OverlayMetrics.All.Select(m => m.Key).ToHashSet(),
            Snap(gpuLoad: float.NaN, gpuTemp: float.PositiveInfinity,
                 hotspot: float.NaN, gpuPower: float.NaN, volt: float.NaN,
                 fanRpm: float.NaN, fanPct: float.NaN,
                 vramUsed: double.NaN, vramPct: double.PositiveInfinity,
                 vramTemp: float.NaN, cpuTotal: float.NaN, cpuMax: float.NaN,
                 cpuTemp: float.NaN, cpuAvg: float.PositiveInfinity,
                 cpuMaxClock: float.NaN, cpuPower: float.NaN,
                 ramUsed: -1, ramPct: float.NaN));
        string all = string.Join(" ", lines.Select(l => l.Value));
        Assert.DoesNotContain("NaN", all);
        Assert.DoesNotContain("∞", all);
        Assert.Contains("—", all);
    }

    [Fact]
    public void Build_NegativoEAcimaDeCemNaoVaza()
    {
        var lines = OverlayLines.Build(
            OverlayMetrics.All.Select(m => m.Key).ToHashSet(),
            Snap(gpuLoad: 150, gpuTemp: -5, gpuPower: -10, volt: -1,
                 fanRpm: 0, fanPct: -20, vramPct: 130,
                 cpuTotal: -3, cpuMax: 150, ramPct: 101));
        string all = string.Join(" ", lines.Select(l => l.Value));
        Assert.DoesNotContain("-5", all);
        Assert.DoesNotContain("150%", all);
        Assert.DoesNotContain("-10 W", all);
        Assert.Contains("100%", all);
        Assert.Contains("0%", all);
    }

    [Fact]
    public void Build_ZeroDeSensorViraSemLeituraMasCargaZeroFica()
    {
        // Temperatura/clock/consumo/tensão/VRAM/RAM em 0 = sem leitura;
        // carga em 0% é ocioso de verdade e continua aparecendo.
        var lines = OverlayLines.Build(
            Show("gpu_load", "gpu_temp", "gpu_hotspot", "gpu_clock", "gpu_memclock",
                 "gpu_power", "gpu_volt", "vram_used", "vram_temp", "cpu_temp",
                 "ram_used", "ram_pct"),
            Snap(gpuLoad: 0, gpuTemp: 0, hotspot: 0, gpuClock: 0, memClock: 0,
                 gpuPower: 0, volt: 0, vramUsed: 0, vramTemp: 0, cpuTemp: 0,
                 ramUsed: 0, ramPct: 0));
        Assert.Equal("0%  —  HS —  — MHz  mem —  — W  — V", lines[0].Value);
        Assert.Equal("—  —", lines[1].Value);
        Assert.Equal("—", lines[2].Value);
        Assert.Equal("—  0%", lines[3].Value);
    }
}

public sealed class OverlayPresetLabelTests
{
    [Theory]
    [InlineData("min", "só FPS")]
    [InlineData("all", "tudo")]
    [InlineData("default", "padrão")]
    [InlineData(null, "padrão")]
    [InlineData("desconhecida", "padrão")]
    public void PresetLabel_RotuloFaladoNaoTagCrua(string? tag, string expected) =>
        Assert.Equal(expected, OverlayLines.PresetLabel(tag));
}
