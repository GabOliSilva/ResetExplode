using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Fusão Sistema + Meu notebook em "Minha máquina" (repaginação
/// aprovada por Gabriel em 2026-12-18, files/design-elite/
/// 03-proposta-por-tela.md §02/§07): um destino só, com a ficha da
/// máquina (modelo, limites, capacidades, USB) e, abaixo, os detalhes
/// do sistema (categorias) — muda o endereço, não o dado. O destino
/// existe em qualquer formato de máquina; quem muda com o formato é
/// o conteúdo da ficha, nunca o endereço (a regra antiga, que
/// escondia o destino "Meu notebook" na mesa, fica superada pela
/// fusão: numa mesa, "Minha máquina" mostra o gabinete).
/// </summary>
public sealed class MinhaMaquinaFusionTests
{
    [Fact]
    public void DestinoUnico_SistemaENotebookViraramMinhaMaquina()
    {
        Assert.DoesNotContain("PageNotebook", NavigationRules.Pages);
        var entrada = PageSearch.Catalog.Single(e => e.PageTag == "PageSystem");
        Assert.Equal("Minha máquina", entrada.Title);
        Assert.Equal("NavSystem", entrada.NavName);
        Assert.DoesNotContain(PageSearch.Catalog, e => e.PageTag == "PageNotebook");
        Assert.DoesNotContain(PageSearch.Catalog, e => e.NavName == "NavNotebook");
    }

    [Fact]
    public void Busca_NomesAntigosLevamAoDestinoUnico()
    {
        Assert.Contains(PageSearch.Filter("sistema"),
            e => e.PageTag == "PageSystem");
        Assert.Contains(PageSearch.Filter("notebook"),
            e => e.PageTag == "PageSystem");
        Assert.Contains(PageSearch.Filter("minha maquina"),
            e => e.PageTag == "PageSystem");
        Assert.Contains(PageSearch.Filter("usb-c"),
            e => e.PageTag == "PageSystem");
    }

    [Theory]
    [InlineData(NotebookKind.Desktop)]
    [InlineData(NotebookKind.Notebook)]
    [InlineData(NotebookKind.Unknown)]
    public void Busca_DestinoUnicoApareceEmQualquerFormato(NotebookKind kind) =>
        Assert.Equal(PageSearch.Catalog.Count,
            PageSearch.VisibleEntries(kind).Count);

    [Fact]
    public void Busca_SemLeituraDeFormato_MantemCatalogoInteiro() =>
        Assert.Equal(PageSearch.Catalog.Count,
            PageSearch.VisibleEntries(null).Count);

    [Fact]
    public void AbrirMinhaMaquina_CarregaAFicha()
    {
        Assert.Equal(new[] { PageOpenAction.Notebook },
            NavigationRules.OnOpen("PageSystem"));
        Assert.Empty(NavigationRules.OnOpen("PageNotebook"));
    }

    [Fact]
    public void Low_SemPaginaNotebookSeparada()
    {
        Assert.DoesNotContain("PageNotebook", LowMode.Pages);
        Assert.Null(LowMode.SimpleName("PageNotebook"));
        Assert.True(LowMode.IsPageVisible("PageSystem"));
    }

    [Fact]
    public void Janela_UmDestinoSoComFichaEDetalhesNaMesmaPagina()
    {
        string raiz = GuardasContencaoTests.RaizPublica();
        string xaml = File.ReadAllText(Path.Combine(raiz, "MainWindow.xaml"));
        Assert.DoesNotContain("NavNotebook", xaml);
        Assert.DoesNotContain("PageNotebook", xaml);
        Assert.Contains("AutomationProperties.Name=\"Minha máquina\"", xaml);
        int pagina = xaml.IndexOf("x:Name=\"PageSystem\"", StringComparison.Ordinal);
        int ficha = xaml.IndexOf("x:Name=\"NotebookCard\"", StringComparison.Ordinal);
        int detalhes = xaml.IndexOf("x:Name=\"InfoCategories\"", StringComparison.Ordinal);
        Assert.True(pagina >= 0 && ficha > pagina && detalhes > ficha,
            "a ficha da máquina e os detalhes do sistema moram na mesma página, ficha primeiro");
        Assert.Contains("x:Name=\"BtnNotebookRefresh\"", xaml);
    }
}
