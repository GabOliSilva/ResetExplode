using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Benchmark de memória: cadeia de latência, partição entre threads e
/// métricas de carregamento, sem medir nada.
/// </summary>
public sealed class MemoryBenchTests
{
    [Fact]
    public void CadeiaLatencia_UmUnicoCiclo()
    {
        const int lines = 128;
        long[] next = MemoryBench.BuildLatencyChain(lines, seed: 42);
        Assert.Equal(lines * 8, next.Length);
        var visited = new HashSet<long>();
        long p = 0;
        for (int i = 0; i < lines; i++)
        {
            Assert.True(visited.Add(p), "ciclo repetiu antes de cobrir todas as linhas");
            Assert.Equal(0, p % 8);
            p = next[p];
        }
        Assert.Equal(0, p); // voltou ao início: um único ciclo
        Assert.Equal(next, MemoryBench.BuildLatencyChain(lines, seed: 42)); // determinística
        Assert.Empty(MemoryBench.BuildLatencyChain(0, 42));
    }

    [Theory]
    [InlineData(100, 3)]
    [InlineData(10, 16)]
    [InlineData(134_217_728, 6)]
    public void Partition_CobreTudoSemSobrepor(int n, int threads)
    {
        int covered = 0;
        int expectedStart = 0;
        for (int t = 0; t < threads; t++)
        {
            var (start, length) = MemoryBench.Partition(n, threads, t);
            Assert.Equal(expectedStart, start);
            covered += length;
            expectedStart += length;
        }
        Assert.Equal(n, covered);
        Assert.Equal((0, 0), MemoryBench.Partition(n, threads, threads));
        Assert.Equal((0, 0), MemoryBench.Partition(0, 4, 0));
    }

    [Fact]
    public void Metricas_SemDivisaoPorZero()
    {
        Assert.Equal(80, MemoryBench.LatencyNs(1600, 20_000_000));
        Assert.Equal(0, MemoryBench.LatencyNs(1600, 0));
        Assert.Equal(10, MemoryBench.BandwidthGBs(10_000_000_000, 1));
        Assert.Equal(20, MemoryBench.BandwidthGBs(10_000_000_000, 1, multiplier: 2));
        Assert.Equal(0, MemoryBench.BandwidthGBs(1000, 0));
        Assert.Equal(512, MemoryBench.RateMBs(512L << 20, 1));
        Assert.Equal(0, MemoryBench.RateMBs(512L << 20, 0));
        Assert.Equal("asset0007.dat", MemoryBench.AssetName(7));
    }

    [Fact]
    public void LoadingMetrics_PacoteEAssets()
    {
        var (map, small, files) = MemoryBench.LoadingMetrics(
            packMB: 512, seqMBs: 1024, assetCount: 1000, assetBytes: 64 << 10, assetSeconds: 2);
        Assert.Equal(2.5, map);                    // 0,5 s do pacote + 2 s de assets
        Assert.Equal(31.25, small);                // 62,5 MB / 2 s
        Assert.Equal(500, files);
        var zero = MemoryBench.LoadingMetrics(512, 0, 1000, 64 << 10, 0);
        Assert.Equal((0, 0, 0), zero);
    }

    [Fact]
    public void Banda_PreCanceladaLancaSemMedir()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        Assert.Throws<OperationCanceledException>(() => MemoryBench.MeasureBandwidth(cts.Token));
    }
}
