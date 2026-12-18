using System.Globalization;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>Eventos recentes do painel: salvos, divisão do resumo e mistura.</summary>
public sealed class BenchEventPresentationTests
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    private static readonly DateTime Day = new(2026, 12, 13, 14, 5, 0);

    [Fact]
    public void Saved_MultiVenceSingleESemNotaNaoViraEvento()
    {
        var runs = new List<BenchRun>
        {
            new(Day, 20000, 2000, false, "CPU"),
            new(Day.AddDays(-1), null, 1800, false, "CPU"),
            new(Day.AddDays(-2), null, null, false, "CPU"),
        };
        var events = BenchEventPresentation.Saved(runs, new List<BenchRecord>(), Inv);
        Assert.Equal(2, events.Count);
        Assert.Equal(("RESET BENCH", "Render · vários núcleos", "20,000 pts"),
                     (events[0].Title, events[0].Detail, events[0].Value));
        Assert.Equal(("Render · um núcleo só", "1,800 pts"), (events[1].Detail, events[1].Value));
    }

    [Fact]
    public void Saved_RegistrosPorTeste()
    {
        var records = new List<BenchRecord>
        {
            new(Day, "gpu", 500, "500 pts · 120 FPS · Alta 1440p"),
            new(Day, "oc", 1, "estável"),
            new(Day, "rt:alta:1440", 100, "100 pts"),
        };
        var events = BenchEventPresentation.Saved(new List<BenchRun>(), records, Inv);
        Assert.Equal("Cena de jogo (GPU)", events[0].Title);
        Assert.Equal(("500 pts", "120 FPS · Alta 1440p"), (events[0].Value, events[0].Detail));
        Assert.Equal("Verificação de estabilidade", events[1].Title);
        Assert.Equal(("estável", ""), (events[1].Value, events[1].Detail));
        Assert.Equal("rt:alta:1440", events[2].Title); // desconhecido: nome do teste
    }

    [Theory]
    [InlineData("a · b · c", "a", "b · c")]
    [InlineData("  a  ", "a", "")]
    [InlineData("", "", "")]
    [InlineData(null, "", "")]
    [InlineData("· detalhe", "", "detalhe")]
    public void SplitSummary_PrimeiroSeparador(string? summary, string value, string detail) =>
        Assert.Equal((value, detail), BenchEventPresentation.SplitSummary(summary));

    [Fact]
    public void MergeTop_OrdenaLimitaEEmpateMantemSessao()
    {
        DashEvent Ev(string title, int hour) => new("", title, "", "", Day.AddHours(hour));
        var session = new List<DashEvent> { Ev("sessão", 2), Ev("sessão velha", -5) };
        var saved = new List<DashEvent> { Ev("salvo empate", 2), Ev("salvo", 1), Ev("salvo velho", -9) };
        var merged = BenchEventPresentation.MergeTop(session, saved);
        Assert.Equal(new[] { "sessão", "salvo empate", "salvo", "sessão velha" },
                     merged.Select(e => e.Title));
        Assert.Empty(BenchEventPresentation.MergeTop(session, saved, take: 0));
    }

    [Fact]
    public void When_HojeOuData()
    {
        var today = new DateTime(2026, 12, 13);
        Assert.Equal("hoje 14:05", new DashEvent("", "", "", "", Day).WhenText(today));
        Assert.Equal("12/12 14:05",
                     new DashEvent("", "", "", "", Day.AddDays(-1)).WhenText(today));
    }
}
