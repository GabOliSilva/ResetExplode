using System.Globalization;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>Apresentação pura do benchmark de CPU.</summary>
public sealed class BenchCpuPresentationTests
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    [Fact]
    public void ProgressoEEta()
    {
        Assert.Equal(0, BenchCpuPresentation.Fraction(5, 0));
        Assert.Equal(0.5, BenchCpuPresentation.Fraction(5, 10));
        // Antes de 3% não há ETA; depois, estima pelo ritmo.
        Assert.DoesNotContain("faltam", BenchCpuPresentation.StatusText(
            "Multi-core", 0.02, TimeSpan.FromSeconds(10), Inv));
        string status = BenchCpuPresentation.StatusText(
            "Multi-core · 16 threads", 0.5, TimeSpan.FromSeconds(30), Inv);
        Assert.Contains("Multi-core · 16 threads", status);
        Assert.Contains("faltam ~0:30", status);
        Assert.Equal("01:05", BenchCpuPresentation.ElapsedText(TimeSpan.FromSeconds(65), Inv));
        Assert.Equal("Concluído em 1:05",
            BenchCpuPresentation.CompletedText(TimeSpan.FromSeconds(65), Inv));
        Assert.Equal("65:00", BenchCpuPresentation.ElapsedText(
            TimeSpan.FromMinutes(65), Inv));
        Assert.Equal("00:00", BenchCpuPresentation.ElapsedText(
            TimeSpan.FromSeconds(-30), Inv));
    }

    [Fact]
    public void RazaoEEvento()
    {
        Assert.Equal("21,000", BenchCpuPresentation.ScoreText(21000, Inv));
        string ratio = BenchCpuPresentation.RatioText(21000, 2100, 16, 16, Inv);
        Assert.Contains("Vários núcleos ÷ um núcleo só:", ratio);
        Assert.Contains("10.0x com 16 tarefas", ratio);
        Assert.Contains("teto teórico com 16 tarefas", ratio);
        Assert.Equal("", BenchCpuPresentation.RatioText(21000, null, 16, 16, Inv));
        Assert.Equal("", BenchCpuPresentation.RatioText(21000, 0, 16, 16, Inv));
        Assert.Equal("21,000 pts", BenchCpuPresentation.EventValue(21000, 2100, Inv));
        Assert.Equal("2,100 pts", BenchCpuPresentation.EventValue(null, 2100, Inv));
        Assert.Equal("", BenchCpuPresentation.EventValue(null, null, Inv));
        Assert.Equal("Teste sustentado concluído.", BenchCpuPresentation.HistoryDetail(true));
        Assert.Equal("Benchmark concluído.", BenchCpuPresentation.HistoryDetail(false));
    }

    [Fact]
    public void LiveRows_ComESemLeitura()
    {
        var rows = BenchCpuPresentation.LiveRows("Ryzen 7", 16, 70.5f, 5200f, 120.25f, 99f, Inv);
        Assert.Equal(6, rows.Count);
        Assert.Equal("70.5 °C", rows[2].Value);
        Assert.Equal("5200 MHz", rows[3].Value);
        var sem = BenchCpuPresentation.LiveRows("Ryzen 7", 16, null, null, null, null, Inv);
        Assert.All(sem.Skip(2), r => Assert.Equal("—", r.Value));
    }

    [Fact]
    public void ValoresImplausiveis_NaoViramTextoNemExcecao()
    {
        Assert.Equal(1, BenchCpuPresentation.Fraction(15, 10));
        Assert.Equal(0, BenchCpuPresentation.Fraction(-5, 10));
        foreach (double f in new[] { double.NaN, double.PositiveInfinity, -1, 1.5 })
        {
            string status = BenchCpuPresentation.StatusText(
                "Multi-core", f, TimeSpan.FromSeconds(30), Inv);
            Assert.DoesNotContain("NaN", status);
            Assert.DoesNotContain("faltam ~-", status);
        }
        Assert.Equal("—", BenchCpuPresentation.ScoreText(double.NaN, Inv));
        Assert.Equal("", BenchCpuPresentation.RatioText(
            double.PositiveInfinity, 100, 16, 16, Inv));
        Assert.Equal("", BenchCpuPresentation.EventValue(double.NaN, null, Inv));
        var rows = BenchCpuPresentation.LiveRows(
            "Ryzen 7", 16, float.NaN, float.PositiveInfinity, -1f, 250f, Inv);
        Assert.Equal("—", rows[2].Value);
        Assert.Equal("—", rows[3].Value);
        Assert.Equal("—", rows[4].Value);
        Assert.Equal("100 %", rows[5].Value);
    }
}
