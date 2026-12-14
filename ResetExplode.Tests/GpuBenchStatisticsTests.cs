using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Estatística compartilhada dos benchmarks de GPU e resultado do ray tracing
/// (mediana, variação, confiabilidade e nota), sem rodar benchmark nenhum.
/// </summary>
public sealed class GpuBenchStatisticsTests
{
    [Fact]
    public void Summarize_VazioEZeros()
    {
        Assert.Equal((0.0, 0.0, 0), GpuBenchStatistics.Summarize(Array.Empty<double>()));
        Assert.Equal((0.0, 0.0, 0), GpuBenchStatistics.Summarize(new double[] { 0, 0, 0 }));
    }

    [Fact]
    public void Summarize_MediaEUmPorCentoLow()
    {
        // 100 frametimes de 10 ms = 1 s a 100 FPS
        var steady = Enumerable.Repeat(10.0, 100).ToList();
        Assert.Equal((100.0, 100.0, 100), GpuBenchStatistics.Summarize(steady));
        // 1..100 ms: soma 5,05 s; pior 1% de 100 frames é 1 frame (100 ms → 10 FPS)
        var ramp = Enumerable.Range(1, 100).Select(i => (double)i).ToList();
        var (avg, low, frames) = GpuBenchStatistics.Summarize(ramp);
        Assert.Equal(100 / 5.05, avg, precision: 10);
        Assert.Equal(10, low);
        Assert.Equal(100, frames);
    }

    [Fact]
    public void Low1_MediaDosPioresUmPorCento()
    {
        // 990 frames de 10 ms + 10 travadas de 20..110 ms: média dos
        // piores 1% = 65 ms -> ~15,4 FPS. O antigo índice de 99%
        // pegava 20 ms (50 FPS) e escondia a cauda.
        var times = Enumerable.Repeat(10.0, 990)
            .Concat(Enumerable.Range(2, 10).Select(i => i * 10.0)).ToList();
        Assert.Equal(1000.0 / 65, GpuBenchStatistics.Low1Fps(times), precision: 6);
        // Poucos frames: pior 1% é pelo menos 1 frame (50 ms -> 20 FPS).
        Assert.Equal(20, GpuBenchStatistics.Low1Fps(
            Enumerable.Range(1, 50).Select(i => (double)i).ToList()), precision: 6);
        // Zero/NaN/infinito não entram; vazio é sem leitura.
        Assert.Equal(100, GpuBenchStatistics.Low1Fps(
            new[] { 10.0, 0.0, double.NaN, double.PositiveInfinity }), precision: 6);
        Assert.Equal(0, GpuBenchStatistics.Low1Fps(Array.Empty<double>()));
        Assert.Equal(0, GpuBenchStatistics.Low1Fps(null));
    }

    [Fact]
    public void Summarize_AquecimentoForaDasContasEmPassadaLonga()
    {
        // 2 s de aquecimento travado (20 x 100 ms) + 1000 frames de
        // 10 ms: com aquecimento, média e 1% low são os da cena.
        var times = Enumerable.Repeat(100.0, 20)
            .Concat(Enumerable.Repeat(10.0, 1000)).ToList();
        var (avg, low, frames) = GpuBenchStatistics.Summarize(times, warmupMs: 2000);
        Assert.Equal(100, avg, precision: 6);
        Assert.Equal(100, low, precision: 6);
        Assert.Equal(1000, frames);
        // Passada curta demais após o aquecimento: usa tudo, sem inventar.
        var curta = GpuBenchStatistics.Summarize(
            Enumerable.Repeat(10.0, 50).ToList(), warmupMs: 2000);
        Assert.Equal(50, curta.Frames);
        Assert.Equal(100, curta.AvgFps, precision: 6);
    }

    [Fact]
    public void Summarize_FrametimeInvalidoEhDescartado()
    {
        // Um frametime inválido não zera nem infla a passada inteira.
        var (avg, low, frames) = GpuBenchStatistics.Summarize(
            new[] { 10.0, 10.0, double.PositiveInfinity, double.NaN, -900.0, 0.0 });
        Assert.Equal(100, avg);
        Assert.Equal(100, low);
        Assert.Equal(2, frames);
    }

    [Fact]
    public void RtResult_PassadaInvalidaForaDaMediana()
    {
        foreach (double invalida in new[] { 0.0, double.NaN, double.PositiveInfinity, -5.0 })
        {
            var r = Result(invalida, 100, 100);
            Assert.Equal(100, r.MedianFps);
            Assert.Equal(0, r.VariationPct);
            Assert.Equal(1000, r.Score);
        }
    }

    private static GpuRtResult Result(params double[] fps) =>
        new(fps.Select(f => new RtPass(f, f / 2, 1000)).ToList(), 1920, 1080, "alta", "GPU", 0);

    [Fact]
    public void RtResult_MedianaVariacaoENota()
    {
        var r = Result(100, 102, 101);
        Assert.Equal(101, r.MedianFps);
        Assert.Equal(50.5, r.MedianLow1);
        Assert.Equal(2.0 / 101 * 100, r.VariationPct, precision: 10);
        Assert.True(r.Reliable);
        Assert.Equal(1010, r.Score);
        Assert.Equal(100.5, Result(100, 101).MedianFps); // mediana par
        Assert.False(Result(100, 101).Reliable);         // menos de 3 passadas
        Assert.False(Result(100, 110, 90).Reliable);     // variação alta
    }

    [Fact]
    public void RtResult_SemFpsPositivoNaoEhConfiavel()
    {
        Assert.False(Result(0, 0, 0).Reliable);
        Assert.False(Result(-10, -10, -10).Reliable);
        var empty = Result();
        Assert.Equal(0, empty.MedianFps);
        Assert.Equal(0, empty.VariationPct);
        Assert.False(empty.Reliable);
        Assert.Equal(0, empty.Score);
    }

    [Fact]
    public void RtResult_PassadasAusentesToleradas()
    {
        var r = new GpuRtResult(null!, 1920, 1080, "alta", "GPU", 0);
        Assert.Equal(0, r.MedianFps);
        Assert.False(r.Reliable);
        var withNull = new GpuRtResult(new RtPass[] { null!, new(100, 50, 10), new(100, 50, 10), new(100, 50, 10) },
                                       1920, 1080, "alta", "GPU", 0);
        Assert.Equal(100, withNull.MedianFps);
        Assert.True(withNull.Reliable);
    }

    [Theory]
    [InlineData("normal", 2, 2, 12)]
    [InlineData("alta", 4, 3, 36)]
    [InlineData("extrema", 8, 4, 96)]
    [InlineData("desconhecido", 4, 3, 36)] // cai no padrão
    [InlineData(null, 4, 3, 36)]
    public void Quality_PorPreset(string? preset, uint spp, uint bounces, double rays)
    {
        Assert.Equal((spp, bounces), GpuRtBench.QualityFor(preset));
        Assert.Equal(rays, GpuRtBench.RaysPerPixelFor(preset));
    }

    [Fact]
    public void GameResult_Nota()
    {
        Assert.Equal(600, new GpuGameResult(60, 50, 100, 2, 1920, 1080, "GPU").Score);
        Assert.Equal(0, new GpuGameResult(0, 0, 0, 0, 1920, 1080, "GPU").Score);
    }
}
