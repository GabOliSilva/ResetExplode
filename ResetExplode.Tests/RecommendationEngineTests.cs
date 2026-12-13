using Xunit;

namespace ResetExplode.Tests;

public sealed class RecommendationEngineTests
{
    private static HistoryEvent Event(string category, string severity, DateTimeOffset when, string title = "Evento") =>
        new(Guid.NewGuid().ToString("N"), when, category, title, "Resumo", severity,
            new Dictionary<string, double>());

    [Fact]
    public void ErroRecente_ViraPrioridadeMaxima()
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        var events = new[]
        {
            Event("benchmark", "sucesso", now),
            Event("relatorio", "sucesso", now),
            Event("diagnostico", "erro", now, "Falha térmica"),
        };
        Recommendation first = RecommendationEngine.Build(events, now)[0];
        Assert.Equal(95, first.Priority);
        Assert.Equal("PageBottleneck", first.PageTag);
        Assert.Contains("Falha térmica", first.Detail);
    }

    [Fact]
    public void SemHistorico_RecomendaLinhaDeBase()
    {
        IReadOnlyList<Recommendation> result =
            RecommendationEngine.Build(Array.Empty<HistoryEvent>(), DateTimeOffset.UtcNow);
        Assert.Contains(result, r => r.PageTag == "PageBench");
        Assert.Contains(result, r => r.PageTag == "PageDisks");
        Assert.True(result[0].Priority >= result[^1].Priority);
    }

    [Fact]
    public void HistoricoSaudavel_NaoInventaProblema()
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        var events = new[]
        {
            Event("benchmark", "sucesso", now),
            Event("relatorio", "sucesso", now),
            Event("diagnostico", "sucesso", now),
        };
        Recommendation only = Assert.Single(RecommendationEngine.Build(events, now));
        Assert.Equal(10, only.Priority);
        Assert.Equal("PageDash", only.PageTag);
    }
}
