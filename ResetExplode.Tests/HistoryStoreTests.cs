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
    public void Append_TextoSensivelNaoEntraNemSaiNaExportacao()
    {
        var store = new HistoryStore(FilePath);
        HistoryEvent item = store.Append("sistema", "Falha ao salvar",
            @"Erro em C:\Users\gabriel\AppData\config.json", "erro",
            new Dictionary<string, double>
            {
                ["score"] = 10,
                [@"c:\users\gabriel"] = 1,
                ["aa:bb:cc:dd:ee:ff"] = 2,
            });
        Assert.Equal("[omitido por privacidade]", item.Summary);
        Assert.Single(item.Metrics);
        string exported = store.ExportJson();
        Assert.DoesNotContain("gabriel", exported,
            StringComparison.OrdinalIgnoreCase);
        // Arquivo editado à mão também é limpo na leitura.
        var reopened = new HistoryStore(FilePath);
        Assert.DoesNotContain("gabriel", reopened.ExportJson(),
            StringComparison.OrdinalIgnoreCase);
        // Resumo comum continua intacto.
        HistoryEvent normal = store.Append(
            "diagnostico", "Sessão gravada", "CPU até 70 °C.", "info");
        Assert.Equal("CPU até 70 °C.", normal.Summary);
    }

    [Fact]
    public void Append_RespeitaRetencaoMaxima()
    {
        var store = new HistoryStore(FilePath);
        // Passado: instante futuro alem da tolerancia e limitado ao agora.
        DateTimeOffset start = DateTimeOffset.UtcNow.AddHours(-1);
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

    [Fact]
    public void Limpar_ApagaEventosEBackup_ExportarTrazJson()
    {
        var store = new HistoryStore(FilePath);
        store.Append("benchmark", "Teste", "ok", metrics: new Dictionary<string, double> { ["score:x"] = 10 });
        store.Append("benchmark", "Teste 2", "ok");
        Assert.Contains("Teste", store.ExportJson());
        store.Clear();
        Assert.Empty(store.Query());
        Assert.False(File.Exists(FilePath + ".bak"));
        Assert.Empty(new HistoryStore(FilePath).Query());
    }

    [Fact]
    public void Limpar_ComBackupPreso_FalhaEmVezDeDizerQueApagou()
    {
        // C-26: com a cópia .bak presa (aberta sem compartilhamento
        // de exclusão), a limpeza não pode se declarar feita: o
        // histórico "apagado" seguiria recuperável da cópia.
        var store = new HistoryStore(FilePath);
        store.Append("benchmark", "Teste", "ok");
        store.Append("benchmark", "Teste 2", "ok");
        Assert.True(File.Exists(FilePath + ".bak"));
        using var preso = new FileStream(FilePath + ".bak",
            FileMode.Open, FileAccess.Read, FileShare.None);
        Assert.ThrowsAny<IOException>(() => store.Clear());
    }

    [Fact]
    public void CopiasCorrompidas_MantemSoAsTresMaisRecentes()
    {
        Directory.CreateDirectory(_folder);
        for (int i = 1; i <= 5; i++)
            File.WriteAllText(FilePath + $".corrompido-2026010{i}-000000", "x");
        HistoryStore.PruneCorruptedCopies(FilePath);
        var restam = Directory.GetFiles(_folder, "*.corrompido-*");
        Assert.Equal(3, restam.Length);
        Assert.Contains(restam, f => f.EndsWith("20260105-000000", StringComparison.Ordinal));
        Assert.DoesNotContain(restam, f => f.EndsWith("20260101-000000", StringComparison.Ordinal));
    }

    [Fact]
    public void CopiasCorrompidas_AcimaDoTetoNaoApagaNenhuma()
    {
        Directory.CreateDirectory(_folder);
        for (int i = 1; i <= 5; i++)
            File.WriteAllText(FilePath + $".corrompido-2026010{i}-000000", "x");
        HistoryStore.PruneCorruptedCopies(FilePath, keep: 3, maxScan: 3);
        Assert.Equal(5, Directory.GetFiles(_folder, "*.corrompido-*").Length);
    }

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public void Leitura_ComInstanteInjetado_LimitaFuturoAoInstante()
    {
        // Terceira cópia da regra de futuro (+5 min) com relógio injetável:
        // com a âncora fixa em 2030, o evento em +4 min sai intacto e o
        // de +6 min sai limitado à âncora. Pela leitura sem injeção, os
        // dois seriam limitados ao relógio real (2026) e o teste falha.
        Directory.CreateDirectory(_folder);
        DateTimeOffset agora = new(2030, 1, 1, 0, 0, 0, TimeSpan.Zero);
        string dentro = agora.AddMinutes(4).ToString("o");
        string fora = agora.AddMinutes(6).ToString("o");
        File.WriteAllText(FilePath,
            "{\"Version\":1,\"Events\":[" +
            "{\"Id\":\"dddddddddddddddddddddddddddddddd\",\"TimestampUtc\":\"" + dentro + "\",\"Category\":\"sistema\",\"Title\":\"Dentro\",\"Summary\":\"\",\"Severity\":\"info\",\"Metrics\":{}}," +
            "{\"Id\":\"eeeeeeeeeeeeeeeeeeeeeeeeeeeeeeee\",\"TimestampUtc\":\"" + fora + "\",\"Category\":\"sistema\",\"Title\":\"Fora\",\"Summary\":\"\",\"Severity\":\"info\",\"Metrics\":{}}]}");
        var events = HistoryStore.Read(FilePath, agora);
        Assert.Equal(2, events.Count);
        Assert.Equal(agora.AddMinutes(4),
            events.Single(e => e.Title == "Dentro").TimestampUtc);
        Assert.Equal(agora,
            events.Single(e => e.Title == "Fora").TimestampUtc);
    }

    [Fact]
    public void Append_InstanteFuturoEhLimitadoAoAgora()
    {
        DateTimeOffset now = new(2026, 12, 14, 12, 0, 0, TimeSpan.Zero);
        Assert.Equal(now, HistoryStore.ClampTimestamp(now.AddDays(30), now));
        Assert.Equal(now.AddMinutes(4),
            HistoryStore.ClampTimestamp(now.AddMinutes(4), now));
        Assert.Equal(now.AddDays(-1),
            HistoryStore.ClampTimestamp(now.AddDays(-1), now));
    }

    [Fact]
    public void Leitura_EventoFuturoLimitadoEAntigoDescartado()
    {
        Directory.CreateDirectory(_folder);
        string futuro = DateTimeOffset.UtcNow.AddDays(30).ToString("o");
        string recente = DateTimeOffset.UtcNow.AddHours(-1).ToString("o");
        File.WriteAllText(FilePath,
            "{\"Version\":1,\"Events\":[" +
            "{\"Id\":\"aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa\",\"TimestampUtc\":\"" + futuro + "\",\"Category\":\"sistema\",\"Title\":\"Futuro\",\"Summary\":\"\",\"Severity\":\"info\",\"Metrics\":{}}," +
            "{\"Id\":\"bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb\",\"TimestampUtc\":\"1990-01-01T00:00:00+00:00\",\"Category\":\"sistema\",\"Title\":\"Antigo\",\"Summary\":\"\",\"Severity\":\"info\",\"Metrics\":{}}," +
            "{\"Id\":\"cccccccccccccccccccccccccccccccc\",\"TimestampUtc\":\"" + recente + "\",\"Category\":\"sistema\",\"Title\":\"Recente\",\"Summary\":\"\",\"Severity\":\"info\",\"Metrics\":{}}]}");
        var store = new HistoryStore(FilePath);
        var events = store.Query(take: 10);
        Assert.Equal(2, events.Count);
        Assert.All(events, e => Assert.True(
            e.TimestampUtc <= DateTimeOffset.UtcNow.AddMinutes(5)));
        Assert.DoesNotContain(events, e => e.Title == "Antigo");
    }
}

