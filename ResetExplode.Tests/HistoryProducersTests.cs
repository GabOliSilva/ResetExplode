using System.Globalization;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Produtores e exibição do histórico: métricas formatadas na linha,
/// resumo de otimização sem nomes de programas e severidade do stress.
/// </summary>
public sealed class HistoryProducersTests
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    // Frente P (fila D4): o comportamento CORRETO mudou de propósito —
    // a chave crua some da tela. As asserções abaixo afirmam o texto
    // humano novo (rótulo fechado + unidade) e reprovam a chave crua,
    // forma mais forte que a anterior, que travava "multi: 12,345".
    [Fact]
    public void MetricsText_OrdenaFormataEIgnoraInvalidas()
    {
        var metrics = new Dictionary<string, double>
        {
            ["single"] = 678,
            ["multi"] = 12345,
            ["infinito"] = double.PositiveInfinity,
            ["  "] = 1,
        };
        Assert.Equal(
            "Benchmark de CPU — vários núcleos: 12,345\u00A0pontos · " +
            "Benchmark de CPU — um núcleo: 678\u00A0pontos",
            HistoryPresentation.MetricsText(metrics, Inv));
        Assert.Equal("", HistoryPresentation.MetricsText(null, Inv));
        Assert.Equal("", HistoryPresentation.MetricsText(
            new Dictionary<string, double>(), Inv));
    }

    [Fact]
    public void Rows_MetricasAparecemNaLinha()
    {
        var e = new HistoryEvent(Guid.NewGuid().ToString("N"),
            new DateTimeOffset(2026, 12, 13, 12, 30, 0, TimeSpan.Zero),
            "benchmark", "Render de CPU", "resumo", "sucesso",
            new Dictionary<string, double> { ["score:gpu"] = 900 });
        HistoryRow row = Assert.Single(HistoryPresentation.Rows(new[] { e }, Inv));
        Assert.Equal("Benchmark — Cena de jogo (GPU): 900\u00A0pontos", row.Metrics);
    }

    [Fact]
    public void OptimizeHistorySummary_SoContagensSemNomes()
    {
        var mem = new CleanupResult(512L * 1048576, 3, true, null);
        var close = new CloseResult(
            new List<string> { "Programa Pessoal" }, new List<string> { "Outro" });
        string summary = OptimizePresentation.HistorySummary(mem, close, Inv);
        Assert.Contains("512 MB", summary);
        Assert.Contains("1 programa fechado", summary);
        Assert.DoesNotContain("Programa Pessoal", summary);
        Assert.DoesNotContain("Outro", summary);
    }

    [Theory]
    [InlineData("Parado pelo usuário", 0, "sucesso")]
    [InlineData("Tempo esgotado", 0, "sucesso")]
    [InlineData("ABORTADO: CPU a 95 °C atingiu o limite de 90 °C", 0, "aviso")]
    [InlineData("Parado pelo usuário", 3, "erro")]
    [InlineData(null, 1, "erro")]
    public void StressHistorySeverity_MapeiaResultado(
        string? reason, long errors, string expected) =>
        Assert.Equal(expected, StressPresentation.HistorySeverity(reason, errors));

    [Fact]
    public void PaginaHistorico_FiltrosDeTodasAsCategorias()
    {
        string xaml = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "MainWindow.xaml"));
        foreach (string tag in new[]
                 { "benchmark", "diagnostico", "jogo", "relatorio", "otimizacao", "sistema" })
            Assert.Contains($"Tag=\"{tag}\"", xaml);
        Assert.Contains("Text=\"{Binding Metrics}\"", xaml);
    }
}

