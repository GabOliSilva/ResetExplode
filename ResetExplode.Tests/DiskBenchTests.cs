using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Benchmark de disco: nota, elegibilidade/rótulo de unidade e métricas
/// sem divisão por zero. Não acessa disco algum.
/// </summary>
public sealed class DiskBenchTests
{
    [Fact]
    public void Score_PonderaSequencialEIops()
    {
        // (1000+500)/2 + (10000+5000)/200 + 20000/2000 = 750 + 75 + 10
        Assert.Equal(835, DiskBench.ScoreOf(1000, 500, 10000, 5000, 20000));
        Assert.Equal(0, DiskBench.ScoreOf(0, 0, 0, 0, 0));
        var result = new DiskBenchResult("C:", 1024, 1000, 500, 10000, 5000, 10, 10, 20000);
        Assert.Equal(835, result.Score);
    }

    [Fact]
    public void Score_IgnoraNaoFinitosENegativos()
    {
        Assert.Equal(0, DiskBench.ScoreOf(double.NaN, double.PositiveInfinity, -5, double.NaN, -1));
        Assert.True(double.IsFinite(DiskBench.ScoreOf(100, double.NaN, 0, 0, 0)));
    }

    [Theory]
    [InlineData(DriveType.Fixed, true, 1536L << 20, true)]
    [InlineData(DriveType.Fixed, true, (1536L << 20) - 1, false)]
    [InlineData(DriveType.Removable, true, 1L << 40, true)]
    [InlineData(DriveType.Network, true, 1L << 40, false)]
    [InlineData(DriveType.Fixed, false, 1L << 40, false)]
    public void DriveEligible_TipoProntidaoEEspaco(DriveType type, bool ready, long free, bool expected) =>
        Assert.Equal(expected, DiskBench.DriveEligible(type, ready, free));

    // MF-DISCOS-ENUMERACAO: o pré-filtro que Drives() aplica antes
    // de ler TotalFreeSpace — rede e CD caem aqui, sem leitura cara.
    [Theory]
    [InlineData(DriveType.Fixed, true, true)]
    [InlineData(DriveType.Removable, true, true)]
    [InlineData(DriveType.Network, true, false)]
    [InlineData(DriveType.CDRom, true, false)]
    [InlineData(DriveType.Ram, true, false)]
    [InlineData(DriveType.Fixed, false, false)]
    [InlineData(DriveType.Removable, false, false)]
    public void DriveTypeEligible_SoTipoEProntidao(DriveType type, bool ready, bool expected) =>
        Assert.Equal(expected, DiskBench.DriveTypeEligible(type, ready));

    // MF-DISCOS-ENUMERACAO (carona do item 15): o par lido do
    // progresso é sempre um par que foi publicado junto — fase e
    // fração nunca se misturam entre publicações.
    [Fact]
    public void BenchProgress_PublicaParCoerente()
    {
        var progress = new BenchProgress();
        var inicial = progress.Read();
        Assert.Equal("Preparando…", inicial.Phase);
        Assert.Equal(0, inicial.Frac);
        progress.Publish("Lendo", 0.25);
        var lido = progress.Read();
        Assert.Equal("Lendo", lido.Phase);
        Assert.Equal(0.25, lido.Frac);
        progress.Publish("Concluído", 1.0);
        lido = progress.Read();
        Assert.Equal("Concluído", lido.Phase);
        Assert.Equal(1.0, lido.Frac);
    }

    [Theory]
    [InlineData(@"C:\", null, "C:")]
    [InlineData(@"C:\", "  ", "C:")]
    [InlineData(@"C:\", "SSD", "C: SSD")]
    [InlineData(null, "SSD", "SSD")]
    public void DriveLabel_Formata(string? root, string? label, string expected) =>
        Assert.Equal(expected, DiskBench.DriveLabel(root, label));

    [Fact]
    public void Metricas_SemDivisaoPorZero()
    {
        Assert.Equal(512, DiskBench.ThroughputMBs(1024, 2));
        Assert.Equal(0, DiskBench.ThroughputMBs(1024, 0));
        Assert.Equal(0, DiskBench.ThroughputMBs(0, 2));
        Assert.Equal(2500, DiskBench.Iops(10000, 4));
        Assert.Equal(0, DiskBench.Iops(10000, 0));
        Assert.Equal(0, DiskBench.Iops(0, 4));
        Assert.Equal(400, DiskBench.LatencyUs(4, 10000));
        Assert.Equal(0, DiskBench.LatencyUs(4, 0));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1024)]
    public void Run_TamanhoInvalido(long mb) =>
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            DiskBench.Run(@"C:\", mb, (_, _) => { }, CancellationToken.None));

    [Fact]
    public void Run_ArgumentosInvalidos()
    {
        Assert.Throws<ArgumentException>(() => DiskBench.Run("", 1024, (_, _) => { }, CancellationToken.None));
        Assert.Throws<ArgumentNullException>(() => DiskBench.Run(@"C:\", 1024, null!, CancellationToken.None));
    }
}

public sealed class SweepEligibleTests
{
    [Theory]
    [InlineData(DriveType.Fixed, true, true)]
    [InlineData(DriveType.Removable, true, true)]
    [InlineData(DriveType.Removable, false, false)]
    [InlineData(DriveType.Network, true, false)]
    [InlineData(DriveType.CDRom, true, false)]
    [InlineData(DriveType.Fixed, false, false)]
    public void SweepEligible_TipoEProntidao(DriveType type, bool ready, bool expected) =>
        Assert.Equal(expected, DriverManager.SweepEligible(type, ready));
}
