using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Simulação de jogo: resumo da medição, grade espacial, partição paralela,
/// pontuação e campo de visão, sem rodar a simulação.
/// </summary>
public sealed class GameSimBenchTests
{
    [Fact]
    public void Summarize_VazioZeraTudo()
    {
        var r = GameSimBench.Summarize(Array.Empty<double>(), 2, 0, 0);
        Assert.Equal(0, r.AvgFps);
        Assert.Equal(0, r.Low1Fps);
        Assert.Equal(0, r.Frames);
        Assert.Equal(0, r.Score);
    }

    [Fact]
    public void Summarize_MediasEUmPorCentoLow()
    {
        // 100 frametimes de 1..100 ms: o índice de 99% cai no pior frame (100 ms)
        var times = Enumerable.Range(1, 100).Select(i => (double)i).ToList();
        var r = GameSimBench.Summarize(times, 2, mainMsTotal: 300, parallelMsTotal: 500);
        Assert.Equal(50, r.AvgFps);
        Assert.Equal(10, r.Low1Fps);
        Assert.Equal(3, r.MainThreadMs);
        Assert.Equal(5, r.ParallelMs);
        Assert.Equal(100, r.Frames);
        Assert.Equal(50, r.Score);
        // sem tempo decorrido não há FPS médio (sem infinito)
        Assert.Equal(0, GameSimBench.Summarize(times, 0, 0, 0).AvgFps);
    }

    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(999, 999, 63 * 64 + 63)]
    [InlineData(1000, 1000, 63 * 64 + 63)] // borda limitada à última célula
    [InlineData(-50, -50, 0)]
    [InlineData(500, 0, 32)]
    public void CellIndex_LimitaAsBordas(float x, float y, int expected) =>
        Assert.Equal(expected, GameSimBench.CellIndex(x, y));

    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    [InlineData(16)]
    [InlineData(128)]
    public void ChunkRange_CobreTudoSemSobrepor(int chunks)
    {
        int expectedStart = 0;
        for (int chunk = 0; chunk < chunks; chunk++)
        {
            var (start, end) = GameSimBench.ChunkRange(chunk, chunks, GameSimBench.Entities);
            Assert.Equal(expectedStart, start);
            Assert.True(end >= start);
            expectedStart = end;
        }
        Assert.Equal(GameSimBench.Entities, expectedStart);
        Assert.Equal((0, 0), GameSimBench.ChunkRange(0, 0, 100));
    }

    [Theory]
    [InlineData(0, 971, true)]
    [InlineData(0, 970, false)] // fronteira estrita
    [InlineData(1, 29, true)]
    [InlineData(1, 30, false)]
    [InlineData(0, 500, false)]
    [InlineData(1, 500, false)]
    public void IsScored_Fronteiras(byte team, float x, bool expected) =>
        Assert.Equal(expected, GameSimBench.IsScored(team, x));

    [Theory]
    [InlineData(0, 100, true)]
    [InlineData(120, 100, true)] // exatamente no cone: visível
    [InlineData(121, 100, false)]
    [InlineData(-121, 100, false)]
    [InlineData(0, 0, false)]
    [InlineData(0, -10, false)] // atrás da câmera
    public void IsVisible_ConeDaCamera(float dx, float dy, bool expected) =>
        Assert.Equal(expected, GameSimBench.IsVisible(dx, dy));
}
