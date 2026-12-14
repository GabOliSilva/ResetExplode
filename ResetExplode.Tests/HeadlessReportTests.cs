using Xunit;

namespace ResetExplode.Tests;

/// <summary>Resumo headless do histórico: conteúdo, limites e linha única.</summary>
public sealed class HeadlessReportTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 14, 12, 0, 0, TimeSpan.Zero);

    private static HistoryEvent Event(string title, double daysAgo = 0,
        string category = "diagnostico", string severity = "aviso") => new(
        Guid.NewGuid().ToString("N"), Now.AddDays(-daysAgo), category,
        title, "Resumo\ncom quebra", severity, new Dictionary<string, double>());

    [Fact]
    public void Resumo_TemContagensTendenciaERecentes()
    {
        var events = new[] { Event("Temperatura alta"), Event("Bench", 1, "benchmark", "info") };
        string text = HeadlessReport.Build(events, Now);
        Assert.Contains("resumo do histórico local", text);
        Assert.Contains("Eventos no histórico: 2", text);
        Assert.Contains("- diagnostico: 1", text);
        Assert.Contains("Tendência de saúde", text);
        Assert.Contains("Temperatura alta", text);
        Assert.Contains("Resumo com quebra", text);
        Assert.DoesNotContain(Environment.MachineName, text);
    }

    [Fact]
    public void Resumo_VazioNaoQuebra()
    {
        string text = HeadlessReport.Build(Array.Empty<HistoryEvent>(), Now);
        Assert.Contains("Eventos no histórico: 0", text);
        Assert.Contains("Nenhum evento registrado ainda", text);
    }

    [Fact]
    public void Resumo_LimitaRecentes()
    {
        var events = Enumerable.Range(0, 30)
            .Select(i => Event("Evento " + i, i / 24.0))
            .ToList();
        string text = HeadlessReport.Build(events, Now);
        int lines = text.Split('\n').Count(l => l.Contains("UTC ["));
        Assert.Equal(HeadlessReport.MaxRecentEvents, lines);
    }

    [Theory]
    [InlineData(null, "")]
    [InlineData("  ", "")]
    [InlineData("a\nb\tc", "a b c")]
    public void LinhaUnica_Saneada(string? input, string expected) =>
        Assert.Equal(expected, HeadlessReport.SingleLine(input));
}
