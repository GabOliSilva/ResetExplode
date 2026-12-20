using System.Xml.Linq;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Guardas da pele Mac (fundação + casca), acabamento oficial congelado
/// por Gabriel em 2026-12-19 19:03 sobre as composições aprovadas:
/// vidro quente sobre cor, ladrilhos coloridos na lateral, seleção em
/// azul cheio, interruptor verde e a guarda N2 (nenhum Button ou
/// RadioButton sem estilo da casa — era a origem dos cartões brancos
/// dos prints de 2026-12-19, inventário da onda Interface do Zero).
/// Cada guarda aqui nasce vermelha na main anterior a esta frente:
/// sem os tokens Mac no tema, sem os estilos implícitos, com o Fg
/// como fundo dos controles e sem ladrilho nenhum na lateral, todas
/// falham. A prova visual continua sendo o print do app real na
/// revalidação de Gabriel; guarda verde é condição, não substituto.
/// </summary>
public sealed class MacSkinGuardTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static readonly XNamespace Xaml =
        "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace X =
        "http://schemas.microsoft.com/winfx/2006/xaml";

    private static XDocument Tema() =>
        XDocument.Load(Path.Combine(Raiz, "Theme.xaml"));

    private static XDocument Janela() =>
        XDocument.Load(Path.Combine(Raiz, "MainWindow.xaml"));

    private static string TemaTexto() =>
        File.ReadAllText(Path.Combine(Raiz, "Theme.xaml"));

    private static string BlocoDoEstilo(string tema, string marcador)
    {
        int inicio = tema.IndexOf(marcador, StringComparison.Ordinal);
        Assert.True(inicio >= 0, $"estilo não encontrado: {marcador}");
        int fim = tema.IndexOf("</Style>", inicio, StringComparison.Ordinal);
        Assert.True(fim > inicio, $"fecho do estilo não encontrado: {marcador}");
        return tema[inicio..fim];
    }

    [Theory]
    [InlineData("CardWarm")]
    [InlineData("GlassWarm")]
    [InlineData("GlassEdge")]
    [InlineData("SwitchOn")]
    [InlineData("SwitchOff")]
    [InlineData("WarnEdge")]
    [InlineData("WarnSoft")]
    [InlineData("RadiusShell")]
    public void Tema_ExpoeTokensDaPeleMac(string chave)
    {
        Assert.Contains($"x:Key=\"{chave}\"", TemaTexto());
    }

    [Fact]
    public void Raios_SaoOsDaPeleMac()
    {
        Assert.Equal(16, DesignTokens.RadiusCard);
        Assert.Equal(20, DesignTokens.RadiusModal);
        Assert.Equal(24, DesignTokens.RadiusShell);
        Assert.True(DesignTokens.RadiusPanel < DesignTokens.RadiusCard);
        Assert.True(DesignTokens.RadiusCard < DesignTokens.RadiusModal);
        Assert.True(DesignTokens.RadiusModal < DesignTokens.RadiusShell);
    }

    // Guarda N2: o tema precisa declarar estilo implícito (sem x:Key)
    // para os controles que renderizavam no tema claro padrão do WPF
    // quando esquecidos sem Style. Button e RadioButton são a guarda;
    // ToolTip e ContextMenu/MenuItem entram porque a pele os constrói
    // pela primeira vez nesta frente.
    [Theory]
    [InlineData("Button")]
    [InlineData("RadioButton")]
    [InlineData("ToolTip")]
    [InlineData("ContextMenu")]
    [InlineData("MenuItem")]
    public void Tema_TemEstiloImplicitoDaCasa(string tipo)
    {
        bool existe = Tema().Descendants(Xaml + "Style").Any(e =>
            e.Attribute("TargetType")?.Value == tipo
            && e.Attribute(X + "Key") is null);
        Assert.True(existe, $"sem estilo implícito para {tipo}");
    }

    [Fact]
    public void Fundacao_InterruptorLigadoEhVerde_SemFgDeFundo()
    {
        string tema = TemaTexto();
        string interruptor = BlocoDoEstilo(tema, "<Style TargetType=\"CheckBox\">");
        Assert.Contains("SwitchOn", interruptor);
        Assert.DoesNotContain(
            "Property=\"Background\" Value=\"{DynamicResource Fg}\"", interruptor);
        Assert.DoesNotContain(
            "Property=\"Fill\" Value=\"{DynamicResource Ink}\"", interruptor);
    }

    [Fact]
    public void Fundacao_ChipMarcadoEhAcento_SemFgDeFundo()
    {
        string chip = BlocoDoEstilo(TemaTexto(), "x:Key=\"Chip\"");
        Assert.Contains(
            "Property=\"Background\" Value=\"{DynamicResource Accent}\"", chip);
        Assert.DoesNotContain(
            "Property=\"Background\" Value=\"{DynamicResource Fg}\"", chip);
    }

    [Fact]
    public void Fundacao_TrilhoDoSliderPreenchidoEhAcento()
    {
        // T4 (sliders desenhados): o preenchimento deixou de pintar Accent
        // fixo e passou a receber o Background do Slider pela cadeia de
        // TemplateBinding — a cor padrão continua sendo o Accent, agora
        // declarado no estilo implícito de Slider, e é isso que esta
        // guarda passa a afirmar (a guarda específica da cadeia, dos
        // canais e do desabilitado vive em SlidersDesenhadosTests).
        string trilho = BlocoDoEstilo(TemaTexto(), "x:Key=\"SliderFill\"");
        Assert.Contains("Background=\"{TemplateBinding Background}\"", trilho);
        Assert.DoesNotContain("Background=\"{DynamicResource Fg}\"", trilho);
        string implicito = BlocoDoEstilo(TemaTexto(), "<Style TargetType=\"Slider\">");
        Assert.Contains(
            "Property=\"Background\" Value=\"{DynamicResource Accent}\"", implicito);
    }

    [Fact]
    public void Fundacao_CartaoAgrupadoUsaOTomQuente()
    {
        string cartao = BlocoDoEstilo(TemaTexto(), "x:Key=\"CardBorder\"");
        Assert.Contains(
            "Property=\"Background\" Value=\"{DynamicResource CardWarm}\"", cartao);
        string vidro = BlocoDoEstilo(TemaTexto(), "x:Key=\"GlassCard\"");
        Assert.DoesNotContain("GlassFloating", vidro);
    }

    [Fact]
    public void Casca_LateralEhVidroQuenteComFileteDeLuz()
    {
        XElement lateral = Janela().Descendants(Xaml + "Border")
            .Single(e => e.Attribute(X + "Name")?.Value == "Sidebar");
        Assert.Contains("GlassWarm",
            lateral.Attribute("Background")?.Value ?? "");
        Assert.Contains("GlassEdge",
            lateral.Attribute("BorderBrush")?.Value ?? "");
        Assert.Contains("RadiusShell",
            lateral.Attribute("CornerRadius")?.Value ?? "");
    }

    [Fact]
    public void Casca_RodapeDaLateralSegueCompleto()
    {
        // A casca nova envolve o conteúdo da lateral num Grid (vidro +
        // filete): o rodapé inteiro — aviso de sensores, minipainel e
        // versão — e a nota do Low precisam continuar dentro dela.
        XElement lateral = Janela().Descendants(Xaml + "Border")
            .Single(e => e.Attribute(X + "Name")?.Value == "Sidebar");
        var nomes = lateral.Descendants()
            .Select(e => e.Attribute(X + "Name")?.Value)
            .Where(n => n is not null)
            .ToHashSet();
        Assert.Contains("CpuSensorWarn", nomes);
        Assert.Contains("SideSensorsCard", nomes);
        Assert.Contains("SideVersion", nomes);
        Assert.Contains("LowModeNote", nomes);
        Assert.Contains("NavScroll", nomes);
    }

    [Fact]
    public void Casca_TodoDestinoTemLadrilhoColorido()
    {
        var itens = Janela().Descendants(Xaml + "RadioButton")
            .Where(e => e.Attribute("Style")?.Value.Contains("NavItem") == true)
            .ToList();
        Assert.Equal(20, itens.Count);
        var semLadrilho = itens
            .Where(item => !item.Descendants(Xaml + "Border").Any(b =>
                b.Attribute("Style")?.Value.Contains("NavTile") == true))
            .Select(item => item.Attribute(X + "Name")?.Value)
            .ToList();
        Assert.True(semLadrilho.Count == 0,
            "destinos sem ladrilho colorido: " + string.Join(", ", semLadrilho));
    }

    [Fact]
    public void Casca_CadaDestinoTemASuaCorDeLadrilhoNoTema()
    {
        string tema = TemaTexto();
        foreach (string ladrilho in new[]
                 {
                     "NavTileDash", "NavTileSettings", "NavTileSystem",
                     "NavTileSensors", "NavTileComponents", "NavTileEnergy",
                     "NavTileLauncher", "NavTileGames", "NavTileOverlay",
                     "NavTileBench", "NavTileStress", "NavTileOc",
                     "NavTileOptimize", "NavTileStartup", "NavTileReport",
                     "NavTileHistory", "NavTileDriver", "NavTileApps",
                     "NavTileInteg", "NavTilePorts",
                 })
            Assert.Contains($"x:Key=\"{ladrilho}\"", tema);
    }

    [Fact]
    public void Casca_ItemAtivoEhAzulCheio_SemABarrinhaAntiga()
    {
        string item = BlocoDoEstilo(TemaTexto(), "x:Key=\"NavItem\"");
        Assert.Contains("Property=\"IsChecked\"", item);
        Assert.Contains(
            "Property=\"Background\" Value=\"{DynamicResource Accent}\"", item);
        // A barrinha de 3px do item antigo não pode voltar: ativo é
        // preenchimento, não filete lateral.
        Assert.DoesNotContain("x:Name=\"bar\"", TemaTexto());
    }

    [Fact]
    public void Casca_BuscaSuperiorEhPilulaDaCasa()
    {
        XElement busca = Janela().Descendants(Xaml + "TextBox")
            .Single(e => e.Attribute(X + "Name")?.Value == "PageSearchBox");
        Assert.Contains("SearchBox", busca.Attribute("Style")?.Value ?? "");
        string estilo = BlocoDoEstilo(TemaTexto(), "x:Key=\"SearchBox\"");
        Assert.Contains("RadiusPill", estilo);
    }
}
