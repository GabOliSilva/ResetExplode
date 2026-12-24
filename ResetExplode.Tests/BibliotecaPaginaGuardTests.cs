using System.Xml.Linq;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Frente S9 (fila D4, ficha-biblioteca remedida em
/// especificacao-s9-biblioteca.md): a PageLauncher recebe a pele Mac
/// que a fundação já deu às irmãs S1–S8 — lista de jogos em cartão
/// com hairlines, estado vazio desenhado em altura cheia com 1
/// primário, detalhe com 1 primário só (o da Steam rebaixa para
/// secundário), JOGAR na régua do primário, botões em caixa mista,
/// segmentados em trilho único e hierarquia 14/13/12 no detalhe.
/// Guardas ancoradas no elemento nomeado (molde do Fiscal 1001 nas
/// S4–S8). Apresentação pura: nenhum handler, nome de elemento ou
/// regra muda — os handlers citados são os mesmos de antes.
/// BLOQUEIO RESPEITADO: o item 13 (cor do monograma por hash —
/// capas × monogramas) é decisão pendente de Gabriel; a última
/// guarda vigia a fronteira (nenhum caminho de capa entra).
/// </summary>
public sealed class BibliotecaPaginaGuardTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2006/xaml";

    private static XElement Pagina()
    {
        var janela = XDocument.Load(Path.Combine(Raiz, "MainWindow.xaml"));
        return janela.Descendants(Xaml + "Grid")
            .Single(e => e.Attribute(X + "Name")?.Value == "PageLauncher");
    }

    private static XElement PorNome(XElement raiz, string nome) =>
        raiz.Descendants().Single(e => e.Attribute(X + "Name")?.Value == nome);

    private static string Estilo(XElement e) => e.Attribute("Style")?.Value ?? "";

    private static string Fonte(string rel) =>
        File.ReadAllText(Path.Combine(Raiz, rel)).Replace("\r\n", "\n");

    [Fact]
    public void Lista_EmCartaoComHairlines_LinhaComHierarquia()
    {
        var pagina = Pagina();
        var cartao = PorNome(pagina, "LGameListCard");
        Assert.Equal("Border", cartao.Name.LocalName);
        Assert.Equal("{StaticResource GlassCard}", Estilo(cartao));
        Assert.Equal("2", cartao.Attribute("Grid.Row")?.Value);
        // A lista mora dentro do cartão, com a fiação intacta.
        var lista = PorNome(cartao, "LGameList");
        Assert.Equal("LGameList_Changed", lista.Attribute("SelectionChanged")?.Value);
        Assert.Equal("{StaticResource ListNavItem}", lista.Attribute("ItemContainerStyle")?.Value);

        var modelo = lista.Descendants(Xaml + "DataTemplate").Single();
        // Nome em SemiBold; subtítulo (loja) em 12 + Faint, sem o
        // Opacity 0,6 que achatava a linha (ficha #15).
        var nome = modelo.Descendants(Xaml + "TextBlock")
            .Single(t => t.Attribute("Text")?.Value == "{Binding Name}");
        Assert.Equal("SemiBold", nome.Attribute("FontWeight")?.Value);
        var sub = modelo.Descendants(Xaml + "TextBlock")
            .Single(t => t.Attribute("Text")?.Value == "{Binding Subtitle}");
        Assert.Equal("12", sub.Attribute("FontSize")?.Value);
        Assert.Equal("{DynamicResource Faint}", sub.Attribute("Foreground")?.Value);
        Assert.Null(sub.Attribute("Opacity"));
        // Hairline ao pé da linha, da coluna do texto ao fim (#11).
        var linha = modelo.Descendants(Xaml + "Border")
            .Single(b => b.Attribute("Height")?.Value == "1");
        Assert.Equal("{DynamicResource GlassLine}", linha.Attribute("Background")?.Value);
        Assert.Equal("2", linha.Attribute("Grid.ColumnSpan")?.Value);
    }

    [Fact]
    public void Vazio_DesenhadoEmAlturaCheia_ComUmPrimario()
    {
        var pagina = Pagina();
        var vazio = PorNome(pagina, "LDetailEmpty");
        Assert.Equal("32", vazio.Attribute("Padding")?.Value);
        Assert.Equal("Stretch", vazio.Attribute("VerticalAlignment")?.Value);
        var titulo = vazio.Descendants(Xaml + "TextBlock")
            .Single(t => t.Attribute("Text")?.Value == "Nenhum jogo selecionado");
        Assert.Equal("30", titulo.Attribute("FontSize")?.Value);
        Assert.Equal("Bold", titulo.Attribute("FontWeight")?.Value);
        // 1 primário no vazio, reusando o handler que já existia.
        var primarios = vazio.Descendants(Xaml + "Button")
            .Where(b => Estilo(b) == "{StaticResource PrimaryButton}").ToList();
        var unico = Assert.Single(primarios);
        Assert.Equal("+ Adicionar .exe", unico.Attribute("Content")?.Value);
        Assert.Equal("BtnAddExe_Click", unico.Attribute("Click")?.Value);
    }

    [Fact]
    public void Detalhe_UmPrimarioSo_JogarNaReguaDaCasa()
    {
        var pagina = Pagina();
        var detalhe = PorNome(pagina, "LDetail");
        var primarios = detalhe.Descendants(Xaml + "Button")
            .Where(b => Estilo(b) == "{StaticResource PrimaryButton}").ToList();
        var jogar = Assert.Single(primarios);
        Assert.Equal("BtnPlay", jogar.Attribute(X + "Name")?.Value);
        // Sem Padding/FontSize locais: vale a régua do estilo
        // (16,8 / 13,5 / 550 da fundação) — ficha #25.
        Assert.Null(jogar.Attribute("Padding"));
        Assert.Null(jogar.Attribute("FontSize"));
        Assert.Equal("BtnPlay_Click", jogar.Attribute("Click")?.Value);
        // O da Steam rebaixa para secundário (ficha #24).
        var steam = PorNome(pagina, "BtnSteamApply");
        Assert.Equal("{StaticResource OutlineButton}", Estilo(steam));
        Assert.Equal("Aplicar nas opções da Steam", steam.Attribute("Content")?.Value);
        Assert.Equal("BtnSteamApply_Click", steam.Attribute("Click")?.Value);
    }

    [Fact]
    public void Botoes_CaixaMista_SemGritoNaPagina()
    {
        var pagina = Pagina();
        Assert.Equal("Atualizar lista", PorNome(pagina, "BtnScanGames").Attribute("Content")?.Value);
        Assert.Equal("+ Adicionar programa", PorNome(pagina, "BtnAddHelper").Attribute("Content")?.Value);
        var conteudos = pagina.Descendants(Xaml + "Button")
            .Select(b => b.Attribute("Content")?.Value).ToList();
        Assert.Contains("Escolher o .exe", conteudos);
        Assert.Contains("Perfil para mais FPS", conteudos);
        Assert.Contains("Remover", conteudos);
        // Nenhum rótulo gritado resta na página; o JOGAR é a exceção
        // nomeada: quem escreve o rótulo dele em tempo de execução é
        // o código (SetActionState/PlayName), fora desta fatia.
        string[] gritados =
        {
            "ATUALIZAR LISTA", "+ ADICIONAR .EXE", "ESCOLHER O .EXE",
            "PERFIL PARA MAIS FPS", "APLICAR NAS OPÇÕES DA STEAM",
            "REMOVER", "+ ADICIONAR PROGRAMA",
        };
        Assert.All(gritados, g => Assert.DoesNotContain(g, conteudos));
        // O nome acessível do Remover acompanha a caixa do rótulo.
        var remover = pagina.Descendants(Xaml + "Button")
            .Single(b => b.Attribute("Content")?.Value == "Remover");
        Assert.Equal("{Binding Display, StringFormat=Remover {0}}",
            remover.Attribute("AutomationProperties.Name")?.Value);
    }

    [Theory]
    [InlineData("LPriorityPanel", "LPriority", "normal|above|high", "normal")]
    [InlineData("LModePanel", "LMode", "default|full|borderless|window", "default")]
    [InlineData("LResPanel", "LRes", "default|1280x720|1920x1080|2560x1440|3840x2160", "default")]
    [InlineData("LHzPanel", "LHz", "0|60|120|144|165|240", "0")]
    [InlineData("LStylePanel", "LStyle", "source|unity|unreal", "source")]
    public void Segmentados_EmTrilhoUnico_IdentidadeGuardada(
        string painel, string grupo, string tags, string marcada)
    {
        var pagina = Pagina();
        var pilha = PorNome(pagina, painel);
        Assert.Equal("WrapPanel", pilha.Name.LocalName); // Rodízio 2026-12-23 (defeito 1): hospedeiro quebrável
        Assert.Equal("Horizontal", pilha.Attribute("Orientation")?.Value);
        // O painel mora num trilho único SegTrack (ficha #31).
        var trilho = pilha.Parent!;
        Assert.Equal("Border", trilho.Name.LocalName);
        Assert.Equal("{StaticResource SegTrack}", Estilo(trilho));
        var opcoes = pilha.Elements(Xaml + "RadioButton").ToList();
        Assert.Equal(tags.Split('|').Length, opcoes.Count);
        Assert.All(opcoes, o =>
        {
            Assert.Equal("{StaticResource SegItem}", Estilo(o));
            Assert.Equal(grupo, o.Attribute("GroupName")?.Value);
            Assert.Equal("LProfile_Changed", o.Attribute("Checked")?.Value);
        });
        Assert.Equal(tags.Split('|'), opcoes.Select(o => o.Attribute("Tag")?.Value).ToArray());
        var marcadaEl = Assert.Single(opcoes, o => o.Attribute("IsChecked")?.Value == "True");
        Assert.Equal(marcada, marcadaEl.Attribute("Tag")?.Value);
    }

    [Fact]
    public void Detalhe_Hierarquia14_13_12()
    {
        var pagina = Pagina();
        foreach (string rotulo in new[]
                 {
                     "Prioridade do processo", "Modo de janela", "Resolução",
                     "Taxa de atualização (Hz)", "Tipo de argumento (depende do jogo)", "Extras",
                 })
        {
            var campo = pagina.Descendants(Xaml + "TextBlock")
                .Single(t => t.Attribute("Text")?.Value == rotulo);
            Assert.Equal("13", campo.Attribute("FontSize")?.Value);
        }
        Assert.Equal("13", PorNome(pagina, "LPerfNote").Attribute("FontSize")?.Value);
        Assert.Equal("13", PorNome(pagina, "LAuxDesc").Attribute("FontSize")?.Value);
        Assert.Equal("13", PorNome(pagina, "LSteamNow").Attribute("FontSize")?.Value);
        Assert.Equal("12", PorNome(pagina, "LExeText").Attribute("FontSize")?.Value);
        Assert.Equal("12", PorNome(pagina, "LGfxNote").Attribute("FontSize")?.Value);
    }

    [Fact]
    public void Bloqueio13_MonogramaSegueSemCapa()
    {
        // Decisão capas × monogramas pendente de Gabriel: nenhum
        // caminho de capa entra nesta frente e o monograma segue
        // ligado às propriedades de sempre.
        string pres = Fonte("LauncherPresentation.cs");
        Assert.DoesNotContain("Cover", pres);
        var pagina = Pagina();
        var modelo = PorNome(pagina, "LGameList").Descendants(Xaml + "DataTemplate").Single();
        var ladrilho = modelo.Descendants(Xaml + "Border")
            .First(b => b.Attribute("Background")?.Value == "{Binding MonogramBrush}");
        Assert.Equal("40", ladrilho.Attribute("Width")?.Value);
        Assert.Equal("10", ladrilho.Attribute("CornerRadius")?.Value);
    }
}
