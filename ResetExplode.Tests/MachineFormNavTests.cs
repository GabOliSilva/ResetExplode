using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Regra de formato da máquina na navegação (decisão de Gabriel em
/// 2026-12-18, files/design-elite/03-proposta-por-tela.md §1): mesa
/// comprovada faz o destino "Meu notebook" deixar de existir — na
/// lateral (NavigationRules.NotebookEntryVisible) e na busca
/// (PageSearch.VisibleEntries). Sem prova de mesa, nada some.
/// </summary>
public sealed class MachineFormNavTests
{
    [Theory]
    [InlineData(NotebookKind.Desktop, false)]
    [InlineData(NotebookKind.Notebook, true)]
    [InlineData(NotebookKind.Unknown, true)]
    public void EntradaDoNotebook_SoSomeComMesaComprovada(
        NotebookKind kind, bool esperado) =>
        Assert.Equal(esperado, NavigationRules.NotebookEntryVisible(kind));

    [Fact]
    public void EntradaDoNotebook_SemLeituraAparece() =>
        Assert.True(NavigationRules.NotebookEntryVisible(null));

    [Fact]
    public void Busca_MesaComprovada_TiraSoONotebook()
    {
        var visiveis = PageSearch.VisibleEntries(NotebookKind.Desktop);
        Assert.Equal(PageSearch.Catalog.Count - 1, visiveis.Count);
        Assert.DoesNotContain(visiveis, e => e.PageTag == "PageNotebook");
        Assert.Contains(visiveis, e => e.PageTag == "PageSystem");
        Assert.Contains(visiveis, e => e.PageTag == "PageDash");
    }

    [Theory]
    [InlineData(NotebookKind.Notebook)]
    [InlineData(NotebookKind.Unknown)]
    public void Busca_SemMesaComprovada_MantemCatalogoInteiro(NotebookKind kind) =>
        Assert.Equal(PageSearch.Catalog.Count,
            PageSearch.VisibleEntries(kind).Count);

    [Fact]
    public void Busca_SemLeitura_MantemCatalogoInteiro() =>
        Assert.Equal(PageSearch.Catalog.Count,
            PageSearch.VisibleEntries(null).Count);

    [Fact]
    public void Busca_MesaComprovada_NotebookNaoApareceNemPorPalavraChave()
    {
        var visiveis = PageSearch.VisibleEntries(NotebookKind.Desktop);
        Assert.Empty(PageSearch.Filter("notebook", visiveis));
        Assert.DoesNotContain(PageSearch.Filter("usb", visiveis),
            e => e.PageTag == "PageNotebook");
        // Sem a regra, a mesma busca acha o notebook (prova do corte).
        Assert.Contains(PageSearch.Filter("notebook"),
            e => e.PageTag == "PageNotebook");
    }

    [Fact]
    public void Busca_MesaComprovada_NoLow_TiraSoONotebook()
    {
        var visiveis = PageSearch.VisibleEntries(
            NotebookKind.Desktop, LowMode.SearchCatalog);
        Assert.Equal(LowMode.SearchCatalog.Count - 1, visiveis.Count);
        Assert.DoesNotContain(visiveis, e => e.PageTag == "PageNotebook");
        Assert.All(visiveis, e => Assert.True(LowMode.IsPageVisible(e.PageTag)));
    }

    [Fact]
    public void Janela_AplicaARegraNaLateralENaBusca()
    {
        string raiz = GuardasContencaoTests.RaizPublica();
        string janela = File.ReadAllText(
            Path.Combine(raiz, "MainWindow.xaml.cs"));
        string dash = File.ReadAllText(
            Path.Combine(raiz, "MainWindow.Dash.cs"));
        string busca = File.ReadAllText(
            Path.Combine(raiz, "MainWindow.Search.cs"));
        Assert.Contains("NavigationRules.NotebookEntryVisible(_myHomeKind)", janela);
        Assert.Contains("ApplyMachineFormNav()", dash);
        Assert.Contains("PageSearch.VisibleEntries(_myHomeKind, catalogo)", busca);
    }
}
