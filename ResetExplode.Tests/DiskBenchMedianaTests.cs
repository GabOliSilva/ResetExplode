using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// MF-DISKBENCH-MEDIANA (filha da MF-BENCH-REPETIBILIDADE-ROTULO):
/// o benchmark de disco publicava a vazão sequencial de UMA passada —
/// um soluço do sistema virava o número do disco. O protocolo passa a
/// ser a mediana de SequentialPasses passadas. Estatística pura com
/// distribuições conhecidas + guardas da fiação no motor.
/// </summary>
public sealed class DiskBenchMedianaTests
{
    [Fact]
    public void Mediana_TresPassadas_IgnoraOSoluco()
    {
        // 900, 300 (soluco), 880: a mediana e 880, nao a media (693).
        Assert.Equal(880, DiskBench.MedianOfPasses(new[] { 900.0, 300.0, 880.0 }));
    }

    [Fact]
    public void Mediana_UmaPassada_EhAEla()
        => Assert.Equal(500, DiskBench.MedianOfPasses(new[] { 500.0 }));

    [Fact]
    public void Mediana_Par_MediaDosDoisCentrais()
        => Assert.Equal(700, DiskBench.MedianOfPasses(new[] { 900.0, 500.0, 800.0, 600.0 }));

    [Fact]
    public void Mediana_PassadaInvalidaNaoEntra()
    {
        Assert.Equal(800, DiskBench.MedianOfPasses(
            new[] { double.NaN, 800.0, double.PositiveInfinity, 0.0, -5.0, 900.0, 700.0 }));
    }

    [Fact]
    public void Mediana_SemPassadaValida_EhZero()
    {
        Assert.Equal(0, DiskBench.MedianOfPasses(null));
        Assert.Equal(0, DiskBench.MedianOfPasses(Array.Empty<double>()));
        Assert.Equal(0, DiskBench.MedianOfPasses(new[] { 0.0, double.NaN, -1.0 }));
    }

    [Fact]
    public void Protocolo_TresPassadas()
        => Assert.Equal(3, DiskBench.SequentialPasses);

    // ---- guardas da fiacao no motor ----

    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static string Fonte(string rel) =>
        File.ReadAllText(Path.Combine(Raiz, rel)).Replace("\r\n", "\n");

    [Fact]
    public void Motor_SequencialUsaMedianaDasPassadas()
    {
        string fonte = Fonte("DiskBench.cs");
        Assert.Contains("double seqWrite = MedianOfPasses(writePasses);", fonte, StringComparison.Ordinal);
        Assert.Contains("double seqRead = MedianOfPasses(readPasses);", fonte, StringComparison.Ordinal);
        Assert.Contains("for (int pass = 0; pass < SequentialPasses; pass++)", fonte, StringComparison.Ordinal);
    }
}
