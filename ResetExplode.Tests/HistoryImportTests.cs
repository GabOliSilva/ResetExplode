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
    public void Importar_IdForaDoFormatoProduzidoEhRejeitado()
    {
        // Id legítimo é GUID "N"; Id com caminho/MAC era aceito,
        // persistido e reexportado.
        var store = StoreWithExisting();
        string guid = Guid.NewGuid().ToString("N");
        string json = """
            {"Version":1,"Events":[
              {"Id":"C:\\Users\\Fulano\\x","TimestampUtc":"2026-12-13T11:00:00+00:00","Category":"sistema","Title":"a","Summary":"b","Severity":"info","Metrics":{}},
              {"Id":"GUID","TimestampUtc":"2026-12-13T11:00:00+00:00","Category":"sistema","Title":"a","Summary":"b","Severity":"info","Metrics":{}}]}
            """.Replace("GUID", guid);
        Assert.True(store.TryPreviewImport(json, Now, out var preview, out string error), error);
        Assert.Equal(1, preview!.RejectedCount);
        Assert.Equal(1, preview.NewCount);
        Assert.False(HistoryStore.IsProducedId("AA:BB:CC:DD:EE:FF"));
        Assert.True(HistoryStore.IsProducedId(guid));
    }

    [Fact]
    public void Importar_FuturoSensivelECaminhoSaoTratados()
    {
        var store = StoreWithExisting();
        string json = """
            {"Version":1,"Events":[
              {"Id":"11111111111111111111111111111111","TimestampUtc":"2026-12-14T12:00:00+00:00","Category":"jogo",
               "Title":"Futuro","Summary":"","Severity":"info","Metrics":{}},
              {"Id":"22222222222222222222222222222222","TimestampUtc":"2026-12-13T10:00:00+00:00","Category":"diagnostico",
               "Title":"Rede 192.168.0.10","Summary":"MAC AA:BB:CC:DD:EE:FF","Severity":"aviso",
               "Metrics":{"rede:ping":20}},
              {"Id":"33333333333333333333333333333333","TimestampUtc":"2026-12-13T11:00:00+00:00","Category":"sistema",
               "Title":"Arquivo","Summary":"C:\\Users\\OutraPessoa\\segredo.txt","Severity":"info",
               "Metrics":{}}
            ]}
            """;

        Assert.True(store.TryPreviewImport(json, Now, out var preview, out string error), error);
        Assert.Equal(2, preview!.NewCount);
        Assert.Equal(1, preview.RejectedCount);
        store.ApplyImport(preview);

        var events = store.Query(take: 10);
        Assert.DoesNotContain(events, e => e.Id == "11111111111111111111111111111111");
        HistoryEvent sensitive = events.Single(e => e.Id == "22222222222222222222222222222222");
        Assert.Equal("[omitido por privacidade]", sensitive.Title);
        Assert.Equal("[omitido por privacidade]", sensitive.Summary);
        Assert.Equal(20, sensitive.Metrics["rede:ping"]);
        Assert.Equal("[omitido por privacidade]",
            events.Single(e => e.Id == "33333333333333333333333333333333").Summary);
    }

    [Fact]
    public void Importar_MetricaNegativaOuGiganteEhOmitida()
    {
        var store = StoreWithExisting();
        string json = """
            {"Version":1,"Events":[
              {"Id":"44444444444444444444444444444444","TimestampUtc":"2026-12-13T10:00:00+00:00","Category":"benchmark",
               "Title":"Métrica","Summary":"","Severity":"info",
               "Metrics":{"multi":-50,"gigante":1e308,"ok":123}}
            ]}
            """;

        Assert.True(store.TryPreviewImport(json, Now, out var preview, out string error), error);
        store.ApplyImport(preview!);

        HistoryEvent e = store.Query(take: 10).Single(x => x.Id == "44444444444444444444444444444444");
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
              {"Id":"aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa","TimestampUtc":"2026-12-13T10:00:00+00:00","Category":"jogo",
               "Title":"Antigo","Summary":"","Severity":"info","Metrics":{}},
              {"Id":"AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA","TimestampUtc":"2026-12-13T11:00:00+00:00","Category":"jogo",
               "Title":"Novo","Summary":"","Severity":"info","Metrics":{}}
            ]}
            """;
        Assert.True(store.TryPreviewImport(json, Now, out var preview, out _));
        Assert.Equal(1, preview!.NewCount);
        Assert.Equal(1, preview.DuplicateCount);
        store.ApplyImport(preview);
        Assert.Equal("Novo", Assert.Single(store.Query()).Title);
    }

    [Fact]
    public void Importar_TetoDescartaAntigosEContaDizAVerdade()
    {
        // Local cheio com 1.000 recentes; importar 10 novos mais
        // antigos: nenhum fica, e prévia/resultado dizem 0 — antes
        // prometiam "10 eventos novos".
        var store = new HistoryStore(FilePath);
        for (int i = 0; i < HistoryStore.MaxEvents; i++)
            store.Append("sistema", "Local " + i, "ok",
                timestampUtc: Now.AddMinutes(-i));
        string antigos = "{\"Version\":1,\"Events\":[" + string.Join(",", Enumerable.Range(0, 10)
            .Select(i => "{\"Id\":\"" + (i + 100).ToString("x32") +
                "\",\"TimestampUtc\":\"2026-01-01T00:00:00+00:00\",\"Category\":\"sistema\"," +
                "\"Title\":\"Antigo\",\"Summary\":\"\",\"Severity\":\"info\",\"Metrics\":{}}")) + "]}";
        Assert.True(store.TryPreviewImport(antigos, Now, out var preview, out _));
        Assert.Equal(0, preview!.NewCount);
        Assert.Equal(10, preview.NotRetainedCount);
        var result = store.ApplyImport(preview);
        Assert.Equal(0, result.Added);
        Assert.Equal(10, result.NotRetained);
        Assert.Equal(HistoryStore.MaxEvents, result.Total);
        Assert.DoesNotContain(store.Query(take: HistoryStore.MaxEvents),
            e => e.Title == "Antigo");

        // Importar recentes expulsa locais antigos — e isso entra
        // na conta em vez de sumir em silêncio.
        string recentes = "{\"Version\":1,\"Events\":[" + string.Join(",", Enumerable.Range(0, 3)
            .Select(i => "{\"Id\":\"" + (i + 200).ToString("x32") +
                "\",\"TimestampUtc\":\"2026-12-13T11:59:00+00:00\",\"Category\":\"sistema\"," +
                "\"Title\":\"Recente\",\"Summary\":\"\",\"Severity\":\"info\",\"Metrics\":{}}")) + "]}";
        Assert.True(store.TryPreviewImport(recentes, Now, out var preview2, out _));
        Assert.Equal(3, preview2!.NewCount);
        Assert.Equal(3, preview2.EvictedLocalCount);
        var result2 = store.ApplyImport(preview2);
        Assert.Equal(3, result2.Added);
        Assert.Equal(3, result2.EvictedLocal);
        Assert.Equal(HistoryStore.MaxEvents, result2.Total);
    }

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, recursive: true);
    }
}
