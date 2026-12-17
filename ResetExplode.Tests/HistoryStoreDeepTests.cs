using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Histórico em profundidade: normalização do Append, consulta ordenada e
/// filtrada, recuperação de arquivo corrompido sem backup e saneamento de
/// eventos vindos de um history.json editado à mão. Complementa
/// HistoryStoreTests usando sempre pasta temporária própria.
/// </summary>
public sealed class HistoryStoreDeepTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(),
        "reset-explode-tests-" + Guid.NewGuid().ToString("N"));
    private string FilePath => Path.Combine(_folder, "history.json");
    private static readonly DateTimeOffset T0 = new(2026, 12, 13, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Append_NormalizaCategoriaSeveridadeTextosEMetricas()
    {
        var store = new HistoryStore(FilePath);
        var metrics = new Dictionary<string, double> { ["  "] = 1, ["infinito"] = double.PositiveInfinity };
        for (int i = 0; i < 25; i++) metrics["m" + i] = i;
        HistoryEvent item = store.Append(" BENCHMARK ", new string('t', 200),
            new string('s', 600), "ERRO", metrics, T0.ToOffset(TimeSpan.FromHours(-3)));

        Assert.Equal("benchmark", item.Category);
        Assert.Equal("erro", item.Severity);
        Assert.Equal(120, item.Title.Length);
        Assert.Equal(500, item.Summary.Length);
        Assert.Equal(20, item.Metrics.Count);
        Assert.Equal(T0, item.TimestampUtc);
        Assert.Equal(TimeSpan.Zero, item.TimestampUtc.Offset);
        Assert.Equal(32, item.Id.Length);

        HistoryEvent invalido = store.Append("benchmark", "x", "y", "gravidade-inventada");
        Assert.Equal("info", invalido.Severity);
        Assert.NotEqual(item.Id, invalido.Id);
    }

    [Fact]
    public void Query_OrdenaDoMaisNovoEFiltra()
    {
        var store = new HistoryStore(FilePath);
        store.Append("benchmark", "Antigo", "", timestampUtc: T0);
        store.Append("jogo", "Meio", "", timestampUtc: T0.AddHours(1));
        store.Append("benchmark", "Novo", "", timestampUtc: T0.AddHours(2));

        Assert.Equal(new[] { "Novo", "Meio", "Antigo" },
            store.Query().Select(e => e.Title).ToArray());
        Assert.Equal(new[] { "Novo", "Antigo" },
            store.Query("BENCHMARK").Select(e => e.Title).ToArray());
        Assert.Equal(new[] { "Novo", "Meio" },
            store.Query(sinceUtc: T0.AddHours(1)).Select(e => e.Title).ToArray());
        Assert.Empty(store.Query("relatorio"));
        Assert.Empty(store.Query(take: 0));
        Assert.Empty(store.Query(take: -5));
        Assert.Single(store.Query(take: 1));
    }

    [Fact]
    public void FalhaAoSalvar_NaoDivergeMemoriaDoDisco()
    {
        var store = new HistoryStore(FilePath);
        store.Append("sistema", "Antigo", "ok");

        // Pasta vira arquivo: salvar passa a falhar de verdade.
        Directory.Delete(_folder, recursive: true);
        File.WriteAllText(_folder, "bloqueio");
        try
        {
            Assert.ThrowsAny<Exception>(() =>
                store.Append("sistema", "Novo", "não grava"));
            Assert.Equal("Antigo", Assert.Single(store.Query()).Title);

            Assert.ThrowsAny<Exception>(() => store.Clear());
            Assert.Equal("Antigo", Assert.Single(store.Query()).Title);
        }
        finally { File.Delete(_folder); }

        // Salvamento seguinte preserva o antigo: nada foi apagado
        // pela limpeza que falhou.
        store.Append("sistema", "Depois", "ok");
        Assert.Equal(new[] { "Depois", "Antigo" },
            store.Query().Select(e => e.Title).ToArray());
    }

    [Fact]
    public void Append_CriaPastaInexistente()
    {
        string nested = Path.Combine(_folder, "a", "b", "history.json");
        var store = new HistoryStore(nested);
        store.Append("sistema", "Primeiro", "ok");
        Assert.True(File.Exists(nested));
        Assert.Single(new HistoryStore(nested).Query());
    }

    [Fact]
    public void CorrompidoSemBackup_AvisaPreservaCopiaEContinua()
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(FilePath, "{ corrompido");
        var store = new HistoryStore(FilePath);
        Assert.NotNull(store.LoadWarning);
        Assert.Empty(store.Query());
        Assert.NotEmpty(Directory.GetFiles(_folder, "history.json.corrompido-*"));

        store.Append("sistema", "Depois", "ok");
        Assert.Equal("Depois", Assert.Single(new HistoryStore(FilePath).Query()).Title);
    }

    [Fact]
    public void VersaoDesconhecida_EhTratadaComoCorrompido()
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(FilePath, """{"Version":99,"Events":[]}""");
        var store = new HistoryStore(FilePath);
        Assert.NotNull(store.LoadWarning);
        Assert.Empty(store.Query());
    }

    [Fact]
    public void ArquivoEditadoAMao_CamposNulosEDuplicadosSaoSaneados()
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(FilePath, """
            {"Version":1,"Events":[
              null,
              {"Id":"aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa","TimestampUtc":"2026-12-13T10:00:00+00:00","Category":null,
               "Title":null,"Summary":null,"Severity":null,"Metrics":null},
              {"Id":"AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA","TimestampUtc":"2026-12-13T11:00:00+00:00","Category":"JOGO",
               "Title":"Mais recente","Summary":"ok","Severity":"AVISO","Metrics":{"fps":60}},
              {"Id":"  ","TimestampUtc":"2026-12-13T12:00:00+00:00","Category":"jogo",
               "Title":"Sem id","Summary":"","Severity":"info","Metrics":{}}
            ]}
            """);
        var store = new HistoryStore(FilePath);
        HistoryEvent item = Assert.Single(store.Query());
        Assert.Equal("Mais recente", item.Title);
        Assert.Equal("jogo", item.Category);
        Assert.Equal("aviso", item.Severity);
        Assert.Equal(60, item.Metrics["fps"]);
    }

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, recursive: true);
    }
}
