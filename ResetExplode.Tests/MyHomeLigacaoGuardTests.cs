using System.Text.RegularExpressions;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// MF-MYHOME-LIGACAO (achado A1 do estudo E1-06, prioridade 1 do
/// Gabriel em 2026-12-23 03:15): a pagina My Home existia completa
/// (nucleo puro, arte, pagina) mas NADA fora dela a referenciava —
/// sem item de navegacao, sem hospedagem na janela, sem alimentacao.
/// Estas guardas vigiam o encaixe I-1 da preparacao prep-my-home-b
/// (registros mecanicos da casca-04): destino no mapa puro, item
/// NavMyHome como 1o do grupo MEU PC, hospedagem PageMyHome na
/// janela, ShowPage, caso de abertura, vetor do Low, catalogo da
/// busca, partial de alimentacao com o contrato Apply/PartActivated
/// e o tick so com a pagina visivel. O glifo e o Lucide House
/// (decisao de Gabriel de 2026-12-21: icones Lucide oficiais) como
/// geometria vetorial — nunca o E80F da Visao geral repetido.
/// </summary>
public sealed class MyHomeLigacaoGuardTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static string Fonte(string arquivo) =>
        File.ReadAllText(Path.Combine(Raiz, arquivo));

    [Fact]
    public void MapaPuro_DestinoEAcaoDeAbertura()
    {
        string regras = Fonte("NavigationRules.cs");
        Assert.Contains("\"PageMyHome\"", regras);
        Assert.Contains("MyHome,", regras);
        Assert.Equal("MyHome",
            Assert.Single(NavigationRules.OnOpen("PageMyHome")).ToString());
        Assert.Contains("PageMyHome", NavigationRules.Pages);
    }

    [Fact]
    public void Janela_ItemDeNavegacaoPrimeiroDoMeuPc()
    {
        string janela = Fonte("MainWindow.xaml");
        Assert.Contains("x:Name=\"NavMyHome\"", janela);
        Assert.Contains("Tag=\"PageMyHome\"", janela);
        Assert.Contains("AutomationProperties.Name=\"My Home\"", janela);
        // 1o item do grupo MEU PC: NavMyHome antes de NavSystem,
        // dentro do painel GrpExplodeItems.
        int grupo = janela.IndexOf("GrpExplodeItems", StringComparison.Ordinal);
        int myHome = janela.IndexOf("NavMyHome", StringComparison.Ordinal);
        int sistema = janela.IndexOf("NavSystem", StringComparison.Ordinal);
        Assert.True(grupo >= 0 && myHome > grupo && myHome < sistema,
            "NavMyHome precisa ser o 1o item do grupo MEU PC");
        // Glifo Lucide House em geometria, sem repetir o E80F.
        string item = janela[myHome..sistema];
        Assert.Contains("LucideHouseGeometry", item);
        Assert.DoesNotContain("E80F", item);
    }

    [Fact]
    public void Janela_HospedaAPaginaComoDestino()
    {
        string janela = Fonte("MainWindow.xaml");
        Assert.Contains("<local:MyHomePage x:Name=\"PageMyHome\"", janela);
        Assert.Contains("Visibility=\"Collapsed\"", janela);
    }

    [Fact]
    public void Tema_LadrilhoDoDestinoExiste()
    {
        string tema = Fonte("Theme.xaml");
        Assert.Contains("x:Key=\"NavTileMyHome\"", tema);
        Assert.Contains("x:Key=\"LucideHouseGeometry\"", tema);
    }

    [Fact]
    public void Casca_ShowPageCasoDeAberturaELow()
    {
        string casca = Fonte("MainWindow.xaml.cs");
        // ShowPage: a pagina entra no vetor de destinos.
        int show = casca.IndexOf("private void ShowPage", StringComparison.Ordinal);
        Assert.True(show >= 0);
        Assert.Contains("PageMyHome", casca[show..]);
        // Nav_Checked: a abertura chama a alimentacao.
        Assert.Contains("case PageOpenAction.MyHome: RefreshMyHome(); break;", casca);
        // ApplyLowMode: o item entra no vetor (fora do Low, some com
        // os demais destinos avancados).
        Assert.Contains("NavMyHome", casca);
    }

    [Fact]
    public void Alimentacao_ContratoDaPaginaEBateriaContida()
    {
        string mh = Fonte("MainWindow.MyHome.cs");
        Assert.Contains("private void RefreshMyHome()", mh);
        Assert.Contains("MyHomePagePresentation.Build(", mh);
        Assert.Contains("PageMyHome.Apply(", mh);
        Assert.Contains("PartActivated", mh);
        // A bateria e WMI sob demanda com cache: nunca no tick puro.
        Assert.Contains("BatteryInfo.Snapshot", mh);
        Assert.Contains("if (_closed) return;", mh);
    }

    [Fact]
    public void Tick_SoAlimentaComAPaginaVisivel()
    {
        string casca = Fonte("MainWindow.xaml.cs");
        Assert.Contains("if (PageMyHome.IsVisible) RefreshMyHome();", casca);
    }

    [Fact]
    public void Busca_CatalogoIncluiODestino()
    {
        var entrada = PageSearch.Catalog.Single(e => e.PageTag == "PageMyHome");
        Assert.Equal("My Home", entrada.Title);
        Assert.Equal("NavMyHome", entrada.NavName);
        Assert.Equal("NavTileMyHome", entrada.TileStyleKey);
        Assert.Equal("Meu PC", entrada.GroupLabel);
        Assert.True(entrada.IsLucide);
        Assert.Equal("", entrada.Glyph);
    }

    [Fact]
    public void Pagina_ComentarioNaoDizMaisForaDaNavegacao()
    {
        string xaml = Fonte("MyHomePage.xaml");
        Assert.DoesNotContain("NÃO está na navegação", xaml);
        string codigo = Fonte("MyHomePage.xaml.cs");
        Assert.DoesNotContain("fora desta fatia", codigo);
    }
}
