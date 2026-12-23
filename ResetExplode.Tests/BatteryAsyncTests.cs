using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// MF-BATERIA-ASYNC (frente 4 da fila do estudo de codigo de 2026-12-23;
/// auditoria N-2, checklist R-09): comportamento da leitura de bateria
/// assincrona e cancelavel, pela costura interna com provedor falso.
/// Consulta WMI real ja em voo nao e interrompivel pelo Windows — o
/// que estes testes provam e o desenho honesto em volta dela:
/// cancelar completa a leitura como cancelada SEM esperar o provedor,
/// o resgate do plano nunca roda depois do cancelamento, nenhuma
/// consulta nova parte (sem acumulo) e token pre-cancelado nao parte
/// consulta nenhuma.
/// </summary>
public sealed class BatteryAsyncTests
{
    private static BatteryQueryResult Vazia() =>
        new(new List<Dictionary<string, object?>>(), false, false);

    [Fact]
    public async Task CancelarNoMeio_NaoEsperaProvedor_NemResgata_NemAcumula()
    {
        using var portao = new ManualResetEventSlim(false);
        int partidas = 0;
        int resgates = 0;
        BatteryQueryResult ProvedorLento(string scope, string cls)
        {
            Interlocked.Increment(ref partidas);
            portao.Wait(TimeSpan.FromSeconds(30));
            return Vazia();
        }
        Task<string?> Resgate(CancellationToken ct)
        {
            Interlocked.Increment(ref resgates);
            return Task.FromResult<string?>("Equilibrado");
        }

        using var cts = new CancellationTokenSource();
        var leitura = BatteryInfo.ReadAsync(null, ProvedorLento, Resgate, cts.Token);

        // As 6 consultas partem juntas; com todas em voo, cancela.
        bool partiram = SpinWait.SpinUntil(
            () => Volatile.Read(ref partidas) == 6, TimeSpan.FromSeconds(10));
        Assert.True(partiram, "as 6 consultas deveriam partir em paralelo");
        cts.Cancel();

        // A leitura completa como cancelada sem esperar o provedor.
        Task feito = await Task.WhenAny(leitura, Task.Delay(TimeSpan.FromSeconds(5)));
        Assert.Same(leitura, feito);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => leitura);
        Assert.Equal(0, Volatile.Read(ref resgates));

        // Soltando o provedor, nada novo parte e o resgate nao roda:
        // a leitura cancelada nao faz trabalho nenhum atrasado.
        portao.Set();
        await Task.Delay(500);
        Assert.Equal(6, Volatile.Read(ref partidas));
        Assert.Equal(0, Volatile.Read(ref resgates));
    }

    [Fact]
    public async Task TokenPreCancelado_NenhumaConsultaParte()
    {
        int partidas = 0;
        BatteryQueryResult Provedor(string scope, string cls)
        {
            Interlocked.Increment(ref partidas);
            return Vazia();
        }
        Task<string?> Resgate(CancellationToken ct) =>
            Task.FromResult<string?>("Equilibrado");

        using var cts = new CancellationTokenSource();
        cts.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => BatteryInfo.ReadAsync(null, Provedor, Resgate, cts.Token));
        Assert.Equal(0, Volatile.Read(ref partidas));
    }

    [Fact]
    public async Task CaminhoFeliz_MontaSoOCartaoDeEnergiaComPlanoDoResgate()
    {
        int resgates = 0;
        BatteryQueryResult Provedor(string scope, string cls) => Vazia();
        Task<string?> Resgate(CancellationToken ct)
        {
            Interlocked.Increment(ref resgates);
            return Task.FromResult<string?>("Equilibrado");
        }

        var (cards, failed) = await BatteryInfo.ReadAsync(
            null, Provedor, Resgate, CancellationToken.None);

        Assert.False(failed);
        var unico = Assert.Single(cards);
        Assert.Equal("Energia", unico.Title);
        Assert.Equal(1, Volatile.Read(ref resgates));
        Assert.Contains(unico.Metrics,
            m => m.Key == "Plano de energia" && m.Value == "Equilibrado");
    }
}
