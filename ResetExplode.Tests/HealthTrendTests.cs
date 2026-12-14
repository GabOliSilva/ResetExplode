using Xunit;

namespace ResetExplode.Tests;

/// <summary>Tendência de saúde: janelas de 7 dias, sem base inventada.</summary>
public sealed class HealthTrendTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 14, 12, 0, 0, TimeSpan.Zero);

    private static HistoryEvent Event(double daysAgo, string severity = "aviso",
        string category = "diagnostico") => new(
        Guid.NewGuid().ToString("N"), Now.AddDays(-daysAgo), category,
        "Evento", "Resumo", severity, new Dictionary<string, double>());

    [Fact]
    public void SemRegistros_NaoAfirmaTendencia()
    {
        HealthTrendResult trend = HealthTrend.Build(Array.Empty<HistoryEvent>(), Now);
        Assert.Equal("sem registros", trend.Direction);
        Assert.Equal(0, trend.RecentProblems);
    }

    [Fact]
    public void SoSemanaRecente_SemBaseAnterior()
    {
        var events = new[] { Event(1), Event(2, "erro") };
        HealthTrendResult trend = HealthTrend.Build(events, Now);
        Assert.Equal("sem base anterior", trend.Direction);
        Assert.Equal(2, trend.RecentProblems);
        Assert.Equal(1, trend.RecentErrors);
        Assert.Equal(0, trend.PreviousProblems);
    }

    [Fact]
    public void MelhorandoPiorandoEstavel()
    {
        var improving = new[] { Event(1), Event(8), Event(9), Event(10, "erro") };
        Assert.Equal("melhorando", HealthTrend.Build(improving, Now).Direction);

        var worsening = new[] { Event(1), Event(2), Event(3), Event(8) };
        HealthTrendResult trend = HealthTrend.Build(worsening, Now);
        Assert.Equal("piorando", trend.Direction);
        Assert.Equal(3, trend.RecentProblems);
        Assert.Equal(1, trend.PreviousProblems);

        var stable = new[] { Event(1), Event(8) };
        Assert.Equal("estável", HealthTrend.Build(stable, Now).Direction);
    }

    [Fact]
    public void ForaDaJanelaEFuturoNaoContam()
    {
        var events = new[]
        {
            Event(15), Event(30, "erro"),
            new HistoryEvent("f", Now.AddHours(2), "diagnostico", "Futuro", "x",
                "erro", new Dictionary<string, double>()),
            Event(1, "info"),
            Event(1, "erro", "benchmark"),
        };
        HealthTrendResult trend = HealthTrend.Build(events, Now);
        Assert.Equal("sem registros", trend.Direction);
    }

    [Fact]
    public void FronteiraDeSeteDias_VaiParaSemanaRecente()
    {
        var events = new[] { Event(7), Event(14) };
        HealthTrendResult trend = HealthTrend.Build(events, Now);
        Assert.Equal(1, trend.RecentProblems);
        Assert.Equal(1, trend.PreviousProblems);
        Assert.Equal("estável", trend.Direction);
    }
}
