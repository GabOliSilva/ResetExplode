using System.Globalization;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>Apresentação pura do stress test.</summary>
public sealed class StressPresentationTests
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    [Fact]
    public void Painel_ComESemLeitura()
    {
        var p = StressPresentation.PanelTexts(70.5f, 85, 99, 120.5f,
            65, 80, 220, "Power", true, 120.4, 110.2, Inv);
        Assert.Equal("70.5 °C", p.Temp);
        Assert.Equal("máx. 85 °C", p.TempMax);
        Assert.Equal("carga 99 %", p.Load);
        Assert.Equal("limitador: Power", p.GpuCap);
        Assert.Equal("120", p.Fps);
        Assert.Equal("média 110", p.FpsAvg);
        var sem = StressPresentation.PanelTexts(null, 0, null, null,
            null, 0, null, "", false, 0, 0, Inv);
        Assert.Equal("—", sem.Temp);
        Assert.Equal("máx. —", sem.TempMax);
        Assert.Equal("carga —", sem.Load);
        Assert.Equal("—", sem.Fps);
        Assert.Equal("média —", sem.FpsAvg);
    }

    [Fact]
    public void HardwareEAvisos()
    {
        Assert.Equal("CPU: Ryzen 7  ·  GPU: RTX + iGPU  ·  RAM: 32 GB",
            StressPresentation.HardwareLine("Ryzen 7", new[] { "RTX", "iGPU" },
                32L * 1073741824, Inv));
        Assert.Equal("CPU: —  ·  GPU: —  ·  RAM: —",
            StressPresentation.HardwareLine("", null, 0, Inv));
        Assert.Contains("PawnIO", StressPresentation.NoCpuSensorWarning(false));
        Assert.DoesNotContain("PawnIO", StressPresentation.NoCpuSensorWarning(true));
        Assert.Contains("GPU", StressPresentation.NoGpuSensorWarning());
    }

    [Fact]
    public void Logs_InicioParadaEGpu()
    {
        string gpu = StressPresentation.GpuDescription(false, "1920x1080", 4, "Alta", 85, Inv);
        Assert.Equal("sim (1920x1080, MSAA 4x, Alta, limite 85 °C)", gpu);
        Assert.Contains("tela cheia, sem MSAA",
            StressPresentation.GpuDescription(true, "full", 1, "Normal", 80, Inv));
        string start = StressPresentation.StartLog(true, 95, true, 0.6, gpu, 10, Inv);
        Assert.Contains("CPU sim (limite 95 °C)", start);
        Assert.Contains("GPU sim", start);
        Assert.Contains("10 min", start);
        // C-21: não existe mais início "sem limite de tempo" — a
        // duração validada é sempre de 1 a 10 minutos.
        Assert.DoesNotContain("sem limite",
            StressPresentation.StartLog(false, 95, false, 0.6, "não", 0, Inv));
        Assert.DoesNotContain("sem limite", start);
        Assert.True(StressPresentation.IsAborted("ABORTADO: temperatura"));
        Assert.False(StressPresentation.IsAborted("Parado pelo usuário"));
        string stop = StressPresentation.StopLog("Parado pelo usuário",
            TimeSpan.FromMinutes(5), true, 85.5f, true, 3, 0,
            StressPresentation.GpuSummary(36000, 120, 80, Inv), Inv);
        Assert.Contains("duração 00:05:00", stop);
        Assert.Equal("25:00:00", StressPresentation.DurationText(TimeSpan.FromHours(25)));
        Assert.Equal("24:00:00", StressPresentation.DurationText(TimeSpan.FromHours(24)));
        Assert.Equal("00:00:00", StressPresentation.DurationText(TimeSpan.FromMinutes(-5)));
        Assert.Contains("RAM 3 passes, 0 erros", stop);
        Assert.Contains("36,000 frames", stop);
        Assert.Equal("08:05:09  oi", StressPresentation.LogLine(
            new DateTime(2026, 12, 13, 8, 5, 9), "oi", Inv));
    }

    [Fact]
    public void PainelELogs_SemNaoFinito()
    {
        var p = StressPresentation.PanelTexts(float.NaN, float.PositiveInfinity,
            250, float.NaN, float.PositiveInfinity, float.NaN, -1, null,
            true, double.PositiveInfinity, double.NaN, Inv);
        Assert.Equal("—", p.Temp);
        Assert.Equal("máx. —", p.TempMax);
        Assert.Equal("100 %", p.LoadSide);
        Assert.Equal("sem leitura", p.Power);
        Assert.Equal("—", p.Fps);
        Assert.Equal("média —", p.FpsAvg);
        string gpu = StressPresentation.GpuSummary(-5, double.NaN, float.NaN, Inv);
        Assert.DoesNotContain("NaN", gpu);
        string stop = StressPresentation.StopLog("Parado", TimeSpan.FromMinutes(1),
            true, float.NaN, false, 0, 0, "", Inv);
        Assert.DoesNotContain("NaN", stop);
    }

    [Fact]
    public void TomDoEstado_MapaFechadoDosTextosReais()
    {
        Assert.Equal(StressStateTone.Ok, StressPresentation.StatusTone("Rodando"));
        Assert.Equal(StressStateTone.Warn, StressPresentation.StatusTone("Parando…"));
        Assert.Equal(StressStateTone.Error, StressPresentation.StatusTone("Abortado"));
        Assert.Equal(StressStateTone.Neutral, StressPresentation.StatusTone("Parado"));
        Assert.Equal(StressStateTone.Neutral, StressPresentation.StatusTone(null));
        Assert.Equal(StressStateTone.Neutral, StressPresentation.StatusTone(""));
        Assert.Equal(StressStateTone.Neutral, StressPresentation.StatusTone("Concluído"));
        Assert.Equal("Ok", StressPresentation.ToneName(StressStateTone.Ok));
        Assert.Equal("Warn", StressPresentation.ToneName(StressStateTone.Warn));
        Assert.Equal("Error", StressPresentation.ToneName(StressStateTone.Error));
        Assert.Equal("Neutral", StressPresentation.ToneName(StressStateTone.Neutral));
    }
}

