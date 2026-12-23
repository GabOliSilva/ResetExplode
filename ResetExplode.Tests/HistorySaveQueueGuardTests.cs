using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// MF-HISTORICO-GRAVACAO-CUSTO (achado A-1 da reanálise fina de
/// 2026-12-23): a fila de gravação do HistoryStore era uma cadeia de
/// ContinueWith que crescia um elo por evento, para sempre, e cada
/// elo regravava o histórico inteiro sob a trava. A correção é um
/// laço de drenagem único com coalescência: rajada vira poucas
/// gravações físicas, sem perder evento nem trocar a ordem.
/// </summary>
public sealed class HistorySaveQueueGuardTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(),
        "reset-explode-tests-" + Guid.NewGuid().ToString("N"));
    private string FilePath => Path.Combine(_folder, "history.json");

    public void Dispose()
    {
        try { Directory.Delete(_folder, recursive: true); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    [Fact]
    public async Task RajadaCoalesceNumaPassadaSo()
    {
        var store = new HistoryStore(FilePath);
        using var entered = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        int hookCalls = 0;
        store.QueuedSavePassHookForTests = () =>
        {
            // Só a primeira passada é segurada: a rajada inteira chega
            // com a drenagem "em voo", como numa sessão longa real.
            if (Interlocked.Increment(ref hookCalls) == 1)
            {
                entered.Set();
                release.Wait(TimeSpan.FromSeconds(30));
            }
        };

        store.AppendQueued("sistema", "Evento 0", "");
        Assert.True(entered.Wait(TimeSpan.FromSeconds(30)),
            "a drenagem não começou");
        for (int i = 1; i < 50; i++)
            store.AppendQueued("sistema", "Evento " + i, "");
        release.Set();
        await store.FlushQueuedSavesAsync();

        Assert.Equal(1, store.QueuedSavePasses);
        var reopened = new HistoryStore(FilePath);
        Assert.Equal(50, reopened.Query("sistema", take: 100).Count);
    }

    [Fact]
    public async Task RajadaSemGanchoPersisteTudo()
    {
        var store = new HistoryStore(FilePath);
        for (int i = 0; i < 30; i++)
            store.AppendQueued("benchmark", "Evento " + i, "");
        await store.FlushQueuedSavesAsync();

        Assert.False(store.HasPendingSave);
        var reopened = new HistoryStore(FilePath);
        Assert.Equal(30, reopened.Query("benchmark", take: 100).Count);
        // Coalescência estrutural: nunca uma gravação por evento.
        Assert.True(store.QueuedSavePasses < 30,
            $"passadas={store.QueuedSavePasses} para 30 eventos");
    }

    [Fact]
    public void FonteSemCadeiaDeContinueWith()
    {
        string fonte = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "HistoryStore.cs"));
        Assert.DoesNotContain("_saveQueue", fonte);
        Assert.DoesNotContain(".ContinueWith(", fonte);
        Assert.Contains("DrainQueuedSaves", fonte);
        Assert.Contains("_saveRunning", fonte);
    }
}
