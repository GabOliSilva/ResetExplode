using System.Windows;
using System.Windows.Media;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Paleta de temas: chaves únicas (uma repetida sobrescreveria o pincel),
/// hex válidos nos dois modos e contraste de leitura do texto principal
/// sobre o fundo. Não chama Apply: isso exige a Application da UI.
/// </summary>
public sealed class ThemeManagerTests
{
    private static Color Parse(string hex) =>
        (Color)ColorConverter.ConvertFromString(hex);

    private static double Luminance(Color c)
    {
        static double Channel(byte v)
        {
            double s = v / 255.0;
            return s <= 0.03928 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4);
        }
        return 0.2126 * Channel(c.R) + 0.7152 * Channel(c.G) + 0.0722 * Channel(c.B);
    }

    private static double Contrast(Color a, Color b)
    {
        double la = Luminance(a), lb = Luminance(b);
        return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);
    }

    [Fact]
    public void Palette_ChavesUnicasEHexValidos()
    {
        var keys = ThemeManager.Palette.Select(p => p.Key.ToString()).ToArray();
        Assert.Equal(keys.Length, keys.Distinct().Count());
        Assert.All(ThemeManager.Palette, entry =>
        {
            Assert.Equal(255, Parse(entry.Dark).A);
            Assert.Equal(255, Parse(entry.Light).A);
        });
    }

    [Fact]
    public void Palette_ContemAsChavesDoXamlEAsDoSistema()
    {
        var keys = ThemeManager.Palette.Select(p => p.Key).ToHashSet();
        foreach (string key in new[]
                 { "Bg", "Panel", "Card", "Hover", "Line", "LineStrong", "Fg", "Muted", "Faint", "Ink" })
            Assert.Contains(key, keys);
        Assert.Contains(SystemColors.ControlBrushKey, keys);
        Assert.Contains(SystemColors.HighlightBrushKey, keys);
    }

    [Fact]
    public void Palette_TextoPrincipalTemContrasteNosDoisModos()
    {
        var byKey = ThemeManager.Palette
            .Where(p => p.Key is string)
            .ToDictionary(p => (string)p.Key);
        // WCAG AA para texto normal pede 4.5:1; Fg sobre Bg e sobre Card.
        Assert.True(Contrast(Parse(byKey["Fg"].Dark), Parse(byKey["Bg"].Dark)) >= 4.5);
        Assert.True(Contrast(Parse(byKey["Fg"].Dark), Parse(byKey["Card"].Dark)) >= 4.5);
        Assert.True(Contrast(Parse(byKey["Fg"].Light), Parse(byKey["Bg"].Light)) >= 4.5);
        Assert.True(Contrast(Parse(byKey["Fg"].Light), Parse(byKey["Card"].Light)) >= 4.5);
        // Texto secundário também precisa ser legível sobre o fundo.
        Assert.True(Contrast(Parse(byKey["Muted"].Dark), Parse(byKey["Bg"].Dark)) >= 4.5);
        Assert.True(Contrast(Parse(byKey["Muted"].Light), Parse(byKey["Bg"].Light)) >= 4.5);
    }

    [Fact]
    public void Palette_ModoClaroEhClaroEEscuroEhEscuro()
    {
        var byKey = ThemeManager.Palette
            .Where(p => p.Key is string)
            .ToDictionary(p => (string)p.Key);
        Assert.True(Luminance(Parse(byKey["Bg"].Light)) > Luminance(Parse(byKey["Bg"].Dark)));
        Assert.True(Luminance(Parse(byKey["Fg"].Dark)) > Luminance(Parse(byKey["Fg"].Light)));
    }
}
