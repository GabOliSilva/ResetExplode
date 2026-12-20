using System.Xml.Linq;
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

    [Fact]
    public void Filter_ConsultaVazia_DevolveOCatalogoInteiro()
    {
        // T8: o corte silencioso de 8 mutilava a abertura da paleta —
        // sem digitar nada, a busca devolve o catálogo inteiro dado,
        // na ordem do catálogo (20 no modo completo), e o status que
        // conta o resultado passa a anunciar o total real sozinho.
        Assert.Equal(20, PageSearch.Filter("").Count);
        Assert.Equal(PageSearch.Catalog, PageSearch.Filter(""));
        Assert.Equal(PageSearch.Catalog, PageSearch.Filter(null));
        Assert.Equal(PageSearch.Catalog, PageSearch.Filter("   "));
    }

    [Fact]
    public void Filter_BuscaQueCasaMaisDeOito_DevolveTodosOsQueCasam()
    {
        // Fonte dada de 12 entradas que casam com o mesmo termo: o
        // filtro devolve as 12 — nenhum teto escondido corta o
        // resultado de uma busca, como cortava o take = 8 antigo.
        var fonte = Enumerable.Range(1, 12)
            .Select(i => new PageSearchEntry(
                $"Pagina teste {i:00}", $"PageTeste{i:00}",
                $"NavTeste{i:00}", "teste"))
            .ToList();
        var resultado = PageSearch.Filter("teste", fonte);
        Assert.Equal(12, resultado.Count);
        Assert.Equal(
            fonte.Select(e => e.PageTag).OrderBy(tag => tag),
            resultado.Select(e => e.PageTag).OrderBy(tag => tag));
        // E a consulta vazia sobre a mesma fonte devolve a fonte inteira.
        Assert.Equal(fonte, PageSearch.Filter("", fonte));
    }

    [Fact]
    public void Filter_CatalogoDoLow_DevolveAsNovePaginas()
    {
        // O Low filtra sobre o catálogo reduzido dele (9 páginas):
        // sem corte, a abertura da paleta no Low mostra as 9 — nem as
        // 8 do corte antigo, nem página avançada alguma: o que o Low
        // mostra continua sendo só o que o Low tem.
        var resultado = PageSearch.Filter("", LowMode.SearchCatalog);
        Assert.Equal(9, resultado.Count);
        Assert.Equal(LowMode.SearchCatalog, resultado);
        Assert.All(resultado, e => Assert.True(LowMode.IsPageVisible(e.PageTag)));
    }

    // ---------- Guarda da barra de rolagem da paleta (T8) ----------
    // A barra vertical do ListBox de resultados é Auto por padrão no
    // WPF: aparece quando a lista excede os 440 px do MaxHeight e
    // some quando cabe — é o sinal de que há mais itens, sem texto
    // novo. O que esta guarda vigia é a regressão futura: nenhum
    // estilo/template do ListBox (o implícito ou o SearchItem) nem o
    // próprio elemento podem desligar a barra vertical
    // (Disabled/Hidden) — sem ela, devolver o catálogo inteiro
    // voltaria a esconder itens sem sinal nenhum.

    private static readonly XNamespace XamlNs =
        "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace XNs =
        "http://schemas.microsoft.com/winfx/2006/xaml";

    /// <summary>Nenhum estilo de ListBox/ListBoxItem do tema desliga
    /// a barra vertical — nem por Setter, nem por atributo de
    /// ScrollViewer dentro de um template do estilo. (A barra
    /// HORIZONTAL desligada no implícito é o desenho da paleta e
    /// não é tocada por esta guarda.)</summary>
    private static bool BarraVerticalPreservada(XDocument tema)
    {
        foreach (var estilo in tema.Descendants(XamlNs + "Style"))
        {
            string alvo = estilo.Attribute("TargetType")?.Value ?? "";
            if (!alvo.Contains("ListBox")) continue;
            foreach (var no in estilo.Descendants())
            {
                if (no.Attribute("Property")?.Value ==
                        "ScrollViewer.VerticalScrollBarVisibility" &&
                    no.Attribute("Value")?.Value is "Disabled" or "Hidden")
                    return false;
                if (no.Attribute(
                        "ScrollViewer.VerticalScrollBarVisibility")?.Value
                        is "Disabled" or "Hidden")
                    return false;
            }
        }
        return true;
    }

    /// <summary>O elemento da lista de resultados não desliga a
    /// própria barra vertical: sem o atributo (padrão Auto) ou com
    /// Auto/Visible declarado, a barra pode aparecer.</summary>
    private static bool ElementoDaBuscaPreservaBarra(XDocument janela)
    {
        var lista = janela.Descendants(XamlNs + "ListBox").Single(e =>
            e.Attribute(XNs + "Name")?.Value == "PageSearchResults");
        string? v = lista.Attribute(
            "ScrollViewer.VerticalScrollBarVisibility")?.Value;
        return v is null or "Auto" or "Visible";
    }

    [Fact]
    public void BarraVerticalDaBusca_NenhumEstiloOuElementoDesliga()
    {
        string raiz = GuardasContencaoTests.RaizPublica();
        var tema = XDocument.Load(Path.Combine(raiz, "Theme.xaml"));
        var janela = XDocument.Load(Path.Combine(raiz, "MainWindow.xaml"));
        Assert.True(BarraVerticalPreservada(tema));
        Assert.True(ElementoDaBuscaPreservaBarra(janela));
    }

    [Fact]
    public void BarraVerticalDaBusca_GuardaReprovaPlantado()
    {
        // Plantados em memória (nunca no XAML real): desligar a barra
        // vertical no estilo implícito ou no elemento nasce vermelho;
        // o padrão de hoje (só a horizontal desligada) passa.
        const string ns =
            "xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" "
            + "xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\"";
        var plantadoTema = XDocument.Parse(
            $"<ResourceDictionary {ns}><Style TargetType=\"ListBox\">"
            + "<Setter Property=\"ScrollViewer.VerticalScrollBarVisibility\" "
            + "Value=\"Disabled\"/></Style></ResourceDictionary>");
        Assert.False(BarraVerticalPreservada(plantadoTema));
        var temaOk = XDocument.Parse(
            $"<ResourceDictionary {ns}><Style TargetType=\"ListBox\">"
            + "<Setter Property=\"ScrollViewer.HorizontalScrollBarVisibility\" "
            + "Value=\"Disabled\"/></Style></ResourceDictionary>");
        Assert.True(BarraVerticalPreservada(temaOk));
        var plantadoJanela = XDocument.Parse(
            $"<Window {ns}><ListBox x:Name=\"PageSearchResults\" "
            + "ScrollViewer.VerticalScrollBarVisibility=\"Hidden\"/></Window>");
        Assert.False(ElementoDaBuscaPreservaBarra(plantadoJanela));
    }
}

