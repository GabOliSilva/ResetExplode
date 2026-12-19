using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Central de recomendações em profundidade: janelas de 7/14/30 dias com
/// fronteira inclusiva, aviso suprimido por erro, mapa categoria→página,
/// rótulos de prioridade e tolerância a campos nulos de um histórico
/// editado à mão. Complementa RecommendationEngineTests.
/// </summary>
public sealed class RecommendationEngineDeepTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 13, 12, 0, 0, TimeSpan.Zero);

    private static HistoryEvent Event(string? category, string? severity, DateTimeOffset when,
        string title = "Evento", string summary = "Resumo") =>
        new(Guid.NewGuid().ToString("N"), when, category!, title, summary, severity!,
            new Dictionary<string, double>());

    private static HistoryEvent[] Healthy() => new[]
    {
        Event("benchmark", "sucesso", Now),
        Event("relatorio", "sucesso", Now),
        Event("diagnostico", "sucesso", Now),
    };

    [Theory]
    [InlineData(100, "URGENTE")]
    [InlineData(90, "URGENTE")]
    [InlineData(89, "IMPORTANTE")]
    [InlineData(70, "IMPORTANTE")]
    [InlineData(69, "RECOMENDADO")]
    [InlineData(40, "RECOMENDADO")]
    [InlineData(39, "OPCIONAL")]
    [InlineData(0, "OPCIONAL")]
    public void PriorityLabel_Limiares(int priority, string expected) =>
        Assert.Equal(expected, new Recommendation(priority, "T", "D", "A", "PageDash").PriorityLabel);

    [Fact]
    public void AccessibleActionLabel_JuntaAcaoETitulo()
    {
        var rec = new Recommendation(90, "Cortes em rajada", "D",
            "Abrir checklist de energia", "PageOc");
        Assert.Equal("Abrir checklist de energia: Cortes em rajada",
            rec.AccessibleActionLabel);
        var semTitulo = new Recommendation(90, " ", "D", "Abrir", "PageOc");
        Assert.Equal("Abrir", semTitulo.AccessibleActionLabel);
    }

    [Fact]
    public void SemHistorico_TresLacunasEmOrdemDePrioridade()
    {
        IReadOnlyList<Recommendation> result = RecommendationEngine.Build(Array.Empty<HistoryEvent>(), Now);
        Assert.Equal(new[] { 55, 45, 40 }, result.Select(r => r.Priority).ToArray());
        Assert.Equal(new[] { "PageBench", "PageComponents", "PageBottleneck" },
            result.Select(r => r.PageTag).ToArray());
    }

    [Fact]
    public void AvisoRecente_SemErro_ViraImportante()
    {
        var events = Healthy().Append(Event("sistema", "aviso", Now.AddDays(-1), "Temperatura alta")).ToArray();
        Recommendation only = Assert.Single(RecommendationEngine.Build(events, Now));
        Assert.Equal(75, only.Priority);
        Assert.Equal("IMPORTANTE", only.PriorityLabel);
        Assert.Contains("Temperatura alta", only.Detail);
    }

    [Fact]
    public void ErroRecente_SuprimeAviso()
    {
        var events = Healthy()
            .Append(Event("sistema", "aviso", Now))
            .Append(Event("sistema", "erro", Now)).ToArray();
        IReadOnlyList<Recommendation> result = RecommendationEngine.Build(events, Now);
        Assert.Contains(result, r => r.Priority == 95);
        Assert.DoesNotContain(result, r => r.Priority == 75);
    }

    [Fact]
    public void Janelas_FronteiraInclusivaEForaIgnora()
    {
        // Erro exatamente há 7 dias ainda é recente; há 7 dias e 1 segundo, não.
        var dentro = Healthy().Append(Event("sistema", "erro", Now.AddDays(-7))).ToArray();
        Assert.Contains(RecommendationEngine.Build(dentro, Now), r => r.Priority == 95);
        var fora = Healthy().Append(Event("sistema", "erro", Now.AddDays(-7).AddSeconds(-1))).ToArray();
        Assert.DoesNotContain(RecommendationEngine.Build(fora, Now), r => r.Priority == 95);

        // Benchmark exatamente há 30 dias cobre a lacuna; mais velho, não.
        var bench30 = new[]
        {
            Event("benchmark", "sucesso", Now.AddDays(-30)),
            Event("relatorio", "sucesso", Now),
            Event("diagnostico", "sucesso", Now),
        };
        Assert.DoesNotContain(RecommendationEngine.Build(bench30, Now), r => r.Priority == 55);
        var benchVelho = new[]
        {
            Event("benchmark", "sucesso", Now.AddDays(-31)),
            Event("relatorio", "sucesso", Now),
            Event("diagnostico", "sucesso", Now),
        };
        Recommendation only = Assert.Single(RecommendationEngine.Build(benchVelho, Now));
        Assert.Equal(55, only.Priority);
    }

    [Theory]
    [InlineData("benchmark", "PageBench")]
    [InlineData("jogo", "PageBottleneck")]
    [InlineData("otimizacao", "PageOptimize")]
    [InlineData("relatorio", "PageComponents")]
    [InlineData("diagnostico", "PageBottleneck")]
    [InlineData("sistema", "PageDash")]
    [InlineData("categoria-nova", "PageDash")]
    public void Erro_ApontaParaPaginaDaCategoria(string category, string page)
    {
        var events = Healthy().Append(Event(category, "erro", Now)).ToArray();
        Recommendation first = RecommendationEngine.Build(events, Now)[0];
        Assert.Equal(95, first.Priority);
        Assert.Equal(page, first.PageTag);
    }

    [Fact]
    public void CaixaECamposNulos_NaoQuebram()
    {
        var events = Healthy().Append(Event("SISTEMA", "ERRO", Now)).ToArray();
        Assert.Equal(95, RecommendationEngine.Build(events, Now)[0].Priority);

        var nulos = new[] { Event(null, null, Now), Event("benchmark", null, Now) };
        IReadOnlyList<Recommendation> result = RecommendationEngine.Build(nulos, Now);
        Assert.DoesNotContain(result, r => r.Priority >= 70);
    }

    [Fact]
    public void AgoraComFuso_EquivaleAoUtc()
    {
        var events = Healthy().Append(Event("sistema", "erro", Now.AddDays(-6))).ToArray();
        DateTimeOffset nowBrasilia = Now.ToOffset(TimeSpan.FromHours(-3));
        Assert.Equal(95, RecommendationEngine.Build(events, nowBrasilia)[0].Priority);
    }
}
