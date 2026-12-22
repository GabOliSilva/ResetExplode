using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// MF-HISTORICO-FILA (C3): a gravação do histórico pela tela roda em
/// fila de fundo. O evento entra na memória na hora, persiste após a
/// drenagem e, se a gravação falhar, sai da memória — a mesma
/// semântica de rollback do Append síncrono.
/// </summary>
public sealed class HistoryQueueTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "reset-explode-tests-" + Guid.NewGuid().ToString("N"));
    private string FilePath => Path.Combine(_folder, "history.json");

    public void Dispose()
    {
        try { if (Directory.Exists(_folder)) Directory.Delete(_folder, recursive: true); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    [Fact]
    public async Task AppendQueued_VisivelNaHoraEPersisteAposDrenagem()
    {
        var store = new HistoryStore(FilePath);
        store.AppendQueued("benchmark", "GPU", "Concluído", "sucesso",
            new Dictionary<string, double> { ["score"] = 42 });
        store.AppendQueued("sistema", "Sistema", "Evento");

        // Memória enxerga na hora, antes de qualquer gravação terminar.
        Assert.Equal(2, store.Query(take: 10).Count);

        await store.FlushQueuedSavesAsync();

        Assert.False(store.HasPendingSave);
        var reopened = new HistoryStore(FilePath);
        Assert.Equal(42, Assert.Single(reopened.Query("benchmark")).Metrics["score"]);
        Assert.Single(reopened.Query("sistema"));
    }

    [Fact]
    public async Task AppendQueued_OrdemEDepoisDoSincronoPersistemJuntos()
    {
        var store = new HistoryStore(FilePath);
        DateTimeOffset start = DateTimeOffset.UtcNow.AddHours(-1);
        for (int i = 0; i < 10; i++)
            store.AppendQueued("sistema", "Evento " + i, "",
                timestampUtc: start.AddSeconds(i));
        // Síncrono no meio da fila: grava o estado inteiro, inclusive
        // o que a fila ainda não gravou, sem duplicar nem perder.
        store.Append("sistema", "Sincrono", "", timestampUtc: start.AddSeconds(100));

        await store.FlushQueuedSavesAsync();

        var reopened = new HistoryStore(FilePath);
        var titles = reopened.Query(take: 20).Select(e => e.Title).ToArray();
        Assert.Equal(11, titles.Length);
        Assert.Equal("Sincrono", titles[0]);
        Assert.Contains("Evento 0", titles);
        Assert.Contains("Evento 9", titles);
    }

    [Fact]
    public async Task AppendQueued_FalhaDeGravacaoRetiraEventoDaMemoria()
    {
        var store = new HistoryStore(FilePath);
        store.Append("sistema", "Antigo", "ok");

        // Pasta vira arquivo: gravar passa a falhar de verdade.
        Directory.Delete(_folder, recursive: true);
        File.WriteAllText(_folder, "bloqueio");
        try
        {
            store.AppendQueued("sistema", "Novo", "não grava");

            await store.FlushQueuedSavesAsync();

            // Rollback da fila: sem gravação, sem evento na memória.
            Assert.Equal("Antigo", Assert.Single(store.Query()).Title);
            Assert.False(store.HasPendingSave);
        }
        finally { File.Delete(_folder); }

        // Depois da falha, a fila segue viva: o próximo evento grava.
        store.AppendQueued("sistema", "Depois", "ok");
        await store.FlushQueuedSavesAsync();
        Assert.Equal(new[] { "Depois", "Antigo" },
            new HistoryStore(FilePath).Query().Select(e => e.Title).ToArray());
    }

    [Fact]
    public async Task AppendQueued_LimpezaSincronaNaoRessuscitaEventoDaFila()
    {
        var store = new HistoryStore(FilePath);
        store.AppendQueued("sistema", "Efemero", "ok");
        // Clear grava o vazio na hora e confirma o estado no disco:
        // a passada da fila depois disso não pode ressuscitar o evento.
        store.Clear();

        await store.FlushQueuedSavesAsync();

        Assert.Empty(store.Query());
        Assert.Empty(new HistoryStore(FilePath).Query());
    }

    [Fact]
    public async Task AppendQueued_Concorrente_NaoPerdeNemDuplica()
    {
        var store = new HistoryStore(FilePath);
        var producers = Enumerable.Range(0, 4).Select(p => Task.Run(() =>
        {
            for (int i = 0; i < 25; i++)
                store.AppendQueued("sistema", $"P{p}-{i}", "ok");
        })).ToArray();
        await Task.WhenAll(producers);
        await store.FlushQueuedSavesAsync();

        Assert.Equal(100, store.Query(take: 200).Count);
        Assert.Equal(100,
            new HistoryStore(FilePath).Query(take: 200).Count);
    }

    [Fact]
    public async Task AppendQueued_RetencaoMaximaValeNaFila()
    {
        var store = new HistoryStore(FilePath);
        DateTimeOffset start = DateTimeOffset.UtcNow.AddHours(-2);
        for (int i = 0; i < HistoryStore.MaxEvents + 5; i++)
            store.AppendQueued("sistema", "Evento " + i, "",
                timestampUtc: start.AddSeconds(i));
        await store.FlushQueuedSavesAsync();

        Assert.Equal(HistoryStore.MaxEvents, store.Query(take: 2000).Count);
        var reopened = new HistoryStore(FilePath);
        Assert.Equal(HistoryStore.MaxEvents, reopened.Query(take: 2000).Count);
        Assert.DoesNotContain(reopened.Query(take: 2000),
            e => e.Title == "Evento 0");
    }

    [Fact]
    public async Task Flush_SemNadaPendente_CompletaNaHora()
    {
        var store = new HistoryStore(FilePath);
        Task flush = store.FlushQueuedSavesAsync();
        Assert.True(flush.IsCompleted);
        await flush;
        Assert.False(store.HasPendingSave);
    }
}
