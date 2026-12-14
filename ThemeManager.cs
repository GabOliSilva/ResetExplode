using System.Windows;
using System.Windows.Media;

namespace ResetExplode;

/// <summary>
/// Troca entre modo escuro e claro substituindo os pincéis da paleta (Theme.xaml). O XAML os referencia com DynamicResource,
/// então a troca vale na hora, sem recarregar janelas. Overlay e aviso de dispositivo ficam sempre escuros (aparecem sobre jogos).
/// </summary>
public static class ThemeManager
{
    public static bool IsLight { get; private set; }

    // Interna para teste: a paleta precisa ter chaves únicas, hex válidos e
    // contraste de leitura nos dois modos (ver ThemeManagerTests).
    internal static readonly (object Key, string Dark, string Light)[] Palette =
    {
        ("Bg", "#000000", "#FFFFFF"),
        ("Panel", "#080808", "#F2F2F2"),
        ("Card", "#0E0E0E", "#FFFFFF"),
        ("Hover", "#181818", "#E4E4E4"),
        ("Line", "#1F1F1F", "#CFCFCF"),
        ("LineStrong", "#3A3A3A", "#8A8A8A"),
        ("Fg", "#F5F5F5", "#111111"),
        ("Muted", "#8C8C8C", "#3F3F3F"),
        ("Faint", "#848484", "#5C5C5C"),
        ("Ink", "#000000", "#FFFFFF"),
        ("ThumbBrush", "#2E2E2E", "#CFCFCF"),
        ("ThumbHover", "#6A6A6A", "#A5A5A5"),
        ("ThumbDrag", "#9A9A9A", "#7A7A7A"),
        ("Accent", "#7DB4FF", "#005FCC"),
        ("AccentInk", "#001A33", "#FFFFFF"),
        ("Success", "#6EE7A8", "#067647"),
        ("Warning", "#FFD166", "#8A5A00"),
        ("GlassTop", "#141A24", "#FFFFFF"),
        ("GlassBottom", "#0B0F16", "#F4F7FC"),
        (SystemColors.ControlBrushKey, "#000000", "#FFFFFF"),
        (SystemColors.HighlightBrushKey, "#181818", "#E4E4E4"),
        (SystemColors.InactiveSelectionHighlightBrushKey, "#181818", "#E4E4E4"),
        // Texto sobre a seleção do sistema acompanha o fundo acima: sem
        // isto, item selecionado sumia no modo claro (texto claro sobre
        // fundo claro).
        (SystemColors.HighlightTextBrushKey, "#F5F5F5", "#111111"),
        (SystemColors.InactiveSelectionHighlightTextBrushKey, "#F5F5F5", "#111111"),
    };

    public static void Apply(bool light)
    {
        IsLight = light;
        var res = Application.Current.Resources;
        foreach (var (key, dark, lightHex) in Palette)
        {
            var color = (Color)ColorConverter.ConvertFromString(light ? lightHex : dark);
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            res[key] = brush; // o XAML usa DynamicResource: trocar o pincel atualiza todos os controles na hora
            if (key is "GlassTop" or "GlassBottom")
                res[key + "Color"] = color;
        }
        res["GlowColor"] = (Color)ColorConverter.ConvertFromString(
            light ? "#1A005FCC" : "#2E2D4D73");
    }
}

