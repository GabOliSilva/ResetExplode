using Xunit;

namespace ResetExplode.Tests;

public sealed class FrameStatisticsTests
{
    private static double[] Every(double stepMs, int count, double startMs = 0) =>
        Enumerable.Range(0, count).Select(i => startMs + i * stepMs).ToArray();

    [Fact]
    public void Compute_RitmoEstavel_FpsFrametimeELowCoincidem()
    {
        // 101 apresentações a cada 10 ms = 100 FPS exatos por 1 s.
        var stats = FrameStatistics.Compute(42, "jogo", Every(10, 101));
        Assert.NotNull(stats);
        Assert.Equal(42, stats!.ProcessId);
        Assert.Equal("jogo", stats.ProcessName);
        Assert.Equal(100, stats.Fps, precision: 6);
        Assert.Equal(10, stats.FrameTimeMs, precision: 6);
        Assert.Equal(100, stats.Low1Fps, precision: 6);
        Assert.Equal(100, stats.RecentFrameTimes.Count);
        Assert.All(stats.RecentFrameTimes, t => Assert.Equal(10, t, precision: 6));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void Compute_MenosDeTresApresentacoes_RetornaNull(int count)
    {
        Assert.Null(FrameStatistics.Compute(1, "jogo", Every(10, count)));
    }

    [Fact]
    public void Compute_FpsUsaSoOUltimoSegundo()
    {
        // Uma apresentação antiga (5 s antes) não entra no FPS do último segundo.
        double[] ts = new[] { 0.0 }.Concat(Every(10, 101, startMs: 5000)).ToArray();
        var stats = FrameStatistics.Compute(1, "jogo", ts);
        Assert.NotNull(stats);
        Assert.Equal(100, stats!.Fps, precision: 6);
    }

    [Fact]
    public void Compute_Low1_MediaDosPioresUmPorCento()
    {
        // 197 intervalos de 10 ms e 2 travadas de 100 ms: piores 1% (2 frames) são as travadas.
        var ts = new List<double> { 0 };
        for (int i = 0; i < 197; i++) ts.Add(ts[^1] + 10);
        ts.Add(ts[^1] + 100);
        ts.Add(ts[^1] + 100);
        var stats = FrameStatistics.Compute(1, "jogo", ts);
        Assert.NotNull(stats);
        Assert.Equal(10, stats!.Low1Fps, precision: 6);
    }

    [Fact]
    public void Compute_RecentesLimitadosAosUltimos120()
    {
        var stats = FrameStatistics.Compute(1, "jogo", Every(10, 301));
        Assert.NotNull(stats);
        Assert.Equal(FrameStatistics.RecentCount, stats!.RecentFrameTimes.Count);
    }

    [Fact]
    public void Compute_InstantesIguais_NaoDividePorZero()
    {
        var stats = FrameStatistics.Compute(1, "jogo", new double[] { 100, 100, 100 });
        Assert.NotNull(stats);
        Assert.Equal(0, stats!.Fps);
        Assert.Equal(0, stats.FrameTimeMs);
        Assert.Equal(0, stats.Low1Fps);
    }

    [Fact]
    public void Compute_InstanteInvalidoOuForaDeOrdemEDescartado()
    {
        var stats = FrameStatistics.Compute(1, null,
            new double[] { 0, 10, double.NaN, 5, 20, double.PositiveInfinity, 30 });
        Assert.NotNull(stats);
        Assert.Equal("", stats!.ProcessName);
        Assert.Equal(100, stats.Fps, precision: 0);
        Assert.All(stats.RecentFrameTimes, t => Assert.True(double.IsFinite(t) && t >= 0));
        Assert.Null(FrameStatistics.Compute(1, "jogo", null));
        Assert.Null(FrameStatistics.Compute(1, "jogo", new double[] { double.NaN, 1, 2 }));
    }

    [Fact]
    public void StalePids_SoQuemPassouDoLimite()
    {
        var lastSeen = new Dictionary<int, long> { [10] = 0, [20] = 5, [30] = 9 };
        var stale = FrameStatistics.StalePids(lastSeen, t => 10 - t, maxAgeSeconds: 4);
        Assert.Equal(new[] { 10, 20 }, stale.OrderBy(x => x));
    }

    [Fact]
    public void Compute_RajadaDePresentsNaoViraFpsAbsurdo()
    {
        // 200 presents em ~2 ms (carregamento/menu): sem teto o FPS
        // passava de 100 mil no overlay e no gargalo.
        var ts = new List<double>();
        for (int i = 0; i < 200; i++) ts.Add(i * 0.01);
        var stats = FrameStatistics.Compute(1, "jogo", ts);
        Assert.NotNull(stats);
        Assert.Equal(0, stats!.Fps);
        Assert.Equal(0, stats.FrameTimeMs);
        Assert.Equal(0, stats.Low1Fps);
    }

    [Fact]
    public void Compute_SemFpsNoUltimoSegundo_Low1TambemSemLeitura()
    {
        // Janela normal (500 frames a 10 ms) seguida de rajada no último
        // segundo: FPS vira sem leitura e o 1% low antigo não fica
        // publicado ao lado dele.
        var ts = Every(10, 500).ToList();
        double burst = ts[^1] + 3010; // pausa e rajada só no último segundo
        for (int i = 0; i < 300; i++) ts.Add(burst + i * 0.01);
        var stats = FrameStatistics.Compute(1, "jogo", ts);
        Assert.NotNull(stats);
        Assert.Equal(0, stats!.Fps);
        Assert.Equal(0, stats.Low1Fps);
    }

    [Fact]
    public void Compute_Low1SoComCemFrametimesValidos()
    {
        // 50 frames com uma travada de carregamento: 1% low ainda é
        // sem leitura (0), não a travada disfarçada de estatística.
        var ts = new List<double> { 0 };
        for (int i = 0; i < 49; i++) ts.Add(ts[^1] + 10);
        ts.Add(ts[^1] + 200);
        var stats = FrameStatistics.Compute(1, "jogo", ts);
        Assert.NotNull(stats);
        Assert.Equal(0, stats!.Low1Fps);
    }

    // Decisão como número (0=Admit, 1=PruneThenAdmit, 2=Reject): Theory
    // com enum aninhado já quebrou o CI neste projeto; int não quebra.
    [Theory]
    [InlineData(0, 0, 512, 0)]
    [InlineData(511, 0, 512, 0)]
    [InlineData(512, 0, 512, 2)]
    [InlineData(512, 1, 512, 1)]
    [InlineData(600, 100, 512, 1)]
    [InlineData(600, 88, 512, 2)]
    [InlineData(512, -5, 512, 2)]
    [InlineData(512, 9999, 512, 1)]
    [InlineData(0, 0, 0, 2)]
    [InlineData(0, 0, -1, 2)]
    public void DecideNewPid_TetoPodaERecusa(int tracked, int stale, int max, int expected) =>
        Assert.Equal(expected, (int)FrameStatistics.DecideNewPid(tracked, stale, max));

    [Theory]
    [InlineData(3, 0.0, true)]
    [InlineData(3, 2.0, true)]
    [InlineData(100, 1.5, true)]
    [InlineData(2, 0.0, false)]
    [InlineData(0, 0.0, false)]
    [InlineData(3, 2.01, false)]
    [InlineData(3, double.NaN, false)]
    [InlineData(3, double.PositiveInfinity, false)]
    public void HasFreshStats_BaseMinimaEFrameRecente(int count, double ageSeconds, bool expected) =>
        Assert.Equal(expected, FrameStatistics.HasFreshStats(count, ageSeconds));

    [Fact]
    public void EnqueueCapped_JanelaETetoSemCrescerSemFim()
    {
        var q = new Queue<double>();
        for (int i = 0; i < 100; i++)
            FrameStatistics.EnqueueCapped(q, i * 200, windowMs: 10_000, maxCount: 1_000);
        Assert.True(q.Count <= 51); // só a janela de 10 s fica
        Assert.Equal(19_800, q.Last());

        var burst = new Queue<double>();
        for (int i = 0; i < 5_000; i++)
            FrameStatistics.EnqueueCapped(burst, i * 0.01, windowMs: 10_000, maxCount: 100);
        Assert.Equal(100, burst.Count); // rajada descarta o mais antigo
        Assert.Equal(49.99, burst.Last(), precision: 2);

        FrameStatistics.EnqueueCapped(burst, double.NaN, 10_000, 100);
        FrameStatistics.EnqueueCapped(burst, double.PositiveInfinity, 10_000, 100);
        Assert.Equal(100, burst.Count); // não finito não entra
    }
}
