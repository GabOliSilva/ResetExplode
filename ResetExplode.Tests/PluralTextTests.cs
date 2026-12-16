using Xunit;

namespace ResetExplode.Tests;

/// <summary>Contagem na tela com singular/plural certos, sem "(s)".</summary>
public sealed class PluralTextTests
{
    [Fact]
    public void Count_SingularPluralEZero()
    {
        Assert.Equal("1 evento", PluralText.Count(1, "evento", "eventos"));
        Assert.Equal("12 eventos", PluralText.Count(12, "evento", "eventos"));
        Assert.Equal("0 eventos", PluralText.Count(0, "evento", "eventos"));
        Assert.Equal("0 eventos", PluralText.Count(-3, "evento", "eventos"));
        Assert.Equal("mais recente", PluralText.Word(1, "mais recente", "mais recentes"));
        Assert.Equal("mais recentes", PluralText.Word(2, "mais recente", "mais recentes"));
        Assert.Equal("dia", PluralText.Word(1.0, "dia", "dias"));
        Assert.Equal("dias", PluralText.Word(2.5, "dia", "dias"));
        Assert.Equal("dias", PluralText.Word(double.NaN, "dia", "dias"));
        // Plural segue o número exibido (uma casa), não o valor cru.
        Assert.Equal("dia", PluralText.Word(0.96, "dia", "dias"));
        Assert.Equal("dia", PluralText.Word(1.04, "dia", "dias"));
        Assert.Equal("dias", PluralText.Word(0.94, "dia", "dias"));
        Assert.Equal("dias", PluralText.Word(1.06, "dia", "dias"));
        Assert.Equal("dias", PluralText.Word(0.0, "dia", "dias"));
        Assert.Equal("1 erro", PluralText.Count(1L, "erro", "erros"));
        Assert.Equal("0 erros", PluralText.Count(-1L, "erro", "erros"));
        Assert.Equal("erro", PluralText.WordCapped(1, false, "erro", "erros"));
        Assert.Equal("erros", PluralText.WordCapped(1000, true, "erro", "erros"));
    }

    [Fact]
    public void Telas_ComUmUsamSingular()
    {
        Assert.Equal("1 jogo · Steam 1",
            LauncherPresentation.ScanSummary(new[] { "Steam" }));
        Assert.StartsWith("1 sensor ·",
            ShellPresentation.SensorsStatus(1, new System.DateTime(2026, 12, 16, 8, 5, 9),
                System.Globalization.CultureInfo.InvariantCulture));
        Assert.StartsWith("1 unidade ·",
            ShellPresentation.DrivesSummary(1, "10 GB", "32 GB"));
        Assert.StartsWith("1 disco · nenhum problema",
            DiskPresentation.HealthStatus(1, 0, new System.DateTime(2026, 12, 16, 8, 5, 9),
                System.Globalization.CultureInfo.InvariantCulture));
    }
}
