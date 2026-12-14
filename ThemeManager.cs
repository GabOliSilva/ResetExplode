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

    /// <summary>Alto contraste do Windows ativo na última aplicação do tema.</summary>
    public static bool IsHighContrast { get; private set; }

    /// <summary>Cores do sistema usadas no alto contraste (hex), injetáveis para teste.</summary>
    internal sealed record SystemPalette(
        string Window, string WindowText, string Highlight, string HighlightText,
        string GrayText, string HotTrack);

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
        // Overlay/aviso sobre o jogo: escuros nos dois modos normais;
        // no alto contraste seguem o sistema (ver Resolve).
        ("OverlayBg", "#E6080808", "#E6080808"),
        ("OverlayFg", "#F5F5F5", "#F5F5F5"),
        ("OverlayMuted", "#9A9A9A", "#9A9A9A"),
        ("OverlayLine", "#40FFFFFF", "#40FFFFFF"),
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

    /// <summary>
    /// Resolve a paleta final: sem alto contraste, escuro/claro da tabela;
    /// com alto contraste, as cores do sistema do usuário mandam (superfície
    /// = Window, texto = WindowText, hierarquia por peso/tamanho, sem
    /// brilho). Pura para teste com paletas fictícias.
    /// </summary>
    internal static (object Key, string Hex)[] Resolve(
        bool light, bool highContrast, SystemPalette system)
    {
        if (!highContrast)
            return Palette.Select(p => (p.Key, light ? p.Light : p.Dark)).ToArray();

        string surface = system.Window, text = system.WindowText;
        return new (object, string)[]
        {
            ("Bg", surface), ("Panel", surface), ("Card", surface),
            ("Hover", surface), ("Line", system.GrayText), ("LineStrong", text),
            ("Fg", text), ("Muted", text), ("Faint", text), ("Ink", surface),
            ("ThumbBrush", text), ("ThumbHover", text), ("ThumbDrag", text),
            ("Accent", text), ("AccentInk", surface),
            ("Success", text), ("Warning", text),
            ("GlassTop", surface), ("GlassBottom", surface),
            ("OverlayBg", surface), ("OverlayFg", text),
            ("OverlayMuted", text), ("OverlayLine", text),
            (SystemColors.ControlBrushKey, surface),
            (SystemColors.HighlightBrushKey, system.Highlight),
            (SystemColors.InactiveSelectionHighlightBrushKey, system.Highlight),
            (SystemColors.HighlightTextBrushKey, system.HighlightText),
            (SystemColors.InactiveSelectionHighlightTextBrushKey, system.HighlightText),
        };
    }

    public static void Apply(bool light)
    {
        IsLight = light;
        IsHighContrast = SystemParameters.HighContrast;
        var system = new SystemPalette(
            Hex(SystemColors.WindowColor), Hex(SystemColors.WindowTextColor),
            Hex(SystemColors.HighlightColor), Hex(SystemColors.HighlightTextColor),
            Hex(SystemColors.GrayTextColor), Hex(SystemColors.HotTrackColor));
        var res = Application.Current.Resources;
        foreach (var (key, hex) in Resolve(light, IsHighContrast, system))
        {
            var color = (Color)ColorConverter.ConvertFromString(hex);
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            res[key] = brush; // o XAML usa DynamicResource: trocar o pincel atualiza todos os controles na hora
            if (key is "GlassTop" or "GlassBottom")
                res[key + "Color"] = color;
        }
        res["GlowColor"] = IsHighContrast
            ? Colors.Transparent
            : (Color)ColorConverter.ConvertFromString(light ? "#1A005FCC" : "#2E2D4D73");
    }

    private static string Hex(Color color) =>
        $"#{color.R:X2}{color.G:X2}{color.B:X2}";
}
