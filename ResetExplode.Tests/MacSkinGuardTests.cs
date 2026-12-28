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

    private static string JanelaTexto() =>
        File.ReadAllText(Path.Combine(Raiz, "MainWindow.xaml"));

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
        Assert.Equal(14, DesignTokens.RadiusCard);
        Assert.Equal(20, DesignTokens.RadiusModal);
        Assert.Equal(20, DesignTokens.RadiusShell); // escada 6/10/14/20 da Direção A (Onda 0)
        Assert.True(DesignTokens.RadiusPanel < DesignTokens.RadiusCard);
        Assert.True(DesignTokens.RadiusCard < DesignTokens.RadiusModal);
        Assert.True(DesignTokens.RadiusModal <= DesignTokens.RadiusShell);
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
    public void Fundacao_ChipMarcadoEhDegradeCinzaDoSegmentado_SemFgDeFundo()
    {
        // D3b (Pesquisa C §4.8 + fichas 1/3/5): a gramática .seg dos
        // mockups aprovados substitui a seleção em Accent cheio — o
        // chip marcado é o degradê cinza SegSelectedBrush sobre o
        // trilho. A guarda antiga afirmava o Accent da direção
        // anterior, superada pela régua nova.
        string chip = BlocoDoEstilo(TemaTexto(), "x:Key=\"Chip\"");
        Assert.Contains(
            "Property=\"Background\" Value=\"{StaticResource SegSelectedBrush}\"", chip);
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
        // filete): o rodapé inteiro — aviso de sensores, a faixa de
        // sensores em linha única (D3c, ficha 1 §1: SideSensorsLine
        // substitui o cartão SideSensorsCard) e a versão — e a nota
        // do Low precisam continuar dentro dela.
        XElement lateral = Janela().Descendants(Xaml + "Border")
            .Single(e => e.Attribute(X + "Name")?.Value == "Sidebar");
        var nomes = lateral.Descendants()
            .Select(e => e.Attribute(X + "Name")?.Value)
            .Where(n => n is not null)
            .ToHashSet();
        Assert.Contains("CpuSensorWarn", nomes);
        Assert.Contains("SideSensorsLine", nomes);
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
        Assert.Equal(21, itens.Count);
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
    public void Casca_ItemAtivoUsaDegradeAzulETextoBranco()
    {
        // D1b da refação (mockup aprovado): o ativo da lateral é o
        // degradê azul da família do acento (NavActiveBrush; Onda 0
        // Direção A trocou os stops) com texto
        // branco (DashOnPrimary — branco nos modos normais e o
        // HighlightText do sistema no alto contraste, par do
        // Highlight que o Apply põe no lugar do degradê). O Accent
        // chapado + AccentInk da pele anterior saem da trigger.
        string item = BlocoDoEstilo(TemaTexto(), "x:Key=\"NavItem\"");
        Assert.Contains("Property=\"IsChecked\"", item);
        Assert.Contains(
            "Property=\"Background\" Value=\"{StaticResource NavActiveBrush}\"", item);
        Assert.Contains(
            "Property=\"Foreground\" Value=\"{DynamicResource DashOnPrimary}\"", item);
        Assert.DoesNotContain("AccentInk", item);
        Assert.Contains("x:Key=\"NavActiveBrush\"", TemaTexto());
        Assert.Contains("#3D7BF0", TemaTexto());
        Assert.Contains("#1F5FD6", TemaTexto());
        // A barrinha de 3px do item antigo não pode voltar: ativo é
        // preenchimento, não filete lateral.
        Assert.DoesNotContain("x:Name=\"bar\"", TemaTexto());
    }

    [Fact]
    public void Casca_PainelDeConteudoEhPanelWarmDeRaio24()
    {
        // D6 da refação: TODAS as páginas moram sobre o painel
        // PanelWarm (S1 da Direção A desde a Onda 0), RadiusShell
        // (RadiusShell), com filete GlassLine e a moldura da
        // lateral (16 à direita/abaixo).
        XElement painel = Janela().Descendants(Xaml + "Border")
            .Single(e => e.Attribute(X + "Name")?.Value == "ContentPanel");
        Assert.Equal("1", painel.Attribute("Grid.Row")?.Value);
        Assert.Equal("1", painel.Attribute("Grid.Column")?.Value);
        Assert.Contains("PanelWarm",
            painel.Attribute("Background")?.Value ?? "");
        Assert.Contains("GlassLine",
            painel.Attribute("BorderBrush")?.Value ?? "");
        Assert.Contains("RadiusShell",
            painel.Attribute("CornerRadius")?.Value ?? "");
        Assert.Equal("0,0,16,16", painel.Attribute("Margin")?.Value);
        // O Grid das páginas mora DENTRO do painel, sem endereço
        // próprio de célula (quem endereça é o Border).
        XElement grade = painel.Elements(Xaml + "Grid").Single();
        Assert.Null(grade.Attribute("Grid.Row"));
        Assert.Null(grade.Attribute("Grid.Column"));
        Assert.Contains("x:Key=\"PanelWarm\" Color=\"#10131A\"",
            TemaTexto());
    }

    [Fact]
    public void Casca_AuroraAbrangeOQuadroInteiroSemSubirAlfa()
    {
        // D6, degrau 3: a aurora passa a abranger o quadro inteiro
        // (ColumnSpan=2) MANTENDO centros e alfas — os recursos
        // Aurora* e seus alfas são a trava do T9 e não mudam aqui
        // (a guarda deles é a AuroraVidroTests, intacta).
        XElement aurora = Janela().Descendants(Xaml + "Grid")
            .Single(g => g.Elements(Xaml + "Border")
                .SelectMany(b => b.Descendants(Xaml + "GradientStop"))
                .Any(s => (s.Attribute("Color")?.Value ?? "")
                    .Contains("AuroraAzul")));
        Assert.Equal("2", aurora.Attribute("Grid.ColumnSpan")?.Value);
        Assert.Null(aurora.Attribute("Grid.Column"));
        string tema = TemaTexto();
        // D3b (Pesquisa C §4.6): alfas recalibrados para os medidos
        // nos mockups (.55/.30/.22) + 4ª mancha ciano .20 — a trava
        // "sem subir alfa" era da D6 sobre os valores do T9; a régua
        // nova aprovada os substitui (guarda detalhada: AuroraVidroTests).
        Assert.Contains("x:Key=\"AuroraAzul\">#8C0A84FF</Color>", tema);
        Assert.Contains("x:Key=\"AuroraRoxo\">#4DBF5AF2</Color>", tema);
        Assert.Contains("x:Key=\"AuroraVerde\">#3830D158</Color>", tema);
        Assert.Contains("x:Key=\"AuroraCiano\">#3364D2FF</Color>", tema);
    }

    [Fact]
    public void Casca_VidroDaLateralNaTintaDaReferenciaD3b()
    {
        // D6, degrau 2: GlassWarm desceu de alfa (alfa
        // 0xD9 → 0xB8). D3b (Pesquisa C §4.6): a tinta da referência
        // é a superfície a ~50% — GlassWarm a 0x80 (tinta S2 desde
        // a Onda 0 Direção A);
        // o espelho da Palette confere pela guarda genérica do
        // ThemeManagerTests (XAML = escuro).
        Assert.Contains(
            "x:Key=\"GlassWarm\" Color=\"#80161B24\"", TemaTexto());
        Assert.DoesNotContain("#D9161B24", TemaTexto());
        Assert.DoesNotContain("#B8161B24", TemaTexto());
    }

    /// <summary>Verdadeiro quando o botão CORRIGIR da lateral
    /// (BtnFixCpuSensors, no aviso de sensores da casca) usa o estilo
    /// de contorno OutlineButton e NÃO o primário: a decisão da
    /// Coordenação na revisão da PR #1233/#1234 — o primário azul da
    /// ação de elevar mora no herói da Visão geral (BtnDashElevate,
    /// mesmo handler); dois azuis simultâneos da mesma ação em
    /// NotElevated era o defeito. Predicado sobre o elemento nomeado,
    /// não sobre o arquivo inteiro (há PrimaryButton legítimos em
    /// outras páginas).</summary>
    private static bool CorrigirEhContorno(XDocument janela)
    {
        XElement botao = janela.Descendants(Xaml + "Button")
            .Single(e => e.Attribute(X + "Name")?.Value == "BtnFixCpuSensors");
        string estilo = botao.Attribute("Style")?.Value ?? "";
        return estilo.Contains("OutlineButton")
            && !estilo.Contains("PrimaryButton");
    }

    [Fact]
    public void Casca_CorrigirDaLateralEhContornoNaoPrimario()
    {
        Assert.True(CorrigirEhContorno(Janela()),
            "CORRIGIR da lateral (BtnFixCpuSensors) é OutlineButton: "
            + "o primário da elevação é o herói da Visão geral");
    }

    [Fact]
    public void Guarda_CorrigirReprovaPlantadoPrimario()
    {
        // Plantado da revisão da PR #1234 (achado MÉDIO 3): até aqui
        // o "CORRIGIR voltar a primário nasce vermelho" só existia na
        // emulação local daquela PR; agora é guarda commitada.
        string janela = JanelaTexto();
        Assert.True(CorrigirEhContorno(XDocument.Parse(janela)));
        string plantado = janela.Replace(
            "x:Name=\"BtnFixCpuSensors\" Style=\"{StaticResource OutlineButton}\"",
            "x:Name=\"BtnFixCpuSensors\" Style=\"{StaticResource PrimaryButton}\"");
        Assert.False(CorrigirEhContorno(XDocument.Parse(plantado)),
            "CORRIGIR de volta a PrimaryButton precisa reprovar");
    }

    [Fact]
    public void Casca_BuscaSuperiorEhRetanguloRaio10DaReferencia()
    {
        // D3c (ficha 1 §1): a busca do topo da referência Mac é um
        // retângulo de raio 10 com fundo de 13% — a pílula total
        // (RadiusPill) renderizava como elipse vazia gigante nos
        // prints do rodízio e esta guarda passa a vigiar o retângulo.
        XElement busca = Janela().Descendants(Xaml + "TextBox")
            .Single(e => e.Attribute(X + "Name")?.Value == "PageSearchBox");
        Assert.Contains("SearchBox", busca.Attribute("Style")?.Value ?? "");
        string estilo = BlocoDoEstilo(TemaTexto(), "x:Key=\"SearchBox\"");
        Assert.Contains("CornerRadius=\"{StaticResource RadiusInput}\"", estilo); // Frente 0: mesmo raio 10, agora pelo recurso RadiusInput (valor amarrado no DesignTokens/Frente0FundacaoTests) — forma mais forte que o literal
        Assert.DoesNotContain("RadiusPill", estilo);
    }
}
