using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Importação do histórico: merge por Id com prévia, futuro/sensível/
/// caminho rejeitado ou omitido e arquivo atual intacto em recusa.
/// </summary>
public sealed class HistoryImportTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(),
        "reset-explode-tests-" + Guid.NewGuid().ToString("N"));
    private string FilePath => Path.Combine(_folder, "history.json");
    private static readonly DateTimeOffset Now =
        new(2026, 12, 13, 12, 0, 0, TimeSpan.Zero);

    private HistoryStore StoreWithExisting()
    {
        var store = new HistoryStore(FilePath);
        store.Append("benchmark", "Local", "ok", "sucesso",
            new Dictionary<string, double> { ["score:gpu"] = 1000 },
            Now.AddDays(-1));
        return store;
    }

    [Fact]
    public void Importar_RoundtripMesclaSemDuplicar()
    {
        HistoryStore source = StoreWithExisting();
        string exported = source.ExportJson();
        string existingId = source.Query()[0].Id;

        var targetFolder = Path.Combine(_folder, "outro");
        var target = new HistoryStore(Path.Combine(targetFolder, "history.json"));
        target.Append("sistema", "Outro local", "ok", timestampUtc: Now.AddHours(-1));

        Assert.True(target.TryPreviewImport(exported, Now, out var preview, out string error), error);
        Assert.Equal(1, preview!.NewCount);
        Assert.Equal(0, preview.DuplicateCount);
        Assert.Equal(0, preview.RejectedCount);

        var result = target.ApplyImport(preview);
        Assert.Equal(1, result.Added);
        Assert.Equal(2, result.Total);
        Assert.Contains(target.Query(), e => e.Id == existingId);

        Assert.True(target.TryPreviewImport(exported, Now, out var again, out _));
        Assert.Equal(0, again!.NewCount);
        Assert.Equal(1, again.DuplicateCount);
        Assert.Equal(0, target.ApplyImport(again).Added);
        Assert.Equal(2, target.Query().Count);
    }

    [Fact]
    public void Importar_FuturoSensivelECaminhoSaoTratados()
    {
        var store = StoreWithExisting();
        string json = """
            {"Version":1,"Events":[
              {"Id":"futuro","TimestampUtc":"2026-12-14T12:00:00+00:00","Category":"jogo",
               "Title":"Futuro","Summary":"","Severity":"info","Metrics":{}},
              {"Id":"sensivel","TimestampUtc":"2026-12-13T10:00:00+00:00","Category":"diagnostico",
               "Title":"Rede 192.168.0.10","Summary":"MAC AA:BB:CC:DD:EE:FF","Severity":"aviso",
               "Metrics":{"rede:ping":20}},
              {"Id":"caminho","TimestampUtc":"2026-12-13T11:00:00+00:00","Category":"sistema",
               "Title":"Arquivo","Summary":"C:\\Users\\OutraPessoa\\segredo.txt","Severity":"info",
               "Metrics":{}}
            ]}
            """;

        Assert.True(store.TryPreviewImport(json, Now, out var preview, out string error), error);
        Assert.Equal(2, preview!.NewCount);
        Assert.Equal(1, preview.RejectedCount);
        store.ApplyImport(preview);

        var events = store.Query(take: 10);
        Assert.DoesNotContain(events, e => e.Id == "futuro");
        HistoryEvent sensitive = events.Single(e => e.Id == "sensivel");
        Assert.Equal("[omitido por privacidade]", sensitive.Title);
        Assert.Equal("[omitido por privacidade]", sensitive.Summary);
        Assert.Equal(20, sensitive.Metrics["rede:ping"]);
        Assert.Equal("[omitido por privacidade]",
            events.Single(e => e.Id == "caminho").Summary);
    }

    [Fact]
    public void Importar_MetricaNegativaOuGiganteEhOmitida()
    {
        var store = StoreWithExisting();
        string json = """
            {"Version":1,"Events":[
              {"Id":"metrica","TimestampUtc":"2026-12-13T10:00:00+00:00","Category":"benchmark",
               "Title":"Métrica","Summary":"","Severity":"info",
               "Metrics":{"multi":-50,"gigante":1e308,"ok":123}}
            ]}
            """;

        Assert.True(store.TryPreviewImport(json, Now, out var preview, out string error), error);
        store.ApplyImport(preview!);

        HistoryEvent e = store.Query(take: 10).Single(x => x.Id == "metrica");
        Assert.False(e.Metrics.ContainsKey("multi"));
        Assert.False(e.Metrics.ContainsKey("gigante"));
        Assert.Equal(123, e.Metrics["ok"]);
    }

    [Theory]
    [InlineData("")]
    [InlineData("não é json")]
    [InlineData("{}")]
    [InlineData("{\"Version\":2,\"Events\":[]}")]
    [InlineData("{\"Version\":1,\"Events\":null}")]
    public void Importar_ArquivoInvalidoNaoTocaAtual(string json)
    {
        HistoryStore store = StoreWithExisting();
        string before = File.ReadAllText(FilePath);

        Assert.False(store.TryPreviewImport(json, Now, out var preview, out string error));
        Assert.Null(preview);
        Assert.NotEmpty(error);
        Assert.Equal(before, File.ReadAllText(FilePath));
        Assert.Single(store.Query());
    }

    [Fact]
    public void Importar_GrandeDemaisEhRecusado()
    {
        var store = StoreWithExisting();
        string json = new('x', HistoryStore.MaxImportChars + 1);
        Assert.False(store.TryPreviewImport(json, Now, out _, out string error));
        Assert.Contains("grande demais", error);
    }

    [Fact]
    public void Importar_DuplicadoNoArquivoMantemMaisRecente()
    {
        var store = new HistoryStore(FilePath);
        string json = """
            {"Version":1,"Events":[
              {"Id":"abc","TimestampUtc":"2026-12-13T10:00:00+00:00","Category":"jogo",
               "Title":"Antigo","Summary":"","Severity":"info","Metrics":{}},
              {"Id":"ABC","TimestampUtc":"2026-12-13T11:00:00+00:00","Category":"jogo",
               "Title":"Novo","Summary":"","Severity":"info","Metrics":{}}
            ]}
            """;
        Assert.True(store.TryPreviewImport(json, Now, out var preview, out _));
        Assert.Equal(1, preview!.NewCount);
        Assert.Equal(1, preview.DuplicateCount);
        store.ApplyImport(preview);
        Assert.Equal("Novo", Assert.Single(store.Query()).Title);
    }

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, recursive: true);
    }
}
