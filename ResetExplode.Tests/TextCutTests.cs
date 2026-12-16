using Xunit;

namespace ResetExplode.Tests;

/// <summary>Corte de texto livre nunca parte emoji ao meio.</summary>
public sealed class TextCutTests
{
    private const string Emoji = "\U0001F600"; // par de surrogates

    [Fact]
    public void Prefix_Bordas()
    {
        Assert.Equal("", TextCut.Prefix(null, 10));
        Assert.Equal("", TextCut.Prefix("", 10));
        Assert.Equal("", TextCut.Prefix("abc", 0));
        Assert.Equal("", TextCut.Prefix("abc", -3));
        Assert.Equal("abc", TextCut.Prefix("abc", 3));
        Assert.Equal("abc", TextCut.Prefix("abc", 99));
        Assert.Equal("ab", TextCut.Prefix("abcd", 2));
    }

    [Fact]
    public void Prefix_NaoParteParDeSurrogates()
    {
        // Corte cairia entre as metades: devolve um a menos, sem metade solta.
        string cut = TextCut.Prefix("ab" + Emoji + "cd", 3);
        Assert.Equal("ab", cut);
        Assert.False(cut.Any(char.IsSurrogate));
        // Par inteiro dentro do teto fica.
        Assert.Equal("ab" + Emoji, TextCut.Prefix("ab" + Emoji + "cd", 4));
        // Emoji logo no início com teto 1: nada de metade solta.
        Assert.Equal("", TextCut.Prefix(Emoji + "ab", 1));
    }

    [Fact]
    public void CortesDeTela_LogERelatorio_SemMetadeSolta()
    {
        // Confirmação do Jogar elevado: emoji na fronteira dos 297.
        string confirm = LauncherPresentation.ElevatedPlayConfirmText(
            new string('a', 296) + Emoji + new string('b', 50), null);
        Assert.False(confirm.Any(char.IsSurrogate));
        Assert.Contains(new string('a', 296) + "...", confirm);

        // Linha única do resumo headless: emoji na fronteira dos 500.
        string line = HeadlessReport.SingleLine(
            new string('a', 499) + Emoji + new string('b', 50));
        Assert.Equal(new string('a', 499), line);

        // Id de dispositivo Corsair: emoji na fronteira dos 14.
        string diag = IntegPresentation.CorsairDeviceDiag("Teclado", "K70",
            new string('1', 13) + Emoji + "xyz", 100, 100, 1, 5, 0.5,
            "lidos", System.Globalization.CultureInfo.InvariantCulture);
        Assert.Contains("id=" + new string('1', 13) + "…", diag);

        // Título do gráfico do relatório: emoji na fronteira dos 34.
        string svg = ReportBuilder.ComparisonChartSvg(new[]
        {
            new MetricComparison("k", new string('a', 33) + Emoji + " resto",
                10, 5, 5, 3, DateTimeOffset.UnixEpoch),
        });
        Assert.Contains(new string('a', 33) + "…", svg);
        Assert.DoesNotContain("\uD83D</text>", svg);
    }
}
