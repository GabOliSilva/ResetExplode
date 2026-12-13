using Xunit;

namespace ResetExplode.Tests;

/// <summary>Apresentação do gargalo e filtro de busca.</summary>
public sealed class BottleneckPresentationTests
{
    [Theory]
    [InlineData(1.0, 0.5)]
    [InlineData(0.4, 0.0)]
    [InlineData(2.5, 1.0)]
    [InlineData(0.1, 0.0)]
    [InlineData(10.0, 1.0)]
    [InlineData(0.0, 0.5)]
    [InlineData(-1.0, 0.5)]
    [InlineData(double.NaN, 0.5)]
    public void BalanceFraction_EscalaLogaritmica(double ratio, double expected) =>
        Assert.Equal(expected, BottleneckPresentation.BalanceFraction(ratio), precision: 9);

    [Fact]
    public void Meter_LeituraAusenteEClamp()
    {
        Assert.Equal(("Carga", "—", 0.0),
                     (BottleneckPresentation.Meter("Carga", null).Label,
                      BottleneckPresentation.Meter("Carga", null).Value,
                      BottleneckPresentation.Meter("Carga", null).Fraction));
        var over = BottleneckPresentation.Meter("Carga", 150);
        Assert.Equal("150 %", over.Value);
        Assert.Equal(1.0, over.Fraction);
        Assert.Equal("—", BottleneckPresentation.Meter("Carga", double.NaN).Value);
        Assert.Equal("50 % (pico)", BottleneckPresentation.Meter("Carga", 50, " (pico)").Value);
    }

    [Fact]
    public void LiveMeters_OrdemETemperaturas()
    {
        var s = new LoadSample(98, 40, 85, "núcleo 3", 58, 45, 72, 65, false, 120);
        var meters = BottleneckPresentation.LiveMeters(s);
        Assert.Equal(6, meters.Length);
        Assert.Equal("98 %", meters[0].Value);
        Assert.Equal("Núcleo mais ocupado (núcleo 3)", meters[2].Label);
        Assert.Equal("72 °C / 65 °C", meters[5].Value);
        Assert.Equal(0.72, meters[5].Fraction, precision: 9);
        var empty = BottleneckPresentation.LiveMeters(
            new LoadSample(null, null, null, null, null, null, null, null, false, null));
        Assert.All(empty, m => Assert.Equal(0.0, m.Fraction));
        Assert.Equal("— / —", empty[5].Value);
    }

    [Fact]
    public void DistributionESummary()
    {
        var dist = BottleneckPresentation.DistributionMeters(
            new List<(Limiter, double)> { (Limiter.Gpu, 70), (Limiter.Cpu, 30) });
        Assert.EndsWith("— % do tempo", dist[0].Label);
        Assert.Equal("70 %", dist[0].Value);
        Assert.Equal(0.7, dist[0].Fraction, precision: 9);

        Assert.Equal("FPS médio 120 · GPU média 98 % · VRAM máx. 58 %",
                     BottleneckPresentation.SessionSummary(120, 98, null, null, 58, null));
        Assert.Equal("", BottleneckPresentation.SessionSummary(null, null, null, null, null, null));
    }

    [Fact]
    public void SearchFilter_CategoriaETexto()
    {
        Assert.False(SearchFilter.IsActive(null, ""));
        Assert.True(SearchFilter.IsActive("Temperaturas", ""));
        Assert.True(SearchFilter.IsActive(null, "gpu"));

        Assert.True(SearchFilter.SensorMatches(null, "", "Temperaturas", "GPU Core", "RTX"));
        Assert.True(SearchFilter.SensorMatches("Temperaturas", "gpu", "Temperaturas", "GPU Core", "RTX"));
        Assert.True(SearchFilter.SensorMatches(null, "rtx", "Cargas", "GPU Core", "RTX 4070"));
        Assert.False(SearchFilter.SensorMatches("Cargas", "gpu", "Temperaturas", "GPU Core", "RTX"));
        Assert.False(SearchFilter.SensorMatches(null, "cpu", "Temperaturas", "GPU Core", "RTX"));
        // Acento não casa sem acento (ordinal), campo nulo não quebra.
        Assert.False(SearchFilter.TextMatches("nucleo", "Núcleo 3"));
        Assert.False(SearchFilter.TextMatches("gpu", null, null));
        Assert.True(SearchFilter.TextMatches("", null));
    }
}
