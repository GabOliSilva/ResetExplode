using System.Globalization;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>Apresentação do histórico: filtro, resumo, linhas e navegação.</summary>
public sealed class HistoryComparisonShownTests
{
    [Fact]
    public void ComparisonRows_DeltaExibidoDecideVeredito()
    {
        var when = new DateTimeOffset(2026, 12, 16, 12, 0, 0, TimeSpan.Zero);
        var rows = HistoryPresentation.ComparisonRows(new[]
        {
            new MetricComparison("a", "A", 100.96, 100, 100, 3, when),
            new MetricComparison("b", "B", 100.94, 100, 100, 3, when),
        }, CultureInfo.InvariantCulture);
        Assert.Contains("melhorou", rows[0].Direction);
        Assert.Contains("praticamente igual", rows[1].Direction);
    }
}

public sealed class HistoryPresentationTests
{
    private static HistoryEvent Ev(string category, string title = "t", string severity = "info") =>
        new(Guid.NewGuid().ToString("N"),
            new DateTimeOffset(2026, 12, 13, 12, 30, 0, TimeSpan.Zero),
            category, title, "resumo", severity,
            new Dictionary<string, double>());

    [Fact]
    public void Filter_SemCategoria_MostraAteOLimite()
    {
        var all = Enumerable.Range(0, 150).Select(_ => Ev("benchmark")).ToList();
        Assert.Equal(HistoryPresentation.MaxShown, HistoryPresentation.Filter(all, null).Count);
        Assert.Equal(HistoryPresentation.MaxShown, HistoryPresentation.Filter(all, "  ").Count);
    }

    [Fact]
    public void Filter_Categoria_IgnoraCaixaEEspacos()
    {
        var all = new List<HistoryEvent> { Ev("Benchmark"), Ev("jogo"), Ev("BENCHMARK") };
        var shown = HistoryPresentation.Filter(all, " benchmark ");
        Assert.Equal(2, shown.Count);
        Assert.All(shown, e => Assert.Equal("benchmark", e.Category, ignoreCase: true));
    }

    [Fact]
    public void Filter_CategoriaSemEventos_Vazio()
    {
        var all = new List<HistoryEvent> { Ev("jogo") };
        Assert.Empty(HistoryPresentation.Filter(all, "relatorio"));
        Assert.Empty(HistoryPresentation.Filter(new List<HistoryEvent>(), null));
    }

    [Fact]
    public void Summary_Textos()
    {
        Assert.StartsWith("Nenhum evento registrado ainda.",
                          HistoryPresentation.Summary(0, 0, null, null));
        Assert.Equal("12 eventos no histórico local · mostrando 12 mais recentes.",
                     HistoryPresentation.Summary(12, 12, null, null));
        Assert.Equal("12 eventos no histórico local · mostrando 3 mais recentes da categoria jogos.",
                     HistoryPresentation.Summary(12, 3, "jogo", null));
        // Slug do botao nunca aparece cru: sai o rotulo acentuado.
        Assert.StartsWith("Nenhum evento da categoria diagnósticos ainda.",
                          HistoryPresentation.Summary(12, 0, "diagnostico", null));
        Assert.StartsWith("Nenhum evento da categoria otimizações ainda.",
                          HistoryPresentation.Summary(12, 0, "otimizacao", null));
        Assert.DoesNotContain("diagnostico", HistoryPresentation.Summary(12, 0, "diagnostico", null));
        Assert.EndsWith(" aviso de leitura",
                        HistoryPresentation.Summary(1, 1, null, "aviso de leitura"));
        // Aviso vazio não deixa espaço sobrando no fim.
        Assert.Equal("1 evento no histórico local · mostrando 1 mais recente.",
                     HistoryPresentation.Summary(1, 1, null, ""));
        // Filtro sem resultado: estado vazio explica, não "mostrando 0".
        Assert.StartsWith("Nenhum evento da categoria rede ainda.",
                          HistoryPresentation.Summary(12, 0, "rede", null));
        Assert.Equal("Nenhum evento para mostrar com este filtro.",
                     HistoryPresentation.Summary(12, 0, null, null));
    }

    [Fact]
    public void Rows_HeadlineECampos()
    {
        var rows = HistoryPresentation.Rows(new List<HistoryEvent> { Ev("jogo", "Sessão", "aviso") });
        var row = Assert.Single(rows);
        Assert.Equal("Sessão", row.Title);
        Assert.Equal("resumo", row.Summary);
        Assert.EndsWith("· JOGO · AVISO", row.Headline);
        Assert.Matches(@"^\d{2}/\d{2}/\d{4} \d{2}:\d{2}$", row.When);
    }

    [Theory]
    [InlineData("PageDash", "NavDash")]
    [InlineData("PageMakerPorts", "NavMakerPorts")]
    [InlineData("Page", null)]
    [InlineData("Dash", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void NavNameFor_PadraoPage(string? page, string? expected) =>
        Assert.Equal(expected, HistoryPresentation.NavNameFor(page));
}
