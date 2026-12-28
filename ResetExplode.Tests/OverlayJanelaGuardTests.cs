using System.Globalization;
using System.Xml.Linq;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Guardas da Frente J (Onda Excelência Visual, ficha-overlay.md §2) —
/// a JANELA do overlay sobre o jogo (OverlayWindow.xaml/.cs), medida
/// contra o vidro flutuante da pele Mac congelada: degradê grafite
/// 46–58% com borda a 20%, FPS em Mono 28/600, hierarquia rótulo/valor
/// nas linhas de sensor, secundários em 12–13 e gráfico de frametime
/// com linha de 2px na cor da série sobre grade rgba(.06).
///
/// Divergência nomeada (não é PASSA e não entra nestas guardas como
/// fechada): J2 (blur 30 + saturate 1,9 atrás do vidro) — a pesquisa
/// de vidro premium (2026-12-21) prova que WPF não tem backdrop-filter
/// e que snapshot/VisualBrush só alcançam o conteúdo do próprio app;
/// atrás desta janela está o JOGO (HWND externo, airspace). A técnica
/// sancionada que resta é a tinta (§1.8 da pesquisa: vidro falso bem
/// feito) — degradê grafite + borda — declarada como fallback sólido
/// no corpo da PR. J5 era só o comentário (RadiusModal 18 × token 20),
/// corrigido no XAML e amarrado aqui.
/// </summary>
public sealed class OverlayJanelaGuardTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();
    private static readonly XNamespace W = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2006/xaml";
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private static XDocument Janela() =>
        XDocument.Load(Path.Combine(Raiz, "OverlayWindow.xaml"));

    private static XDocument Tema() =>
        XDocument.Load(Path.Combine(Raiz, "Theme.xaml"));

    private static XElement PorNome(XDocument doc, string nome) =>
        doc.Descendants().Single(e => e.Attribute(X + "Name")?.Value == nome);

    private static string Solido(XDocument tema, string chave) =>
        tema.Descendants(W + "SolidColorBrush")
            .Single(e => e.Attribute(X + "Key")?.Value == chave)
            .Attribute("Color")!.Value;

    private static string JanelaCs() =>
        File.ReadAllText(Path.Combine(Raiz, "OverlayWindow.xaml.cs"));

    [Fact]
    public void Fundo_DegradeGrafiteDe58A46NoTokenOverlayGlass()
    {
        var vidro = Tema().Descendants(W + "LinearGradientBrush")
            .Single(e => e.Attribute(X + "Key")?.Value == "OverlayGlass");
        var stops = vidro.Elements(W + "GradientStop")
            .Select(s => s.Attribute("Color")!.Value).ToArray();
        // rgba(38,47,64,.58) → rgba(38,47,64,.46): mesma faixa 46–58%,
        // tinta da Superfície 4 da Direção A (Onda 0, 2026-12-28).
        Assert.Equal(new[] { "#94262F40", "#75262F40" }, stops);
    }

    [Fact]
    public void Janela_UsaVidroGrafiteEBordaA20SemVidroBranco8()
    {
        var box = PorNome(Janela(), "Box");
        Assert.Equal("{DynamicResource OverlayGlass}", box.Attribute("Background")?.Value);
        Assert.Equal("{DynamicResource OverlayLine}", box.Attribute("BorderBrush")?.Value);
        Assert.Equal("#33FFFFFF", Solido(Tema(), "OverlayLine")); // 20%
        string xaml = File.ReadAllText(Path.Combine(Raiz, "OverlayWindow.xaml"));
        Assert.DoesNotContain("GlassFloating", xaml, StringComparison.Ordinal);
        Assert.DoesNotContain("GlassLine", xaml, StringComparison.Ordinal);
    }

    [Fact]
    public void PaletaDaJanela_AlinhadaAosTokensNormativos()
    {
        // J16: nada de paleta paralela divergente — Overlay* valem o
        // mesmo que Fg/Muted/Faint normativos, no XAML e na Palette.
        Assert.Equal("#F2F5F9", Solido(Tema(), "OverlayFg"));
        Assert.Equal("#9AA7B8", Solido(Tema(), "OverlayMuted"));
        Assert.Equal("#7C8DA3", Solido(Tema(), "OverlayFaint"));
        var paleta = ThemeManager.Palette
            .Where(p => p.Key is string)
            .ToDictionary(p => (string)p.Key, p => p.Dark);
        Assert.Equal("#F2F5F9", paleta["OverlayFg"]);
        Assert.Equal("#9AA7B8", paleta["OverlayMuted"]);
        Assert.Equal("#7C8DA3", paleta["OverlayFaint"]);
        Assert.Equal("#33FFFFFF", paleta["OverlayLine"]);
    }

    [Fact]
    public void AltoContraste_OverlayGlassReconstruidoNoApply()
    {
        // O degradê não é chave da Palette (só sólidos): quem o mantém
        // gerido pela paleta é a reconstrução no Apply, com ramo de
        // alto contraste para a superfície do sistema.
        string tm = File.ReadAllText(Path.Combine(Raiz, "ThemeManager.cs"));
        Assert.Contains("res[\"OverlayGlass\"]", tm, StringComparison.Ordinal);
        Assert.Contains("#94262F40", tm, StringComparison.Ordinal);
        Assert.Contains("#75262F40", tm, StringComparison.Ordinal);
    }

    [Fact]
    public void Fps_DestaqueMono28SemiBold()
    {
        var fps = PorNome(Janela(), "OFps");
        Assert.Equal("28", fps.Attribute("FontSize")?.Value);
        Assert.Equal("SemiBold", fps.Attribute("FontWeight")?.Value);
        Assert.Equal("{StaticResource Mono}", fps.Attribute("FontFamily")?.Value);
    }

    [Fact]
    public void UnidadeESecundarios_NosDegrausDaFicha()
    {
        var doc = Janela();
        Assert.Equal("15", PorNome(doc, "OFpsUnit").Attribute("FontSize")?.Value);
        Assert.Equal("13", PorNome(doc, "OFrameTime").Attribute("FontSize")?.Value);
        Assert.Equal("13", PorNome(doc, "OLow").Attribute("FontSize")?.Value);
        var jogo = PorNome(doc, "OGame");
        Assert.Equal("12", jogo.Attribute("FontSize")?.Value);
        Assert.Equal("{DynamicResource OverlayFaint}", jogo.Attribute("Foreground")?.Value);
    }

    [Fact]
    public void LinhasDeSensor_Rotulo12MutedEValor14Mono()
    {
        var modelo = Janela().Descendants(W + "DataTemplate").Single();
        var textos = modelo.Descendants(W + "TextBlock").ToArray();
        Assert.Equal(2, textos.Length);
        // Rótulo: 12px no secundário. Valor: 14px Mono no principal.
        Assert.Equal("12", textos[0].Attribute("FontSize")?.Value);
        Assert.Equal("{DynamicResource OverlayMuted}", textos[0].Attribute("Foreground")?.Value);
        Assert.Equal("14", textos[1].Attribute("FontSize")?.Value);
        Assert.Equal("{StaticResource Mono}", textos[1].Attribute("FontFamily")?.Value);
        Assert.Equal("{DynamicResource OverlayFg}", textos[1].Attribute("Foreground")?.Value);
    }

    [Fact]
    public void NenhumFontSizeAbaixoDe12NaJanela()
    {
        foreach (var e in Janela().Descendants())
        {
            foreach (string attr in new[] { "FontSize", "TextElement.FontSize" })
            {
                string? v = e.Attribute(attr)?.Value;
                if (v != null)
                    Assert.True(double.Parse(v, Inv) >= 12, $"{e.Name.LocalName} {attr}={v}");
            }
        }
    }

    [Fact]
    public void Grafico_Linha2pxNaCorDaSerieComGradeSemBrancoLiteral()
    {
        string cs = JanelaCs();
        Assert.Contains("StrokeThickness = 2", cs, StringComparison.Ordinal);
        Assert.Contains("FindResource(\"Accent\")", cs, StringComparison.Ordinal);
        Assert.Contains("FindResource(\"OverlayLine\")", cs, StringComparison.Ordinal);
        Assert.Contains("0x0F", cs, StringComparison.Ordinal); // grade rgba(.06)
        Assert.DoesNotContain("Brushes.White", cs, StringComparison.Ordinal);
    }

    [Fact]
    public void ComentarioDaJanela_CitaRadiusModal20()
    {
        string xaml = File.ReadAllText(Path.Combine(Raiz, "OverlayWindow.xaml"));
        Assert.Contains("RadiusModal (20)", xaml, StringComparison.Ordinal);
        Assert.DoesNotContain("RadiusModal (18)", xaml, StringComparison.Ordinal);
    }

    [Fact]
    public void ErroDeDeteccao_TemCaraDeErroNaJanela()
    {
        var show = new HashSet<string> { "fps", "low1", "frametime", "graph" };
        var erro = OverlayPlacement.BuildView(null, 0, show, null, Inv, error: "ETW indisponível");
        Assert.True(erro.DetectionError);
        Assert.Equal("detecção indisponível", erro.LowText);
        // Sem erro, o mesmo f nulo é só espera de jogo.
        var espera = OverlayPlacement.BuildView(null, 0, show, null, Inv);
        Assert.False(espera.DetectionError);
        Assert.Equal("aguardando jogo", espera.LowText);
    }

    [Fact]
    public void FiacaoDoErro_ChegaAJanelaPeloUpdate()
    {
        string cs = JanelaCs();
        Assert.Contains("view.DetectionError", cs, StringComparison.Ordinal);
        Assert.Contains("FindResource(\"DangerText\")", cs, StringComparison.Ordinal);
        string janelaPrincipal = File.ReadAllText(Path.Combine(Raiz, "MainWindow.xaml.cs"));
        Assert.Contains("_frames.Error", janelaPrincipal, StringComparison.Ordinal);
    }
}
