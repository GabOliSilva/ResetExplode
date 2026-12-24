using System.Windows;
using System.Xml.Linq;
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
            // Só overlay/aviso sobre o jogo, o vidro v2 e o polegar da
            // rolagem no escuro (branco translúcido sobre o vidro) são
            // translúcidos de propósito; a pele Mac soma o vidro quente
            // da lateral, o filete de luz e o aviso em atenção
            // translúcida, pelo mesmo motivo (cor sobre cor) — e a
            // paleta Ctrl+K soma o acento suave do selecionado e o
            // véu sobre o conteúdo, idem. A camada de sofisticação
            // (rodízio de 2026-12-23) soma o CardEdge: a paleta
            // carrega o PICO translúcido do degradê da borda
            // luminosa, como o CardSpecular — luz sobre a
            // superfície, pelo mesmo motivo.
            if (entry.Key is "OverlayBg" or "OverlayLine" or "GlassSurface1" or "GlassSurface2" or "GlassFloating" or "GlassLine" or "Line" or "LineStrong" or "ThumbBrush" or "ThumbHover" or "GlassWarm" or "GlassEdge" or "GlassSpecular" or "PanelSpecular" or "WarnEdge" or "WarnSoft" or "AccentSoft" or "Veil" or "SearchFieldBg" or "SecondaryGlass" or "CardSpecular" or "CardEdge") return;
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
        Assert.Contains(SystemColors.HighlightTextBrushKey, keys);
        Assert.Contains(SystemColors.InactiveSelectionHighlightTextBrushKey, keys);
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
    public void Palette_TextosTemContrasteAASobreTodasAsSuperficies()
    {
        var byKey = ThemeManager.Palette
            .Where(p => p.Key is string)
            .ToDictionary(p => (string)p.Key);
        // Texto principal, secundário e apagado sobre fundo, painel, cartão
        // e hover, nos dois modos: WCAG AA para texto normal pede 4.5:1.
        foreach (string text in new[] { "Fg", "Muted", "Faint" })
        foreach (string surface in new[] { "Bg", "Panel", "Card", "Hover" })
        {
            Assert.True(Contrast(Parse(byKey[text].Dark), Parse(byKey[surface].Dark)) >= 4.5,
                $"{text} escuro sobre {surface}");
            Assert.True(Contrast(Parse(byKey[text].Light), Parse(byKey[surface].Light)) >= 4.5,
                $"{text} claro sobre {surface}");
        }
        // Texto sobre botão primário (Ink sobre Fg) também.
        Assert.True(Contrast(Parse(byKey["Ink"].Dark), Parse(byKey["Fg"].Dark)) >= 4.5);
        Assert.True(Contrast(Parse(byKey["Ink"].Light), Parse(byKey["Fg"].Light)) >= 4.5);
    }

    [Fact]
    public void Palette_XamlConfereComOPadraoEscuro()
    {
        // A paleta vive duplicada (Theme.xaml e ThemeManager.Palette): sem
        // esta guarda, o XAML pode divergir em silêncio do que é testado.
        string raiz = GuardasContencaoTests.RaizPublica();
        XDocument theme = XDocument.Load(Path.Combine(raiz, "Theme.xaml"));
        XNamespace xaml = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
        XNamespace x = "http://schemas.microsoft.com/winfx/2006/xaml";
        var brushes = theme.Descendants(xaml + "SolidColorBrush")
            .Where(e => e.Attribute(x + "Key")?.Value is string)
            .ToDictionary(
                e => e.Attribute(x + "Key")!.Value,
                e => e.Attribute("Color")!.Value);
        foreach ((object key, string dark, _) in ThemeManager.Palette)
        {
            if (key is not string name) continue;
            if (name == "CardSpecular")
            {
                // Correção B1 da PR #1259: o CardSpecular é um
                // GRADIENTE (LinearGradientBrush), não um pincel
                // sólido — a paleta carrega o PICO dele, e a
                // conferência é pelo stop central do gradiente,
                // com o mesmo valor exato do escuro (não é
                // afrouxamento: a forma muda porque o recurso é
                // degradê; o espelho inteiro — paleta, Resolve,
                // DesignTokens, consumo dinâmico e reconstrução
                // no Apply — é amarrado pela guarda nova
                // CardSpecularEspelhoTests).
                var gradiente = theme.Descendants(xaml + "LinearGradientBrush")
                    .Single(e => e.Attribute(x + "Key")?.Value == "CardSpecular");
                var stops = gradiente.Elements(xaml + "GradientStop")
                    .Select(s => s.Attribute("Color")!.Value)
                    .ToArray();
                Assert.Equal(3, stops.Length);
                Assert.Equal(dark, stops[1], ignoreCase: true);
                continue;
            }
            if (name == "CardEdge")
            {
                // Camada de sofisticação (rodízio de 2026-12-23): o
                // CardEdge é o PICO de um degradê (CardEdgeBrush),
                // não um pincel sólido — mesmo caso do CardSpecular
                // acima. A conferência é pelo PRIMEIRO stop do
                // degradê (o pico mora no topo da borda), com o
                // valor exato do escuro; o espelho inteiro é
                // amarrado pela SofisticacaoEspelhoGuardTests.
                var degradêBorda = theme.Descendants(xaml + "LinearGradientBrush")
                    .Single(e => e.Attribute(x + "Key")?.Value == "CardEdgeBrush");
                var stopsBorda = degradêBorda.Elements(xaml + "GradientStop")
                    .Select(s => s.Attribute("Color")!.Value)
                    .ToArray();
                Assert.True(stopsBorda.Length >= 2);
                Assert.Equal(dark, stopsBorda[0], ignoreCase: true);
                continue;
            }
            Assert.True(brushes.TryGetValue(name, out string? color), name);
            Assert.Equal(dark, color, ignoreCase: true);
        }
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

    [Fact]
    public void Palette_AcentoEStatusTemContrasteAA()
    {
        var byKey = ThemeManager.Palette
            .Where(p => p.Key is string)
            .ToDictionary(p => (string)p.Key);
        foreach (string text in new[] { "Accent", "Success", "Warning", "Fg", "Muted", "Faint" })
        foreach (string surface in new[] { "Bg", "Card", "GlassTop", "GlassBottom" })
        {
            Assert.True(Contrast(Parse(byKey[text].Dark), Parse(byKey[surface].Dark)) >= 4.5,
                $"{text} escuro sobre {surface}");
            Assert.True(Contrast(Parse(byKey[text].Light), Parse(byKey[surface].Light)) >= 4.5,
                $"{text} claro sobre {surface}");
        }
        Assert.True(Contrast(Parse(byKey["AccentInk"].Dark), Parse(byKey["Accent"].Dark)) >= 4.5);
        Assert.True(Contrast(Parse(byKey["AccentInk"].Light), Parse(byKey["Accent"].Light)) >= 4.5);
    }

    [Theory]
    [InlineData("#000000", "#FFFFFF")] // branco sobre preto
    [InlineData("#FFFFFF", "#000000")] // preto sobre branco
    [InlineData("#000000", "#FFFF00")] // amarelo sobre preto
    public void AltoContraste_SegueCoresDoSistemaComContraste(string window, string windowText)
    {
        var system = new ThemeManager.SystemPalette(
            window, windowText, windowText, window, windowText, windowText);
        var resolved = ThemeManager.Resolve(light: false, highContrast: true, system)
            .Where(p => p.Key is string)
            .ToDictionary(p => (string)p.Key, p => p.Hex);
        Assert.Equal(window, resolved["Bg"]);
        Assert.Equal(window, resolved["GlassTop"]);
        Assert.Equal(window, resolved["GlassSurface1"]);
        Assert.Equal(window, resolved["GlassFloating"]);
        Assert.Equal(windowText, resolved["Fg"]);
        Assert.Equal(windowText, resolved["Muted"]);
        Assert.True(Contrast(Parse(resolved["Fg"]), Parse(resolved["Bg"])) >= 4.5);
        Assert.True(Contrast(Parse(resolved["AccentInk"]), Parse(resolved["Accent"])) >= 4.5);
        // Sem alto contraste, a tabela escuro/claro continua mandando.
        var normal = ThemeManager.Resolve(light: true, highContrast: false, system)
            .Where(p => p.Key is string)
            .ToDictionary(p => (string)p.Key, p => p.Hex);
        Assert.Equal("#FFFFFF", normal["Bg"]);
        Assert.Equal("#111111", normal["Fg"]);
    }

    [Fact]
    public void AltoContraste_ConsultadoEReaplicado()
    {
        string raiz = GuardasContencaoTests.RaizPublica();
        Assert.Contains("SystemParameters.HighContrast",
            File.ReadAllText(Path.Combine(raiz, "ThemeManager.cs")));
        string janela = File.ReadAllText(Path.Combine(raiz, "MainWindow.xaml.cs"));
        Assert.Contains("SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged", janela);
        Assert.Contains("SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged", janela);
    }

    // Emenda da Frente J (janela do overlay): a superfície da janela do
    // overlay passou a ser o degradê OverlayGlass (grafite 58% → 46%,
    // ficha-overlay J1). A guarda aceita o novo token como superfície
    // gerida — forma equivalente e mais forte, não afrouxamento: o
    // OverlayGlass é reconstruído no ThemeManager.Apply pelo mecanismo
    // especial dos degradês e, no alto contraste, vira a superfície do
    // sistema (a guarda nova OverlayJanelaGuardTests amarra essa
    // reconstrução e os stops). ToastWindow segue em GlassFloating.
    [Fact]
    public void OverlayEAviso_SemHexFixoESeguemAltoContraste()
    {
        string raiz = GuardasContencaoTests.RaizPublica();
        foreach (string arquivo in new[] { "ToastWindow.xaml", "OverlayWindow.xaml" })
        {
            string xaml = File.ReadAllText(Path.Combine(raiz, arquivo));
            Assert.DoesNotContain("Foreground=\"#", xaml);
            Assert.DoesNotContain("Background=\"#", xaml);
            // Superfície gerida pela paleta: a de overlay ou o vidro
            // flutuante v2 — as duas são substituídas por Apply/Resolve,
            // inclusive no alto contraste (provado abaixo).
            Assert.True(
                xaml.Contains("DynamicResource OverlayBg") || xaml.Contains("DynamicResource GlassFloating") ||
                xaml.Contains("DynamicResource OverlayGlass"),
                arquivo);
        }
        var system = new ThemeManager.SystemPalette(
            "#FFFFFF", "#000000", "#000000", "#FFFFFF", "#000000", "#000000");
        var resolved = ThemeManager.Resolve(light: false, highContrast: true, system)
            .Where(p => p.Key is string)
            .ToDictionary(p => (string)p.Key, p => p.Hex);
        Assert.Equal("#FFFFFF", resolved["OverlayBg"]);
        Assert.Equal("#000000", resolved["OverlayFg"]);
        Assert.Equal("#000000", resolved["OverlayFaint"]);
        Assert.Equal("#FFFFFF", resolved["GlassFloating"]);
        Assert.Equal("#FFFFFF", resolved["GlassSurface1"]);
    }
}

