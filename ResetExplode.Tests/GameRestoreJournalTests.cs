using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Diário de restauração do perfil de jogo: fechar o app com o jogo
/// aberto não deixa plano de energia/auxiliares para trás sem registro.
/// </summary>
public sealed class GameRestoreJournalTests
{
    private const string Old = "381b4222-f694-41f0-9685-ff5bb260df2e";
    private const string High = "8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c";

    [Fact]
    public void SerializeParse_RoundTrip()
    {
        var pending = new GameRestorePending(Old.ToUpperInvariant(),
            new[] { new GameHelperIdentity(1234, 638_000_000_000_000_000, "Discord") });
        GameRestorePending? parsed =
            GameRestoreJournal.Parse(GameRestoreJournal.Serialize(pending));
        Assert.NotNull(parsed);
        Assert.Equal(Old, parsed!.OldPlan);
        Assert.Single(parsed.Helpers);
        Assert.Equal(1234, parsed.Helpers[0].Pid);
        Assert.Equal("Discord", parsed.Helpers[0].Name);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("não é json")]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("{\"OldPlan\":null,\"Helpers\":[]}")]
    [InlineData("{\"OldPlan\":\"não-é-guid\",\"Helpers\":[]}")]
    [InlineData("{\"OldPlan\":\"381b4222f69441f09685ff5bb260df2e\",\"Helpers\":[]}")]
    [InlineData("{\"Helpers\":[{\"Pid\":0,\"StartTicksUtc\":1,\"Name\":\"x\"}]}")]
    [InlineData("{\"Helpers\":[{\"Pid\":-3,\"StartTicksUtc\":1,\"Name\":\"x\"}]}")]
    [InlineData("{\"Helpers\":[{\"Pid\":3,\"StartTicksUtc\":-1,\"Name\":\"x\"}]}")]
    [InlineData("{\"Helpers\":[{\"Pid\":3,\"StartTicksUtc\":1,\"Name\":\"a\\\\b\"}]}")]
    [InlineData("{\"Helpers\":[{\"Pid\":3,\"StartTicksUtc\":1,\"Name\":\"\"}]}")]
    [InlineData("{\"Helpers\":{}}")]
    public void Parse_InvalidoNaoRestaura(string? text) =>
        Assert.Null(GameRestoreJournal.Parse(text));

    [Fact]
    public void Parse_AuxiliaresDemaisRecusado()
    {
        string helpers = string.Join(",",
            Enumerable.Range(1, GameRestoreJournal.MaxHelpers + 1)
                .Select(i => $"{{\"Pid\":{i},\"StartTicksUtc\":1,\"Name\":\"x\"}}"));
        Assert.Null(GameRestoreJournal.Parse($"{{\"Helpers\":[{helpers}]}}"));
    }

    [Theory]
    // atual ainda é o Alto desempenho do perfil: restaura
    [InlineData(High, Old, true)]
    [InlineData("8C5E7FDA-E8BF-4A96-9A85-A6E23A8C635C", Old, true)]
    // pessoa trocou o plano depois: não sobrescreve
    [InlineData(Old, Old, false)]
    [InlineData("a1841308-3541-4fab-bc81-f71556f20b4a", Old, false)]
    // sem leitura/sem plano/sem anterior: não restaura
    [InlineData(null, Old, false)]
    [InlineData(High, null, false)]
    [InlineData(High, High, false)]
    [InlineData("lixo", Old, false)]
    [InlineData(High, "lixo", false)]
    public void ShouldRestorePlan_SoSeAindaAltoDesempenho(
        string? current, string? old, bool expected) =>
        Assert.Equal(expected,
            GameRestoreJournal.ShouldRestorePlan(current, old, High));

    [Fact]
    public void SaveLoadClear_ArquivoReal()
    {
        string dir = Path.Combine(Path.GetTempPath(),
            "reset-explode-teste-" + Guid.NewGuid().ToString("N"));
        string path = Path.Combine(dir, GameRestoreJournal.FileName);
        try
        {
            Assert.Null(GameRestoreJournal.Load(path));
            GameRestoreJournal.Save(path,
                new GameRestorePending(Old, Array.Empty<GameHelperIdentity>()));
            Assert.Equal(Old, GameRestoreJournal.Load(path)?.OldPlan);
            // Sobrescrever troca o conteúdo sem deixar temporário.
            GameRestoreJournal.Save(path, new GameRestorePending(null,
                new[] { new GameHelperIdentity(7, 1, "aux") }));
            GameRestorePending? loaded = GameRestoreJournal.Load(path);
            Assert.Null(loaded?.OldPlan);
            Assert.Single(loaded!.Helpers);
            Assert.Single(Directory.GetFiles(dir));
            GameRestoreJournal.Clear(path);
            Assert.Null(GameRestoreJournal.Load(path));
            GameRestoreJournal.Clear(path); // apagar de novo não lança
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void Load_ArquivoGiganteOuCorrompidoNaoRestaura()
    {
        string dir = Path.Combine(Path.GetTempPath(),
            "reset-explode-teste-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, GameRestoreJournal.FileName);
        try
        {
            File.WriteAllText(path, new string('x', 100_000));
            Assert.Null(GameRestoreJournal.Load(path));
            File.WriteAllText(path, "{\"OldPlan\":");
            Assert.Null(GameRestoreJournal.Load(path));
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    [Fact]
    public void Merge_PendenciaAntigaSobreviveAPartidaNova()
    {
        var antigo = new GameRestorePending(
            "11111111-1111-1111-1111-111111111111",
            new[] { new GameHelperIdentity(10, 100, "ajuda") });
        var novo = new GameRestorePending(null,
            new[] { new GameHelperIdentity(20, 200, "outro"),
                    new GameHelperIdentity(10, 100, "ajuda") });
        GameRestorePending merged = GameRestoreJournal.Merge(antigo, novo);
        Assert.Equal(antigo.OldPlan, merged.OldPlan);
        Assert.Equal(2, merged.Helpers.Count);
        Assert.Same(novo, GameRestoreJournal.Merge(null, novo));
    }
}
