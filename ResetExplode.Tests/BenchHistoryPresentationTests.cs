using System.Globalization;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>Histórico de benchmarks: barras, corte por teste e ray tracing.</summary>
public sealed class BenchHistoryPresentationTests
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    private static readonly DateTime Day = new(2026, 12, 13, 14, 5, 0);

    private static BenchRun Run(double? multi, double? single, bool sustained = false, int dayOffset = 0) =>
        new(Day.AddDays(dayOffset), multi, single, sustained, "CPU");
    private static BenchRecord Rec(string test, double score, int dayOffset = 0, string summary = "s") =>
        new(Day.AddDays(dayOffset), test, score, summary);

    [Theory]
    [InlineData(50.0, 100.0, 0.5)]
    [InlineData(100.0, 100.0, 1.0)]
    [InlineData(150.0, 100.0, 1.0)]   // clamp: barra nunca passa do trilho
    [InlineData(-10.0, 100.0, 0.0)]
    [InlineData(50.0, 0.0, 0.0)]
    [InlineData(50.0, -100.0, 0.0)]
    [InlineData(null, 100.0, 0.0)]
    [InlineData(50.0, null, 0.0)]
    [InlineData(double.NaN, 100.0, 0.0)]
    [InlineData(50.0, double.NaN, 0.0)]
    [InlineData(double.PositiveInfinity, double.PositiveInfinity, 0.0)]
    public void Fraction_Guardas(double? value, double? best, double expected) =>
        Assert.Equal(expected, BenchHistoryPresentation.Fraction(value, best));

    [Fact]
    public void CpuRuns_RotulosValoresEFracoes()
    {
        var items = BenchHistoryPresentation.CpuRuns(new List<BenchRun>
        {
            Run(20000, 2000, sustained: true),
            Run(10000, null, dayOffset: -1),
            Run(null, 1000, dayOffset: -2),
            Run(null, null, dayOffset: -3),
        }, Inv);
        Assert.Equal(4, items.Count);
        Assert.Equal("13/12 14:05 · 10 min", items[0].Label);
        Assert.Equal("20,000 / 2,000", items[0].Value);
        Assert.Equal(1.0, items[0].Fraction);
        Assert.Equal("10,000 / —", items[1].Value);
        Assert.Equal(0.5, items[1].Fraction);
        Assert.Equal("— / 1,000", items[2].Value);
        Assert.Equal(0.5, items[2].Fraction); // sem multi, compara o single
        Assert.Equal("— / —", items[3].Value);
        Assert.Equal(0.0, items[3].Fraction);
        Assert.Empty(BenchHistoryPresentation.CpuRuns(new List<BenchRun>(), Inv));
    }

    [Fact]
    public void ForTest_SoMesmoTesteContraMelhor()
    {
        var records = new List<BenchRecord>
        {
            Rec("gpu", 500, summary: "novo"), Rec("sim", 9999), Rec("gpu", 250, -1, "velho"),
        };
        var items = BenchHistoryPresentation.ForTest(records, "gpu", Inv);
        Assert.Equal(new[] { "novo", "velho" }, items.Select(i => i.Value));
        Assert.Equal(new[] { 1.0, 0.5 }, items.Select(i => i.Fraction));
        Assert.Empty(BenchHistoryPresentation.ForTest(records, "mem", Inv));
    }

    [Fact]
    public void RtHistory_ComparaSoMesmoPresetEResolucao()
    {
        var records = new List<BenchRecord>
        {
            Rec("rt:alta:1440", 100, summary: "alta novo"),
            Rec("gpu", 9999),
            Rec("rt:normal:1440", 40, -1, "normal"),
            Rec("rt:alta:1440", 50, -2, "alta velho"),
        };
        var items = BenchHistoryPresentation.RtHistory(records, Inv);
        Assert.Equal(new[] { "alta novo", "normal", "alta velho" }, items.Select(i => i.Value));
        // "normal" é o melhor do seu grupo, mesmo com nota menor que o grupo "alta".
        Assert.Equal(new[] { 1.0, 1.0, 0.5 }, items.Select(i => i.Fraction));
    }

    [Theory]
    [InlineData("normal", "Normal")]
    [InlineData("extrema", "Extrema")]
    [InlineData("alta", "Alta")]
    [InlineData("desconhecido", "Alta")]
    [InlineData(null, "Alta")]
    public void RtPresetName_PadraoAlta(string? preset, string expected) =>
        Assert.Equal(expected, BenchHistoryPresentation.RtPresetName(preset));

    [Fact]
    public void Trim_DezPorTesteReordenadoPorData()
    {
        var records = new List<BenchRecord>();
        for (int i = 0; i < 12; i++)
        {
            records.Add(Rec("gpu", i, -i, $"gpu{i}"));
            records.Add(Rec("sim", i, -i, $"sim{i}"));
        }
        var trimmed = BenchHistoryPresentation.Trim(records);
        Assert.Equal(20, trimmed.Count);
        Assert.DoesNotContain(trimmed, r => r.Summary is "gpu10" or "gpu11" or "sim10" or "sim11");
        Assert.Equal(trimmed.OrderByDescending(r => r.Date).Select(r => r.Summary),
                     trimmed.Select(r => r.Summary));
    }

    [Fact]
    public void CpuRuns_UmInvalidoNaoZeraBarraDosValidos()
    {
        var items = BenchHistoryPresentation.CpuRuns(new[]
        {
            Run(1000, 500), Run(double.NaN, -1, dayOffset: 1), Run(500, 250, dayOffset: 2),
        }, Inv);
        Assert.Equal(1.0, items[0].Fraction);
        Assert.Equal(0.5, items[2].Fraction);
        Assert.Equal("— / —", items[1].Value);
    }
}
