using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Teste de estresse: dimensionamento de threads/RAM e padrão de verificação,
/// sem gerar carga alguma.
/// </summary>
public sealed class StressTesterTests
{
    [Theory]
    [InlineData(true, true, 8, 7)]
    [InlineData(true, true, 1, 1)]
    [InlineData(true, false, 8, 8)]
    [InlineData(false, true, 8, 0)]
    [InlineData(true, false, 0, 0)]
    public void CpuThreadCount_ReservaUmaParaRam(bool cpu, bool ram, int processors, int expected) =>
        Assert.Equal(expected, StressTester.CpuThreadCount(cpu, ram, processors));

    [Theory]
    [InlineData(10L << 30, 0.6, true, 6L << 30)]
    [InlineData(10L << 30, 0.05, true, 1L << 30)]
    [InlineData(10L << 30, 2.0, true, 9L << 30)]
    [InlineData(10L << 30, 0.9, false, 1L << 30)]
    [InlineData(0, 0.6, true, 0)]
    [InlineData(-5, 0.6, true, 0)]
    public void RamBytes_ClampETeto32Bits(long free, double fraction, bool is64, long expected) =>
        Assert.Equal(expected, StressTester.RamBytes(free, fraction, is64));

    [Fact]
    public void RamBytes_NaNUsaPadrao()
    {
        Assert.Equal(6L << 30, StressTester.RamBytes(10L << 30, double.NaN, true));
        Assert.Equal(6L << 30, StressTester.RamBytes(10L << 30, double.PositiveInfinity, true));
        Assert.Equal(0, StressTester.RamBytes(5L << 40, 0.6, true));
        Assert.Equal(1L << 30, StressTester.KbToBytesPlausivel(4_000_000_000_000_000));
        Assert.Equal(1L << 30, StressTester.KbToBytesPlausivel(-1));
        Assert.Equal(1L << 30, StressTester.KbToBytesPlausivel(0));
        Assert.Equal(8L << 30, StressTester.KbToBytesPlausivel(8L << 20));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData((128L << 20) - 1, 0)]
    [InlineData(128L << 20, 1)]
    [InlineData(384L << 20, 3)]
    [InlineData(-1, 0)]
    public void RamBlockCount_BlocosDe128MiB(long total, long expected) =>
        Assert.Equal(expected, StressTester.RamBlockCount(total));

    [Fact]
    public void Padrao_PreencheEContaErros()
    {
        var chunk = new long[1000];
        StressTester.FillPattern(chunk, 0x1234);
        Assert.Equal(0, StressTester.CountPatternErrors(chunk, 0x1234));
        chunk[10] ^= 1; chunk[500] = 0; chunk[999] ^= 2;
        Assert.Equal(3, StressTester.CountPatternErrors(chunk, 0x1234));
    }

    [Fact]
    public void Start_SemCpuESemRamNaoRoda()
    {
        var tester = new StressTester();
        tester.Start(cpu: false, ram: false);
        Assert.False(tester.Running);
        tester.Stop(); // idempotente
        Assert.False(tester.Running);
    }

    [Fact]
    public void FillPattern_CanceladoParaNoMeio()
    {
        var chunk = new long[4 * 1024 * 1024];
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        Assert.False(StressTester.FillPattern(chunk, 7, cts.Token));
        Assert.True(StressTester.FillPattern(chunk, 7, CancellationToken.None));
        Assert.Equal(0, StressTester.CountPatternErrors(chunk, 7));
    }

    [Fact]
    public void Stop_SemRodarEhIdempotenteENaoBloqueia()
    {
        using var tester = new StressTester();
        Assert.True(tester.Stop());
        Assert.True(tester.Stop());
    }
}
