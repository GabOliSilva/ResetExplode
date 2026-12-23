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

    // MF-STRESS-PARTIDA (item 1): o dimensionamento da RAM (consulta
    // WMI) rodava na thread de quem chamava Start — a thread da
    // janela. Agora o provedor só pode ser chamado de dentro do
    // worker de RAM. 200 MiB livres × 0,6 = 120 MiB pedidos, abaixo
    // de um bloco de 128 MiB: nenhum bloco é alocado de verdade.
    [Fact]
    public void Start_Ram_DimensionaForaDaThreadChamadora()
    {
        int chamadora = Thread.CurrentThread.ManagedThreadId;
        int threadDoProvedor = -1;
        using var tester = new StressTester(
            freeMemoryProvider: () =>
            {
                threadDoProvedor = Thread.CurrentThread.ManagedThreadId;
                return 200L << 20;
            },
            threadLauncher: null);
        tester.Start(cpu: false, ram: true, ramFraction: 0.6);
        Assert.True(SpinWait.SpinUntil(() => tester.RamAllocationDone, TimeSpan.FromSeconds(10)),
            "a alocação (dimensionamento) não terminou");
        Assert.NotEqual(-1, threadDoProvedor);
        Assert.NotEqual(chamadora, threadDoProvedor);
        Assert.Equal(120L << 20, tester.MemoryRequestedBytes);
        Assert.True(SpinWait.SpinUntil(() => tester.Stop(), TimeSpan.FromSeconds(10)),
            "o Stop não concluiu");
        Assert.False(tester.Running);
    }

    // MF-STRESS-PARTIDA (item 3): falha ao subir uma thread no meio
    // da partida deixava Running preso em verdadeiro para sempre.
    // O rollback cancela, espera e limpa: Start relança a exceção e
    // um novo início funciona. MF-STRESS-SLEEP-UI: a espera/limpeza
    // do rollback saiu da thread chamadora para uma tarefa de fundo,
    // então o estado limpa EM SEGUIDA (espera com teto aqui), não
    // mais de forma síncrona antes do relançamento.
    [Fact]
    public void Start_FalhaAoSubirThread_RevertePartidaELiberaNovoInicio()
    {
        int lancamentos = 0;
        using var tester = new StressTester(
            freeMemoryProvider: null,
            threadLauncher: t =>
            {
                if (Interlocked.Increment(ref lancamentos) == 2)
                    throw new InvalidOperationException("falha injetada na partida");
                t.Start();
            });
        Assert.Throws<InvalidOperationException>(() => tester.Start(cpu: true, ram: false));
        Assert.True(SpinWait.SpinUntil(() => !tester.Running, TimeSpan.FromSeconds(10)),
            "o rollback em fundo não limpou o estado da partida falha");
        Assert.True(tester.Stop());
        tester.Start(cpu: true, ram: false);
        Assert.True(tester.Running);
        Assert.True(SpinWait.SpinUntil(() => tester.Stop(), TimeSpan.FromSeconds(10)),
            "o Stop não concluiu");
        Assert.False(tester.Running);
    }
}
