using System.Globalization;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>Apresentação pura dos benchmarks de jogo.</summary>
public sealed class BenchResultPresentationTests
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    [Fact]
    public void GpuHistoryKey_SeparaResolucoes()
    {
        var hd = new GpuGameResult(100, 80, 6000, 60, 1920, 1080, "GPU");
        var uhd = new GpuGameResult(40, 30, 2400, 60, 3840, 2160, "GPU");
        Assert.Equal("gpu:1080", BenchResultPresentation.GpuHistoryKey(hd));
        Assert.Equal("gpu:2160", BenchResultPresentation.GpuHistoryKey(uhd));
        string janela = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "MainWindow.xaml.cs"));
        Assert.Contains("historyTest: BenchResultPresentation.GpuHistoryKey(r)", janela);
    }

    [Fact]
    public void Subtitulos()
    {
        Assert.Contains("Direct3D 11", BenchResultPresentation.Subtitle("gpu"));
        Assert.Contains("DXR 1.1", BenchResultPresentation.Subtitle("rt"));
        Assert.Contains("simulação", BenchResultPresentation.Subtitle("sim"));
        Assert.Contains("Latência", BenchResultPresentation.Subtitle("mem"));
        Assert.Contains("CrystalDiskMark", BenchResultPresentation.Subtitle("disk"));
        Assert.Contains("Cinebench", BenchResultPresentation.Subtitle("render"));
        Assert.Contains("Cinebench", BenchResultPresentation.Subtitle(null));
    }

    [Fact]
    public void Gpu_LinhasResumoEStatus()
    {
        var r = new GpuGameResult(680.4, 500.2, 40800, 60, 1920, 1080, "RTX");
        var rows = BenchResultPresentation.GpuRows(r, Inv);
        Assert.Equal(5, rows.Count);
        Assert.Equal("6,804 pts", rows[0].Value);
        Assert.Equal("1920x1080", rows[3].Value);
        Assert.Equal("Quadros", rows[4].Key);
        Assert.Equal("6,804 pts · 680 FPS · 1080p", BenchResultPresentation.GpuSummary(r, Inv));
        Assert.Equal("—", BenchResultPresentation.FpsNow(0, Inv));
        Assert.Contains("1920x1080", BenchResultPresentation.GpuRunning(1920, 1080, 0.5, Inv));
        Assert.Equal("Cancelado", BenchResultPresentation.FailureText(true, "x"));
        Assert.Equal("Falhou: x", BenchResultPresentation.FailureText(false, "x"));
    }

    [Fact]
    public void Sim_LinhasResumoEConclusao()
    {
        var r = new GameSimResult(290.4, 200.2, 2.5, 1.25, 5800, 20);
        Assert.Equal("Concluído · 5,800 quadros em 20 s",
            BenchResultPresentation.SimCompleted(r, Inv));
        var rows = BenchResultPresentation.SimRows(r, 30000, Inv);
        Assert.Equal("290", rows[0].Value);
        Assert.Equal("Tarefa principal", rows[2].Key);
        Assert.Equal("2.50 ms/quadro", rows[2].Value);
        Assert.Equal("30,000", rows[4].Value);
        Assert.Equal("290 FPS · mínimos 200", BenchResultPresentation.SimSummary(r, Inv));
    }

    [Fact]
    public void Mem_LinhasNotaEResumo()
    {
        Assert.Equal("70.5 ns", BenchResultPresentation.MemLatencyRow(70.5, Inv).Value);
        Assert.Equal(2, BenchResultPresentation.MemBandwidthRows(80, 60, Inv).Count);
        var load = new LoadResult(7000, 500, 8000, 1.25, "C:");
        var rows = BenchResultPresentation.MemLoadingRows(load, Inv);
        Assert.Equal(3, rows.Count);
        Assert.Contains("SSD C:", rows[0].Label);
        Assert.Equal(0.35, BenchResultPresentation.LoadingFraction(0));
        Assert.Equal(0.95, BenchResultPresentation.LoadingFraction(1));
        Assert.Equal(1000 / 70.0 + 10 / 1.25, BenchResultPresentation.MemScore(70, 1.25));
        Assert.Equal(0, BenchResultPresentation.MemScore(0, 0));
        Assert.True(double.IsFinite(
            BenchResultPresentation.MemScore(double.Epsilon, double.Epsilon)));
        Assert.Equal(0, BenchResultPresentation.SafeScore(double.NaN));
        Assert.Equal(0, BenchResultPresentation.SafeScore(double.PositiveInfinity));
        Assert.Equal(0, BenchResultPresentation.SafeScore(-5));
        Assert.Equal(10_000_000, BenchResultPresentation.SafeScore(1e12));
        Assert.Equal("70 ns · 80 GB/s · mapa 1.25 s",
            BenchResultPresentation.MemSummary(70, 80, 1.25, Inv));
    }

    [Fact]
    public void ValoresNaoFinitos_NaoViramTexto()
    {
        Assert.Equal("—", BenchResultPresentation.FpsNow(
            double.PositiveInfinity, Inv));
        Assert.DoesNotContain("NaN",
            BenchResultPresentation.GpuRunning(1920, 1080, double.NaN, Inv));
        var gpu = new GpuGameResult(double.NaN, double.PositiveInfinity,
            0, 60, 1920, 1080, "RTX");
        foreach (var row in BenchResultPresentation.GpuRows(gpu, Inv))
            Assert.DoesNotContain("NaN", row.Value);
        Assert.DoesNotContain("∞", BenchResultPresentation.GpuSummary(gpu, Inv));
        Assert.Equal(0.35, BenchResultPresentation.LoadingFraction(double.NaN));
        Assert.Equal(0.95, BenchResultPresentation.LoadingFraction(1.5));
        Assert.DoesNotContain("NaN", BenchResultPresentation.MemSummary(
            double.NaN, double.PositiveInfinity, double.NaN, Inv));
    }

    [Fact]
    public void ZeroNaoViraNotaNemLow()
    {
        var r = new GpuGameResult(0, 0, 0, 60, 1920, 1080, "GPU");
        var rows = BenchResultPresentation.GpuRows(r, Inv);
        Assert.Contains(rows, row => row.Key == "Mínimos (1% low)" && row.Value == "—");
        Assert.DoesNotContain("mínimos 0",
            BenchResultPresentation.SimSummary(
                new GameSimResult(120, 0, 8, 4, 600, 5), Inv));
    }
}

