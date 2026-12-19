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
        ("Bg", "#070B14", "#FFFFFF"),
        ("Panel", "#0B1120", "#F2F2F2"),
        ("Card", "#111A2E", "#FFFFFF"),
        ("Hover", "#182238", "#E4E4E4"),
        ("Line", "#24304D", "#CFCFCF"),
        ("LineStrong", "#3D5A8F", "#8A8A8A"),
        ("Fg", "#F2F6FF", "#111111"),
        ("Muted", "#B9C4DC", "#3F3F3F"),
        ("Faint", "#8494B3", "#5C5C5C"),
        ("Ink", "#000000", "#FFFFFF"),
        ("ThumbBrush", "#33FFFFFF", "#CFCFCF"),
        ("ThumbHover", "#59FFFFFF", "#A5A5A5"),
        ("ThumbDrag", "#5EA8FF", "#7A7A7A"),
        ("Accent", "#5EA8FF", "#005FCC"),
        ("AccentInk", "#06101F", "#FFFFFF"),
        ("Success", "#3ECF8E", "#067647"),
        ("Warning", "#FFB454", "#8A5A00"),
        // Overlay/aviso sobre o jogo: escuros nos dois modos normais;
        // no alto contraste seguem o sistema (ver Resolve).
        ("OverlayBg", "#E6080808", "#E6080808"),
        ("OverlayFg", "#F5F5F5", "#F5F5F5"),
        ("OverlayMuted", "#9A9A9A", "#9A9A9A"),
        ("OverlayLine", "#40FFFFFF", "#40FFFFFF"),
        ("GlassTop", "#182238", "#FFFFFF"),
        ("GlassBottom", "#0D1526", "#F4F7FC"),
        // Vidro v2 (Linear x Raycast): translúcido nos dois modos normais
        // (escuro sobre fundo escuro; branco sobre fundo claro); no alto
        // contraste vira superfície opaca do sistema (ver Resolve).
        ("GlassSurface1", "#A60B1120", "#A6FFFFFF"),
        ("GlassSurface2", "#B8111A2E", "#B8F4F7FC"),
        ("GlassFloating", "#D9182238", "#D9FFFFFF"),
        ("GlassLine", "#26FFFFFF", "#33000000"),
        (SystemColors.ControlBrushKey, "#070B14", "#FFFFFF"),
        (SystemColors.HighlightBrushKey, "#182940", "#E4E4E4"),
        (SystemColors.InactiveSelectionHighlightBrushKey, "#182940", "#E4E4E4"),
        // Texto sobre a seleção do sistema acompanha o fundo acima: sem
        // isto, item selecionado sumia no modo claro (texto claro sobre
        // fundo claro).
        (SystemColors.HighlightTextBrushKey, "#F2F6FF", "#111111"),
        (SystemColors.InactiveSelectionHighlightTextBrushKey, "#F2F6FF", "#111111"),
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
            ("GlassSurface1", surface), ("GlassSurface2", surface),
            ("GlassFloating", surface), ("GlassLine", system.GrayText),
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
            : (Color)ColorConverter.ConvertFromString(light ? "#1A005FCC" : "#2E5EA8FF");
    }

    private static string Hex(Color color) =>
        $"#{color.R:X2}{color.G:X2}{color.B:X2}";
}
