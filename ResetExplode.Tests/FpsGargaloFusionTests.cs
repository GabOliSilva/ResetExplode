using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Fusão FPS estimado + Gargalo em "FPS e gargalo" (repaginação
/// aprovada por Gabriel em 2026-12-18,
/// files/design-elite/03-proposta-por-tela.md §12/§13): um destino só
/// no grupo Jogos, uma página só em sequência — primeiro a estimativa
/// (escolhe o jogo, resolução e gráficos), depois a medição ao vivo
/// com a barra de equilíbrio, as leituras e a análise de sessão.
/// Muda o endereço, não o dado: os nomes internos das duas áreas
/// (Game*, Bn*) e os tratadores ficam os mesmos.
/// </summary>
public sealed class FpsGargaloFusionTests
{
    [Fact]
    public void DestinoUnico_EstimativaEGargaloViraramUmaPaginaSo()
    {
        Assert.DoesNotContain("PageBottleneck", NavigationRules.Pages);
        Assert.Equal(21, NavigationRules.Pages.Length);
        var entrada = PageSearch.Catalog.Single(e => e.PageTag == "PageGames");
        Assert.Equal("FPS e gargalo", entrada.Title);
        Assert.Equal("NavGames", entrada.NavName);
        Assert.DoesNotContain(PageSearch.Catalog, e => e.PageTag == "PageBottleneck");
        Assert.DoesNotContain(PageSearch.Catalog, e => e.NavName == "NavBottleneck");
    }

    [Fact]
    public void Busca_NomesAntigosLevamAoDestinoUnico()
    {
        Assert.Contains(PageSearch.Filter("fps estimado"),
            e => e.PageTag == "PageGames");
        Assert.Contains(PageSearch.Filter("gargalo"),
            e => e.PageTag == "PageGames");
        Assert.Contains(PageSearch.Filter("limitador"),
            e => e.PageTag == "PageGames");
    }

    [Fact]
    public void AbrirPaginaUnica_CarregaEstimativa()
    {
        Assert.Equal(new[] { PageOpenAction.GamesFps },
            NavigationRules.OnOpen("PageGames"));
        Assert.Empty(NavigationRules.OnOpen("PageBottleneck"));
    }

    [Fact]
    public void Low_JogosContinuaEGargaloSegueFora()
    {
        Assert.Contains("PageGames", LowMode.Pages);
        Assert.Equal("Jogos", LowMode.SimpleName("PageGames"));
        Assert.DoesNotContain("PageBottleneck", LowMode.Pages);
        Assert.Null(LowMode.SimpleName("PageBottleneck"));
    }

    [Fact]
    public void Janela_UmDestinoSoComEstimativaAntesDaMedicao()
    {
        string raiz = GuardasContencaoTests.RaizPublica();
        string xaml = File.ReadAllText(Path.Combine(raiz, "MainWindow.xaml"));
        Assert.DoesNotContain("NavBottleneck", xaml);
        Assert.DoesNotContain("PageBottleneck", xaml);
        Assert.Contains("AutomationProperties.Name=\"FPS e gargalo\"", xaml);
        int pagina = xaml.IndexOf("x:Name=\"PageGames\"", StringComparison.Ordinal);
        int estimativa = xaml.IndexOf("x:Name=\"GameList\"", StringComparison.Ordinal);
        int medicao = xaml.IndexOf("x:Name=\"BnMeters\"", StringComparison.Ordinal);
        Assert.True(pagina >= 0 && estimativa > pagina && medicao > estimativa,
            "estimativa e medição moram na mesma página, estimativa primeiro");
        Assert.Contains("x:Name=\"GameSearch\"", xaml);
        Assert.Contains("x:Name=\"BtnBnSession\"", xaml);
        string codigo = File.ReadAllText(Path.Combine(raiz, "MainWindow.xaml.cs"));
        Assert.DoesNotContain("PageBottleneck", codigo);
        Assert.Contains("if (!PageGames.IsVisible && _bnSession == null) return;", codigo);
    }
}
