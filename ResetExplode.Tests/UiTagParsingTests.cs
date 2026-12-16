using Xunit;

namespace ResetExplode.Tests;

/// <summary>Tags da interface e casamento de nome do adaptador com o driver.</summary>
public sealed class UiTagParsingTests
{
    [Theory]
    [InlineData("2560x1440", 2560, 1440)]
    [InlineData("1920x1080", 1920, 1080)]
    [InlineData(null, 1920, 1080)]
    [InlineData("", 1920, 1080)]
    [InlineData("full", 1920, 1080)]
    [InlineData("0x1080", 1920, 1080)]
    [InlineData("-5x10", 1920, 1080)]
    [InlineData("1920", 1920, 1080)]
    [InlineData("1920x1080x60", 1920, 1080)]
    public void Resolution_PadraoSeMalformada(string? tag, int w, int h) =>
        Assert.Equal((w, h), UiTagParsing.Resolution(tag, 1920, 1080));

    [Theory]
    [InlineData("128,48", 128, 48)]
    [InlineData(null, 128, 48)]
    [InlineData("128", 128, 48)]
    [InlineData("a,b", 128, 48)]
    public void Pair_PadraoSeMalformado(string? tag, int a, int b) =>
        Assert.Equal((a, b), UiTagParsing.Pair(tag, 128, 48));

    [Fact]
    public void IntOr_E_DoubleOr()
    {
        Assert.Equal(60, UiTagParsing.IntOr("60", 20));
        Assert.Equal(20, UiTagParsing.IntOr(null, 20));
        Assert.Equal(20, UiTagParsing.IntOr("1.5", 20));
        Assert.Equal(0.6, UiTagParsing.DoubleOr("0.6", 1));
        Assert.Equal(1, UiTagParsing.DoubleOr(null, 1));
        Assert.Equal(1, UiTagParsing.DoubleOr("NaN", 1));
        Assert.Equal(1, UiTagParsing.DoubleOr("0,6", 1)); // tag é invariante, não pt-BR
    }

    [Theory]
    [InlineData("NVIDIA GeForce RTX 4070", "NVIDIA GeForce RTX 4070", true)]
    [InlineData("RTX 4070", "NVIDIA GeForce RTX 4070", true)]
    [InlineData("NVIDIA GeForce RTX 4070 Ti", "rtx 4070 ti", true)]
    [InlineData("  RTX 4070  ", "RTX 4070", true)]
    [InlineData("", "RTX 4070", false)] // vazio não casa com o primeiro driver
    [InlineData("RTX 4070", "", false)]
    [InlineData(null, "RTX 4070", false)]
    [InlineData("Radeon RX 7800", "RTX 4070", false)]
    [InlineData("RX 570", "AMD Radeon RX 5700 XT", false)] // modelo vizinho não casa
    [InlineData("AMD Radeon RX 570", "Radeon RX 570 Series", true)] // WMI × DXGI
    [InlineData("RTX 407", "NVIDIA GeForce RTX 4070", false)]
    public void AdapterNameMatches_NosDoisSentidos(string? adapter, string? driver, bool expected) =>
        Assert.Equal(expected, UiTagParsing.AdapterNameMatches(adapter, driver));
}
