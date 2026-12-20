using System.Text.RegularExpressions;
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
        // Sequência, não conjunto (A2 da revisão): as 12 casam com a
        // mesma pontuação (título contém o termo), o desempate é o
        // título em ordem crescente e a fonte já nasce nessa ordem —
        // a igualdade de sequência trava contagem, pertinência E a
        // ordem de relevância de uma vez.
        Assert.Equal(fonte, resultado);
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
    // WPF e, desde a correção do A1 da revisão, também é Auto
    // EXPLÍCITO no elemento PageSearchResults: valor local tem
    // precedência sobre Setter de estilo, então a linha é blindagem
    // latente real contra um Setter futuro, não ruído. O que esta
    // guarda vigia é a regressão futura por qualquer vetor de XAML
    // ou de código que a varredura estrutural alcança — promessa
    // igual à cobertura, vetor por vetor:
    // (a) atributo simples VerticalScrollBarVisibility desligado em
    //     um ScrollViewer dentro de ControlTemplate de
    //     ListBox/ListBoxItem, em qualquer XAML do app;
    // (b) atributo anexado ScrollViewer.VerticalScrollBarVisibility
    //     desligado em qualquer elemento, em qualquer XAML do app;
    // (c) Setter de ScrollViewer.VerticalScrollBarVisibility
    //     desligado em qualquer estilo de qualquer XAML do app —
    //     tanto na forma de atributo (Value="...") quanto na forma
    //     de elemento (<Setter.Value>...</Setter.Value>);
    // (d) o próprio elemento PageSearchResults com a visibilidade
    //     desligada (forma anexada ou simples);
    // (e) código C# do app chamando
    //     ScrollViewer.SetVerticalScrollBarVisibility(..., Disabled/
    //     Hidden) na forma direta.
    // FORA da guarda, declarado: desligamento por código via
    // variável intermediária ou pela propriedade da instância do
    // ScrollViewer interno do template — a forma textual não
    // distingue esse ScrollViewer dos demais do app (todos Auto por
    // XAML) e a guarda estrutural da casa não faz análise semântica;
    // e ScrollViewer com atributo simples fora de template de
    // ListBox/ListBoxItem, que não é o ScrollViewer da paleta.
    // (A barra HORIZONTAL desligada no implícito é o desenho da
    // paleta e não é tocada por esta guarda.)

    private static readonly XNamespace XamlNs =
        "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace XNs =
        "http://schemas.microsoft.com/winfx/2006/xaml";

    private static bool Desligado(string? valor) =>
        valor?.Trim() is "Disabled" or "Hidden";

    /// <summary>Valor efetivo de um Setter: o atributo Value ou, na
    /// forma de elemento, o conteúdo de &lt;Setter.Value&gt;.</summary>
    private static string? ValorDoSetter(XElement setter)
    {
        if (setter.Attribute("Value")?.Value is string direto)
            return direto;
        var valor = setter.Elements().FirstOrDefault(
            e => e.Name.LocalName == "Setter.Value");
        return valor?.Value;
    }

    /// <summary>Varredura de UM documento XAML (qualquer arquivo do
    /// app) pelos vetores (a), (b) e (c): nenhum deles pode desligar
    /// a barra vertical.</summary>
    private static bool BarraVerticalPreservada(XDocument documento)
    {
        foreach (var no in documento.Descendants())
        {
            // (b) atributo anexado em qualquer elemento.
            if (Desligado(no.Attribute(
                    "ScrollViewer.VerticalScrollBarVisibility")?.Value))
                return false;
            // (c) Setter em qualquer estilo, nas duas formas.
            if (no.Name.LocalName == "Setter" &&
                no.Attribute("Property")?.Value?.Trim() ==
                    "ScrollViewer.VerticalScrollBarVisibility" &&
                Desligado(ValorDoSetter(no)))
                return false;
            // (a) ScrollViewer de template de ListBox/ListBoxItem
            // com o atributo simples (a propriedade dele mesmo).
            if (no.Name.LocalName == "ScrollViewer" &&
                Desligado(no.Attribute("VerticalScrollBarVisibility")?.Value) &&
                no.Ancestors().Any(a =>
                    a.Name.LocalName == "ControlTemplate" &&
                    (a.Attribute("TargetType")?.Value ?? "")
                        .Contains("ListBox")))
                return false;
        }
        return true;
    }

    /// <summary>(d) O elemento da lista de resultados não desliga a
    /// própria barra vertical: sem o atributo (padrão Auto) ou com
    /// Auto/Visible declarado, a barra pode aparecer.</summary>
    private static bool ElementoDaBuscaPreservaBarra(XDocument janela)
    {
        var lista = janela.Descendants(XamlNs + "ListBox").Single(e =>
            e.Attribute(XNs + "Name")?.Value == "PageSearchResults");
        string? v = lista.Attribute(
                "ScrollViewer.VerticalScrollBarVisibility")?.Value
            ?? lista.Attribute("VerticalScrollBarVisibility")?.Value;
        return v is null or "Auto" or "Visible";
    }

    // (e) A chamada direta da propriedade anexada por código, com o
    // valor desligado na mesma chamada.
    private static readonly Regex CodigoQueDesligaBarra = new(
        @"SetVerticalScrollBarVisibility\s*\([^;]*ScrollBarVisibility\.(Disabled|Hidden)",
        RegexOptions.Singleline);

    private static bool CodigoPreservaBarra(string codigo) =>
        !CodigoQueDesligaBarra.IsMatch(codigo);

    [Fact]
    public void BarraVerticalDaBusca_NenhumEstiloOuElementoDesliga()
    {
        string raiz = GuardasContencaoTests.RaizPublica();
        // Todos os XAML do app (não só o tema): App, MainWindow,
        // Overlay, Toast e Theme entram na mesma varredura.
        foreach (string arquivo in Directory.GetFiles(raiz, "*.xaml"))
            Assert.True(BarraVerticalPreservada(XDocument.Load(arquivo)),
                arquivo);
        var janela = XDocument.Load(Path.Combine(raiz, "MainWindow.xaml"));
        Assert.True(ElementoDaBuscaPreservaBarra(janela));
        // E o código do app, pela forma direta da chamada anexada.
        foreach (string arquivo in Directory.GetFiles(raiz, "*.cs"))
            Assert.True(CodigoPreservaBarra(File.ReadAllText(arquivo)),
                arquivo);
    }

    [Fact]
    public void BarraVerticalDaBusca_GuardaReprovaPlantado()
    {
        // Plantados em memória (nunca no XAML real): cada vetor
        // nomeado no cabeçalho nasce vermelho, um a um; os padrões
        // legítimos (só a horizontal desligada; ScrollViewer fora de
        // template de ListBox; código com Auto) passam.
        const string ns =
            "xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" "
            + "xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\"";
        // (c) Setter por atributo no estilo implícito de ListBox.
        var plantadoTema = XDocument.Parse(
            $"<ResourceDictionary {ns}><Style TargetType=\"ListBox\">"
            + "<Setter Property=\"ScrollViewer.VerticalScrollBarVisibility\" "
            + "Value=\"Disabled\"/></Style></ResourceDictionary>");
        Assert.False(BarraVerticalPreservada(plantadoTema));
        // Padrão de hoje: só a horizontal desligada — passa.
        var temaOk = XDocument.Parse(
            $"<ResourceDictionary {ns}><Style TargetType=\"ListBox\">"
            + "<Setter Property=\"ScrollViewer.HorizontalScrollBarVisibility\" "
            + "Value=\"Disabled\"/></Style></ResourceDictionary>");
        Assert.True(BarraVerticalPreservada(temaOk));
        // (a) A forma idiomática de template: ScrollViewer dentro do
        // ControlTemplate de ListBox com o atributo SIMPLES.
        var plantadoTemplate = XDocument.Parse(
            $"<ResourceDictionary {ns}><Style TargetType=\"ListBox\">"
            + "<Setter Property=\"Template\"><Setter.Value>"
            + "<ControlTemplate TargetType=\"ListBox\">"
            + "<ScrollViewer VerticalScrollBarVisibility=\"Disabled\">"
            + "<ItemsPresenter/></ScrollViewer>"
            + "</ControlTemplate></Setter.Value></Setter>"
            + "</Style></ResourceDictionary>");
        Assert.False(BarraVerticalPreservada(plantadoTemplate));
        // (a) Variante ListBoxItem, com Hidden.
        var plantadoTemplateItem = XDocument.Parse(
            $"<ResourceDictionary {ns}><Style TargetType=\"ListBoxItem\">"
            + "<Setter Property=\"Template\"><Setter.Value>"
            + "<ControlTemplate TargetType=\"ListBoxItem\">"
            + "<ScrollViewer VerticalScrollBarVisibility=\"Hidden\"/>"
            + "</ControlTemplate></Setter.Value></Setter>"
            + "</Style></ResourceDictionary>");
        Assert.False(BarraVerticalPreservada(plantadoTemplateItem));
        // (a) Fora do escopo declarado: ScrollViewer desligado fora
        // de template de ListBox/ListBoxItem não é a paleta — passa.
        var foraDeTemplateDeLista = XDocument.Parse(
            $"<Window {ns}><ScrollViewer "
            + "VerticalScrollBarVisibility=\"Disabled\"/></Window>");
        Assert.True(BarraVerticalPreservada(foraDeTemplateDeLista));
        // (b) Atributo anexado desligado em elemento qualquer, fora
        // de estilo e fora do Theme.xaml (aqui, recursos de janela).
        var plantadoAnexado = XDocument.Parse(
            $"<Window {ns}><Window.Resources>"
            + "<Style TargetType=\"ListBox\"/></Window.Resources>"
            + "<Border ScrollViewer.VerticalScrollBarVisibility="
            + "\"Hidden\"/></Window>");
        Assert.False(BarraVerticalPreservada(plantadoAnexado));
        // (c) Setter na forma de elemento, em estilo fora do tema.
        var plantadoSetterElemento = XDocument.Parse(
            $"<Window {ns}><Window.Resources>"
            + "<Style TargetType=\"ListBox\">"
            + "<Setter Property=\"ScrollViewer.VerticalScrollBarVisibility\">"
            + "<Setter.Value>Disabled</Setter.Value></Setter>"
            + "</Style></Window.Resources></Window>");
        Assert.False(BarraVerticalPreservada(plantadoSetterElemento));
        // (d) O elemento da busca com a visibilidade desligada, nas
        // duas formas: anexada (Hidden) e simples (Disabled).
        var plantadoJanela = XDocument.Parse(
            $"<Window {ns}><ListBox x:Name=\"PageSearchResults\" "
            + "ScrollViewer.VerticalScrollBarVisibility=\"Hidden\"/></Window>");
        Assert.False(ElementoDaBuscaPreservaBarra(plantadoJanela));
        Assert.False(BarraVerticalPreservada(plantadoJanela));
        var plantadoJanelaSimples = XDocument.Parse(
            $"<Window {ns}><ListBox x:Name=\"PageSearchResults\" "
            + "VerticalScrollBarVisibility=\"Disabled\"/></Window>");
        Assert.False(ElementoDaBuscaPreservaBarra(plantadoJanelaSimples));
        // (e) Código com a chamada direta desligando — e com Auto.
        Assert.False(CodigoPreservaBarra(
            "ScrollViewer.SetVerticalScrollBarVisibility("
            + "PageSearchResults, ScrollBarVisibility.Disabled);"));
        Assert.True(CodigoPreservaBarra(
            "ScrollViewer.SetVerticalScrollBarVisibility("
            + "PageSearchResults, ScrollBarVisibility.Auto);"));
    }
}
