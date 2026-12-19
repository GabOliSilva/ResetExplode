using Xunit;

namespace ResetExplode.Tests;

public sealed class PageSearchTests
{
    [Fact]
    public void Filter_IgnoraAcentoECaixa()
    {
        Assert.Equal("PageHistory", PageSearch.Filter("HISTORICO")[0].PageTag);
        Assert.Equal("PageOptimize", PageSearch.Filter("otimizacao")[0].PageTag);
        Assert.Equal("PageComponents", PageSearch.Filter("placa de video")[0].PageTag);
    }

    [Fact]
    public void Filter_PalavraChaveETermos()
    {
        Assert.Contains(PageSearch.Filter("ping"), e => e.PageTag == "PageComponents");
        Assert.Contains(PageSearch.Filter("driver gpu"), e => e.PageTag == "PageDriver");
        Assert.Contains(PageSearch.Filter("usb"), e => e.PageTag == "PageSystem");
        Assert.Contains(PageSearch.Filter("usb-c"), e => e.PageTag == "PageSystem");
        Assert.Empty(PageSearch.Filter("inexistente"));
    }

    [Fact]
    public void Filter_EstresseAchaPaginaDeEstresseEmPortugues()
    {
        // A página se chama "Teste de estresse" em todo o programa
        // (menu, título, busca); quem busca pelo nome antigo em inglês
        // continua achando pela palavra-chave "stress".
        Assert.Contains(PageSearch.Filter("teste de estresse"), e => e.PageTag == "PageStress");
        Assert.Contains(PageSearch.Filter("stress"), e => e.PageTag == "PageStress");
        Assert.Equal("Teste de estresse",
            PageSearch.Catalog.Single(e => e.PageTag == "PageStress").Title);
    }

    [Fact]
    public void StatusText_DizContagemESelecionada()
    {
        Assert.Equal("Nenhuma página encontrada.", PageSearch.StatusText(0, null));
        Assert.Equal("3 páginas encontradas. Selecionada: Rede. Use as setas e Enter.",
            PageSearch.StatusText(3, "Rede"));
        Assert.Equal("1 página encontrada. Use as setas e Enter.",
            PageSearch.StatusText(1, "  "));
    }

    [Fact]
    public void Catalogo_CobrePaginasSemDuplicar()
    {
        Assert.Equal(20, PageSearch.Catalog.Count);
        Assert.Equal(20, PageSearch.Catalog.Select(e => e.PageTag).Distinct().Count());
        Assert.Equal(20, PageSearch.Catalog.Select(e => e.NavName).Distinct().Count());
        Assert.All(PageSearch.Catalog, e =>
        {
            Assert.StartsWith("Page", e.PageTag);
            Assert.StartsWith("Nav", e.NavName);
        });
    }

    [Fact]
    public void Painel_FechaAoTabularForaDaCaixaEDosResultados()
    {
        // C-31: o fechamento por perda de foco estava ligado só à
        // caixa; tabular da lista de resultados para fora não passava
        // por ele (a caixa já tinha perdido o foco para a lista) e o
        // painel ficava órfão sobre o conteúdo. Caixa e lista usam a
        // mesma regra compartilhada de saída.
        string raiz = GuardasContencaoTests.RaizPublica();
        string busca = File.ReadAllText(Path.Combine(raiz, "MainWindow.Search.cs"));
        string xaml = File.ReadAllText(Path.Combine(raiz, "MainWindow.xaml"));
        Assert.Contains("LostKeyboardFocus=\"PageSearchBox_LostKeyboardFocus\"", xaml);
        Assert.Contains("LostKeyboardFocus=\"PageSearchResults_LostKeyboardFocus\"", xaml);
        Assert.Contains("PageSearchResults_LostKeyboardFocus", busca);
        Assert.Contains("HideSearchPanelOnFocusLeave(e.NewFocus as DependencyObject)", busca);
        Assert.Contains("next == PageSearchBox", busca);
    }

    [Theory]
    [InlineData(true, true, false, false, false, true)]   // Ctrl+K
    [InlineData(true, true, true, false, false, false)]   // Ctrl+Shift+K
    [InlineData(true, true, false, true, false, false)]   // AltGr+K (Ctrl+Alt)
    [InlineData(true, false, false, false, false, false)] // só K
    [InlineData(false, true, false, false, false, false)] // Ctrl+outra
    [InlineData(true, true, false, false, true, false)]   // Win+Ctrl+K
    public void Atalho_SoCtrlKExato(
        bool isK, bool control, bool shift, bool alt, bool windows,
        bool expected) =>
        Assert.Equal(expected, PageSearch.IsSearchShortcut(
            isK, control, shift, alt, windows));
}

