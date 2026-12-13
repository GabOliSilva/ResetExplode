using Xunit;

namespace ResetExplode.Tests;

public sealed class HistoryStoreTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "reset-explode-tests-" + Guid.NewGuid().ToString("N"));
    private string FilePath => Path.Combine(_folder, "history.json");

    [Fact]
    public void Append_PersisteEConsultaPorCategoria()
    {
        var store = new HistoryStore(FilePath);
        store.Append("benchmark", "GPU", "Concluído", "sucesso",
            new Dictionary<string, double> { ["score"] = 123.5, ["invalido"] = double.NaN });
        store.Append("categoria-invalida", "Sistema", "Evento");

        var reopened = new HistoryStore(FilePath);
        HistoryEvent item = Assert.Single(reopened.Query("benchmark"));
        Assert.Equal(123.5, item.Metrics["score"]);
        Assert.False(item.Metrics.ContainsKey("invalido"));
        Assert.Single(reopened.Query("sistema"));
        Assert.True(File.Exists(FilePath + ".bak"));
    }

    [Fact]
    public void Append_RespeitaRetencaoMaxima()
    {
        var store = new HistoryStore(FilePath);
        DateTimeOffset start = DateTimeOffset.UtcNow;
        for (int i = 0; i < HistoryStore.MaxEvents + 5; i++)
            store.Append("sistema", "Evento " + i, "", timestampUtc: start.AddSeconds(i));

        IReadOnlyList<HistoryEvent> events = store.Query(take: HistoryStore.MaxEvents + 100);
        Assert.Equal(HistoryStore.MaxEvents, events.Count);
        Assert.Equal("Evento " + (HistoryStore.MaxEvents + 4), events[0].Title);
    }

    [Fact]
    public void Corrompido_RecuperaDoBackup()
    {
        var store = new HistoryStore(FilePath);
        store.Append("diagnostico", "Primeiro", "ok");
        store.Append("diagnostico", "Segundo", "ok"); // gera .bak com o primeiro
        File.WriteAllText(FilePath, "{ corrompido");

        var recovered = new HistoryStore(FilePath);
        Assert.NotNull(recovered.LoadWarning);
        Assert.Equal("Primeiro", Assert.Single(recovered.Query()).Title);
    }

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, recursive: true);
    }
}
