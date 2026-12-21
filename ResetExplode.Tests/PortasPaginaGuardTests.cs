using System.Globalization;
using System.Xml.Linq;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Frente S12 da Onda Excelência Visual (ficha-portas remedida contra
/// a main 47d3fbc em especificacao-s12-portas.md): a página Portas e
/// dispositivos seriais fecha 19 itens — respiro/teto da casa e gaps
/// de 24, CardTitle nos 5 títulos, botões sem overrides locais,
/// SquareCheckBox nos dois gestos de marcar, respiro 13 das linhas,
/// nome do fantasma em SemiBold, Mono nos detalhes técnicos, Advice
/// em 13 com MaxWidth 720, título do vazio em 15, rodapés em 12,
/// pílulas de estado com tom puro (dispositivos e incluídos, com
/// recolhimento no State vazio), ladrilho 36 do dispositivo e o
/// estado vazio de pacotes desenhado.
/// Guardas ancoradas por elemento nomeado e por fatia PageMakerPorts:
/// compilam contra a main e falham por asserção sem a frente (a
/// função pura e o conversor nascem na branch de prova, no padrão
/// aceito da S5/S11 — os casos do tom nascem verdes; o vermelho da
/// prova é das guardas de XAML).
/// Fora da frente, nomeado na especificação: débitos globais
/// (#05/#07/#08/#10/#15-P8/#20/#24/#33), #31 (Label global), #32
/// (negrito no resumo exige Runs), #36 (pílula Em uso exige
/// desfundir InUse de Detail — microfrente própria) e #43-parte
/// USB/incluídos (exige máquina de estados nova).
/// </summary>
public sealed class PortasPaginaGuardTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2006/xaml";

    private static XDocument Janela() =>
        XDocument.Load(Path.Combine(Raiz, "MainWindow.xaml"));

    private static XElement Pagina() =>
        Janela().Descendants(Xaml + "ScrollViewer")
            .Single(e => e.Attribute(X + "Name")?.Value == "PageMakerPorts");

    private static XElement PorNome(XContainer raiz, string nome) =>
        raiz.Descendants()
            .Single(e => e.Attribute(X + "Name")?.Value == nome);

    private static string TextoPagina() => Pagina().ToString();

    // ---------- respiro, teto e gaps (#01/#02/#03) ----------

    [Fact]
    public void Pagina_RespiroTetoDaCasaEGapsDe24()
    {
        var pilha = Pagina().Elements(Xaml + "StackPanel").Single();
        Assert.Equal("32,24,32,40", (string?)pilha.Attribute("Margin"));
        Assert.Equal("1280", (string?)pilha.Attribute("MaxWidth"));
        Assert.Equal("Center", (string?)pilha.Attribute("HorizontalAlignment"));
        var cartoes = Pagina().Descendants(Xaml + "Border")
            .Where(b => ((string?)b.Attribute("Style") ?? "")
                .Contains("GlassCard", StringComparison.Ordinal)).ToList();
        Assert.Equal(5, cartoes.Count);
        foreach (var cartao in cartoes.Take(4))
            Assert.Equal("0,0,0,24", (string?)cartao.Attribute("Margin"));
    }

    // ---------- títulos de cartão (#09/#11) ----------

    [Fact]
    public void TitulosDosCincoCartoes_CardTitle()
    {
        var titulos = Pagina().Descendants(Xaml + "TextBlock")
            .Where(b => ((string?)b.Attribute("Style") ?? "")
                .Contains("CardTitle", StringComparison.Ordinal))
            .Select(b => (string?)b.Attribute("Text")).ToList();
        Assert.Equal(5, titulos.Count);
        foreach (string esperado in new[]
        {
            "Registros de dispositivos e números COM",
            "Placas e conversores conectados",
            "Drivers oficiais dentro do app",
            "Versões guardadas de cada chip",
            "IDE e porta ocupada",
        })
            Assert.Contains(esperado, titulos);
    }

    // ---------- botões sem overrides locais (#19/#21/#22) ----------

    [Fact]
    public void BotoesDaPagina_SemPaddingNemFontSizeLocais()
    {
        var botoes = Pagina().Descendants(Xaml + "Button").ToList();
        Assert.True(botoes.Count >= 10, "botões da página localizados");
        foreach (var botao in botoes)
        {
            Assert.Null(botao.Attribute("Padding"));
            Assert.Null(botao.Attribute("FontSize"));
        }
    }

    // ---------- caixas de marcar (#25/#26) ----------

    [Fact]
    public void GestosDeMarcar_SquareCheckBox()
    {
        var daLista = Pagina().Descendants(Xaml + "CheckBox")
            .Single(c => ((string?)c.Attribute("IsChecked") ?? "")
                .Contains("Selected", StringComparison.Ordinal));
        Assert.Contains("SquareCheckBox",
            (string?)daLista.Attribute("Style"), StringComparison.Ordinal);
        Assert.Contains("Selecionar dispositivo ausente",
            (string?)daLista.Attribute("AutomationProperties.Name"),
            StringComparison.Ordinal);
        var mostrarTodos = PorNome(Pagina(), "UsbShowAll");
        Assert.Contains("SquareCheckBox",
            (string?)mostrarTodos.Attribute("Style"), StringComparison.Ordinal);
    }

    // ---------- linhas: respiro, nome e mono (#27/#28/#29/#38) ----------

    [Fact]
    public void Linhas_Respiro13NomeSemiBoldEDetalhesMono()
    {
        string texto = TextoPagina();
        Assert.DoesNotContain("Padding=\"0,7\"", texto, StringComparison.Ordinal);
        Assert.DoesNotContain("Padding=\"0,8\"", texto, StringComparison.Ordinal);
        Assert.DoesNotContain("Padding=\"0,10\"", texto, StringComparison.Ordinal);
        int respiros = texto.Split(new[] { "Padding=\"0,13\"" },
            StringSplitOptions.None).Length - 1;
        Assert.True(respiros >= 4, "os quatro templates de linha respiram em 13");
        var nomes = Pagina().Descendants(Xaml + "TextBlock")
            .Where(b => (string?)b.Attribute("Text") == "{Binding Name}").ToList();
        Assert.True(nomes.Count >= 2, "nomes das linhas de fantasma e de dispositivo");
        foreach (var nome in nomes)
            Assert.Equal("SemiBold", (string?)nome.Attribute("FontWeight"));
        var detalhes = Pagina().Descendants(Xaml + "TextBlock")
            .Where(b => (string?)b.Attribute("Text") == "{Binding Detail}").ToList();
        Assert.True(detalhes.Count >= 4, "detalhes técnicos das quatro listas");
        foreach (var detalhe in detalhes)
            Assert.Contains("Mono",
                (string?)detalhe.Attribute("FontFamily"), StringComparison.Ordinal);
        // O trecho "Driver:" da linha do dispositivo também é técnico.
        var driver = Pagina().Descendants(Xaml + "TextBlock")
            .Single(b => b.Descendants().Any(r =>
                ((string?)r.Attribute("Text") ?? "")
                    .Contains("Driver:", StringComparison.Ordinal)));
        Assert.Contains("Mono",
            (string?)driver.Attribute("FontFamily"), StringComparison.Ordinal);
    }

    // ---------- Advice, vazio e rodapés (#40/#42/#44) ----------

    [Fact]
    public void Advice_Degrau13ComTeto720()
    {
        var advice = PorNome(Pagina(), "MakerAdviceText");
        Assert.Equal("{Binding Advice}", (string?)advice.Attribute("Text"));
        Assert.Equal("13", (string?)advice.Attribute("FontSize"));
        Assert.Equal("720", (string?)advice.Attribute("MaxWidth"));
    }

    [Fact]
    public void TituloDoVazio_15SemiBold()
    {
        var titulo = Pagina().Descendants(Xaml + "TextBlock")
            .Single(b => (string?)b.Attribute("Text") ==
                "Nenhuma placa ou conversor serial conectado");
        Assert.Equal("15", (string?)titulo.Attribute("FontSize"));
        Assert.Equal("SemiBold", (string?)titulo.Attribute("FontWeight"));
    }

    [Fact]
    public void Rodapes_Degrau12NaCorDeApoio()
    {
        foreach (string nome in new[]
            { "MakerPortsDevicesFootNote", "MakerPortsIdeFootNote" })
        {
            var nota = PorNome(Pagina(), nome);
            Assert.Equal("12", (string?)nota.Attribute("FontSize"));
            Assert.Contains("Faint",
                (string?)nota.Attribute("Foreground"), StringComparison.Ordinal);
        }
    }


    // ---------- helpers das pílulas (rodada 2, veto Fiscal 1001) ----------

    private static List<XElement> Pilulas(XContainer raiz) =>
        raiz.Descendants(Xaml + "Border")
            .Where(b => b.Element(Xaml + "Border.Style")
                ?.Element(Xaml + "Style")?.Attribute("BasedOn")?.Value
                == "{StaticResource StatePill}")
            .ToList();

    private static Dictionary<string, string> GatilhosDeFundo(XElement pilula)
    {
        var estilo = pilula.Element(Xaml + "Border.Style")!.Element(Xaml + "Style")!;
        return MapaDeGatilhos(estilo, "Background");
    }

    // Mapa tom->valor do Setter da propriedade dada, lido do MESMO
    // DataTrigger (rodada 3, veto 1001: pareamento valor->tinta, nao
    // presenca solta — trocar Error<->Ok em qualquer camada da
    // pilula nasce vermelho).
    private static Dictionary<string, string> MapaDeGatilhos(
        XElement estilo, string propriedade)
    {
        var mapa = new Dictionary<string, string>();
        foreach (var gatilho in estilo.Element(Xaml + "Style.Triggers")!
                     .Elements(Xaml + "DataTrigger"))
        {
            string? ligacao = gatilho.Attribute("Binding")?.Value;
            if (ligacao is null ||
                !ligacao.Contains("PortsStateTone", StringComparison.Ordinal))
                continue;
            string tom = gatilho.Attribute("Value")?.Value ?? "";
            mapa[tom] = gatilho.Elements(Xaml + "Setter")
                .Single(s => s.Attribute("Property")?.Value == propriedade)
                .Attribute("Value")?.Value ?? "";
        }
        return mapa;
    }

    private static void AssertPilulaCompleta(XElement pilula)
    {
        // Fundo por tom, amarrado valor->pincel (veto 1001 D2: trocar
        // Ok<->Error nasce vermelho aqui).
        var fundo = GatilhosDeFundo(pilula);
        Assert.Equal("{DynamicResource PillErrorSoft}", fundo["Error"]);
        Assert.Equal("{DynamicResource PillOkSoft}", fundo["Ok"]);
        // Ponto StatePillDot com a tinta PAREADA por tom (veto 1001
        // D1 + rodada 3: mapa tom->Background do proprio gatilho).
        var ponto = pilula.Descendants(Xaml + "Border")
            .Single(b => b.Element(Xaml + "Border.Style")
                ?.Element(Xaml + "Style")?.Attribute("BasedOn")?.Value
                == "{StaticResource StatePillDot}");
        var estiloPonto = ponto.Element(Xaml + "Border.Style")!
            .Element(Xaml + "Style")!;
        var tintaPonto = MapaDeGatilhos(estiloPonto, "Background");
        Assert.Equal("{DynamicResource DangerText}", tintaPonto["Error"]);
        Assert.Equal("{DynamicResource Success}", tintaPonto["Ok"]);
        // Texto no StatePillText COM o Foreground PAREADO por tom
        // (rework Auditor 13 + rodada 3 do 1001: mapa tom->Foreground
        // e o Setter padrao neutro fora dos gatilhos).
        var texto = pilula.Descendants(Xaml + "TextBlock")
            .Single(b => (string?)b.Attribute("Text") == "{Binding State}");
        var estiloTexto = texto.Element(Xaml + "TextBlock.Style")
            ?.Element(Xaml + "Style");
        Assert.NotNull(estiloTexto);
        Assert.Equal("{StaticResource StatePillText}",
            estiloTexto!.Attribute("BasedOn")?.Value);
        string padrao = estiloTexto.Elements(Xaml + "Setter")
            .Single(s => s.Attribute("Property")?.Value == "Foreground")
            .Attribute("Value")?.Value ?? "";
        Assert.Equal("{DynamicResource PillNeutralText}", padrao);
        var tintaTexto = MapaDeGatilhos(estiloTexto, "Foreground");
        Assert.Equal("{DynamicResource DangerText}", tintaTexto["Error"]);
        Assert.Equal("{DynamicResource SuccessText}", tintaTexto["Ok"]);
    }

    // ---------- pílulas de estado (#34/#35) ----------

    [Fact]
    public void Pilulas_TomPuroPontoETextoDaCasa()
    {
        string texto = TextoPagina();
        Assert.Contains("Converter={StaticResource PortsStateTone}",
            texto, StringComparison.Ordinal);
        Assert.Contains("{Binding State}", texto, StringComparison.Ordinal);
        // As pílulas neutras antigas (fundo sólido + fonte 14 solta)
        // e as reservas fixas de título somem.
        Assert.DoesNotContain("Text=\"{Binding State}\" FontSize=\"14\"",
            texto, StringComparison.Ordinal);
        Assert.DoesNotContain("0,0,110,0", texto, StringComparison.Ordinal);
        Assert.DoesNotContain("0,0,100,0", texto, StringComparison.Ordinal);
        // Por bloco (rodada 2): exatamente 2 pílulas, cada uma
        // completa — fundo, ponto e texto amarrados ao tom.
        var pilulas = Pilulas(Pagina());
        Assert.Equal(2, pilulas.Count);
        foreach (var pilula in pilulas)
            AssertPilulaCompleta(pilula);
    }

    [Fact]
    public void PilulaDosIncluidos_RecolheComStateVazio()
    {
        // Ancorado NO BLOCO da pílula dos incluídos (rodada 2, veto
        // 1001 D3): o gatilho é sobre o próprio State, com Setter de
        // Visibility = Collapsed — Hidden ou presença solta na
        // página nasce vermelho.
        var incluidos = PorNome(Pagina(), "MakerBundled");
        var pilula = Pilulas(incluidos).Single();
        var estilo = pilula.Element(Xaml + "Border.Style")!.Element(Xaml + "Style")!;
        var gatilho = estilo.Element(Xaml + "Style.Triggers")!
            .Elements(Xaml + "DataTrigger")
            .Single(g => g.Attribute("Value")?.Value == "" &&
                (g.Attribute("Binding")?.Value ?? "")
                    .Contains("State", StringComparison.Ordinal) &&
                !(g.Attribute("Binding")?.Value ?? "")
                    .Contains("Converter", StringComparison.Ordinal));
        var setter = gatilho.Elements(Xaml + "Setter")
            .Single(s => s.Attribute("Property")?.Value == "Visibility");
        Assert.Equal("Collapsed", setter.Attribute("Value")?.Value);
    }

    [Fact]
    public void ConversorDaPilula_RegistradoNosRecursosDaJanela()
    {
        var janela = Janela();
        var recursos = janela.Root!.Descendants(Xaml + "Window.Resources").Single();
        var conversor = recursos.Descendants()
            .Single(e => e.Name.LocalName == "PortsStateToneConverter");
        Assert.Equal("PortsStateTone", (string?)conversor.Attribute(X + "Key"));
    }

    [Theory]
    [InlineData("FUNCIONANDO", MakerStateTone.Ok)]
    [InlineData("COM PROBLEMA", MakerStateTone.Error)]
    [InlineData("JÁ INSTALADO", MakerStateTone.Ok)]
    [InlineData("qualquer outro", MakerStateTone.Neutral)]
    [InlineData(null, MakerStateTone.Neutral)]
    [InlineData("", MakerStateTone.Neutral)]
    public void PortsStateTone_MapaFechadoDosValoresReais(
        string? state, MakerStateTone expected) =>
        Assert.Equal(expected, MakerPresentation.PortsStateTone(state));

    [Fact]
    public void PortsStateTone_NomeEConversor()
    {
        Assert.Equal("Error", MakerPresentation.ToneName(MakerStateTone.Error));
        var conversor = new PortsStateToneConverter();
        Assert.Equal("Ok", conversor.Convert(
            "FUNCIONANDO", typeof(string), null!, CultureInfo.InvariantCulture));
        Assert.Equal("Neutral", conversor.Convert(
            null!, typeof(string), null!, CultureInfo.InvariantCulture));
    }

    // ---------- ladrilho do dispositivo (#37) ----------

    [Fact]
    public void Dispositivo_Ladrilho36ComOGlifoDaPagina()
    {
        var lista = PorNome(Pagina(), "MakerDevices");
        var ladrilho = lista.Descendants(Xaml + "Border")
            .First(b => ((string?)b.Attribute("Style") ?? "")
                .Contains("NavTilePorts", StringComparison.Ordinal));
        Assert.Equal("36", (string?)ladrilho.Attribute("Width"));
        Assert.Equal("36", (string?)ladrilho.Attribute("Height"));
        Assert.Equal("10", (string?)ladrilho.Attribute("CornerRadius"));
        Assert.Contains(ladrilho.Descendants(Xaml + "TextBlock"),
            b => (string?)b.Attribute("Text") == "\uE88E");
    }

    // ---------- vazio de pacotes desenhado (#43 parcial) ----------

    [Fact]
    public void VazioDePacotes_DesenhadoNasceRecolhido()
    {
        var vazio = PorNome(Pagina(), "MakerNoPackages");
        Assert.Equal("Collapsed", (string?)vazio.Attribute("Visibility"));
        string texto = vazio.ToString();
        Assert.Contains("NavTilePorts", texto, StringComparison.Ordinal);
        Assert.Contains(
            "Nenhum driver de chip serial instalado além dos do próprio Windows.",
            texto, StringComparison.Ordinal);
        // Pinos de forma (rodada 2, veto 1001 D4): ladrilho 44x44 e
        // título em 15 SemiBold — encolher qualquer um nasce vermelho.
        var ladrilho = vazio.Descendants(Xaml + "Border")
            .Single(b => ((string?)b.Attribute("Style") ?? "")
                .Contains("NavTilePorts", StringComparison.Ordinal));
        Assert.Equal("44", (string?)ladrilho.Attribute("Width"));
        Assert.Equal("44", (string?)ladrilho.Attribute("Height"));
        var titulo = vazio.Descendants(Xaml + "TextBlock")
            .Single(b => (string?)b.Attribute("Text") ==
                "Nenhum driver de chip serial instalado além dos do próprio Windows.");
        Assert.Equal("15", (string?)titulo.Attribute("FontSize"));
        Assert.Equal("SemiBold", (string?)titulo.Attribute("FontWeight"));
        // Texto secundario do vazio tambem e forma (rodada 3, 1001 D4).
        Assert.Contains(
            "Instale um driver incluído acima ou conecte uma placa.",
            texto, StringComparison.Ordinal);
    }

}
