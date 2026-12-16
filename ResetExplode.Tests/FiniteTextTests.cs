using System.Globalization;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>Apresentações nunca exibem NaN/infinito/negativo como medição.</summary>
public sealed class FiniteTextTests
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    private static readonly DateTime Day = new(2026, 12, 14, 10, 0, 0);

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    [InlineData(-1)]
    public void Num_InvalidoViraTraco(double value) =>
        Assert.Equal("—", FiniteText.Num(value, "N0", Inv));

    [Fact]
    public void Num_ValidoEZero()
    {
        Assert.Equal("1,234", FiniteText.Num(1234, "N0", Inv));
        Assert.Equal("0", FiniteText.Num(0, "N0", Inv));
        Assert.False(FiniteText.IsScore(null));
        Assert.True(FiniteText.IsScore(0));
        Assert.Equal(0, FiniteText.Progress(double.NaN));
        Assert.Equal(1, FiniteText.Progress(2));
        Assert.Equal(0, FiniteText.Progress(-1));
    }

    [Fact]
    public void NotasInvalidasNaoViramEventoNemNotaDoPainel()
    {
        var runs = new List<BenchRun>
        {
            new(Day, double.NaN, double.PositiveInfinity, false, "CPU"),
            new(Day.AddDays(-1), -5, 2100, false, "CPU"),
        };
        var events = BenchEventPresentation.Saved(runs, new List<BenchRecord>(), Inv);
        Assert.Single(events);
        Assert.Equal("2,100 pts", events[0].Value);

        var scores = DashSummaryPresentation.BuildScores(runs, new List<BenchRecord>(), Inv);
        Assert.Equal("—", scores.Score);
        Assert.Equal("2,100 pts", scores.Rows[0].Value);
        Assert.DoesNotContain("NaN", ReportBenchPresentation.RunSummary(runs[0], Inv));
    }

    [Fact]
    public void DiscoEVarreduraInvalidosViramTraco()
    {
        var bench = new DiskBenchResult("C:\\", 1024, double.NaN, -1,
            double.PositiveInfinity, 100, double.NaN, 50, 200);
        string rows = string.Join(" ", DiskPresentation.BenchRows(bench, Inv)
            .Select(r => r.Value + " " + r.Hint));
        Assert.DoesNotContain("NaN", rows);
        Assert.DoesNotContain("∞", rows);
        Assert.Contains("— MB/s", rows);
        Assert.DoesNotContain("NaN", DiskPresentation.BenchSummary(bench, Inv));

        var scan = new SurfaceScanResult("C:\\", true, -1, 0, -2, -3, double.NaN,
            new List<(long, long)> { (-1048576, 4096) }, false);
        string scanRows = string.Join(" ", DiskScanPresentation.Rows(scan, true, Inv)
            .Select(r => r.Value + " " + r.Hint));
        Assert.DoesNotContain("NaN", scanRows);
        Assert.Contains("— MB/s", scanRows);
        Assert.Contains("— GB", scanRows);
    }

    [Fact]
    public void OverlaySimulacaoEGraficoInvalidos()
    {
        var stats = new FrameStats(1, "jogo", double.NaN, double.PositiveInfinity, -1,
            new List<double>());
        var view = OverlayPlacement.BuildView(stats, 1,
            new HashSet<string> { "fps", "frametime", "low1" }, null, Inv);
        Assert.Equal("—", view.FpsText);
        Assert.Equal("— ms", view.FrameTimeText);
        Assert.Equal("1% low (10 s) —", view.LowText);

        Assert.Equal("Simulando · 0 %", SimView.RunningText(double.NaN, Inv));
        Assert.Equal("", SimView.FpsText(double.PositiveInfinity, Inv));

        var header = DashChartMath.Header(
            new List<float?> { float.NaN }, new List<float?> { float.PositiveInfinity },
            "temp", 300, Inv);
        Assert.Equal("—", header.CpuValue);
        Assert.Equal("—", header.GpuValue);
        Assert.DoesNotContain("NaN", header.Delta);
        Assert.Equal("—", DashChartMath.GridLabel(double.NaN, "temp", Inv));
    }

    [Fact]
    public void ComparacaoInvalidaFicaFora()
    {
        var rows = HistoryPresentation.ComparisonRows(new List<MetricComparison>
        {
            new("cpu", "CPU", double.NaN, 1, 1, 3, DateTimeOffset.UtcNow),
            new("gpu", "GPU", 110, 100, 100, 3, DateTimeOffset.UtcNow),
        }, Inv);
        Assert.Single(rows);
        Assert.Equal("GPU", rows[0].Title);
    }

    [Fact]
    public void Positive_ZeroESemLeitura()
    {
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        Assert.Equal("—", FiniteText.Positive(0, "0", inv));
        Assert.Equal("—", FiniteText.Positive(double.NaN, "0", inv));
        Assert.Equal("60", FiniteText.Positive(60, "0", inv));
    }

    [Fact]
    public void SignedDelta_SemSinalEmZeroArredondado()
    {
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        // Zero arredondado não leva sinal, dos dois lados.
        Assert.Equal("0.0", FiniteText.SignedDelta(0, 1, "0.0", inv));
        Assert.Equal("0.0", FiniteText.SignedDelta(0.04, 1, "0.0", inv));
        Assert.Equal("0.0", FiniteText.SignedDelta(-0.04, 1, "0.0", inv));
        Assert.Equal("0", FiniteText.SignedDelta(-0.04, 1, "0.#", inv));
        // Fora do zero arredondado, sinal e formato de sempre.
        Assert.Equal("+0.1", FiniteText.SignedDelta(0.06, 1, "0.0", inv));
        Assert.Equal("-0.1", FiniteText.SignedDelta(-0.06, 1, "0.0", inv));
        Assert.Equal("+3.5", FiniteText.SignedDelta(3.5, 1, "0.#", inv));
        Assert.Equal("-2", FiniteText.SignedDelta(-2, 1, "0.#", inv));
        Assert.Equal("+1,234.5", FiniteText.SignedDelta(1234.5, 1, "N1", inv));
        // Não finito nunca vira número.
        Assert.Equal("—", FiniteText.SignedDelta(double.NaN, 1, "0.0", inv));
        Assert.Equal("—", FiniteText.SignedDelta(
            double.PositiveInfinity, 1, "0.0", inv));
    }
}
