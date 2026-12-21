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
        // mesma regra compartilhada de saída. D3c (ficha 1 §3): quem
        // digita agora é o campo DENTRO da paleta (PaletteSearchBox)
        // — a regra compartilhada é a mesma, ligada a ele; a caixa
        // do topo virou gatilho visual que abre a paleta.
        string raiz = GuardasContencaoTests.RaizPublica();
        string busca = File.ReadAllText(Path.Combine(raiz, "MainWindow.Search.cs"));
        string xaml = File.ReadAllText(Path.Combine(raiz, "MainWindow.xaml"));
        Assert.Contains("LostKeyboardFocus=\"PaletteSearchBox_LostKeyboardFocus\"", xaml);
        Assert.Contains("LostKeyboardFocus=\"PageSearchResults_LostKeyboardFocus\"", xaml);
        Assert.Contains("PageSearchResults_LostKeyboardFocus", busca);
        Assert.Contains("HideSearchPanelOnFocusLeave(e.NewFocus as DependencyObject)", busca);
        Assert.Contains("next == PaletteSearchBox", busca);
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
    //     ListBox/ListBoxItem, em qualquer XAML do app — inclusive
    //     ControlTemplate SEM TargetType (ele é opcional) quando o
    //     template está sob um ListBox/ListBoxItem: inline no
    //     elemento (inclusive dentro do PageSearchResults) ou em
    //     estilo desses alvos; sem o TargetType, é esse contexto
    //     que o identifica como o template da lista;
    // (b) atributo anexado ScrollViewer.VerticalScrollBarVisibility
    //     desligado em qualquer elemento, em qualquer XAML do app;
    // (c) Setter de ScrollViewer.VerticalScrollBarVisibility
    //     desligado em qualquer estilo de qualquer XAML do app —
    //     tanto na forma de atributo (Value="...") quanto na forma
    //     de elemento (<Setter.Value>...</Setter.Value>) — e, num
    //     estilo cujo TargetType é o próprio ScrollViewer
    //     (TargetType="ScrollViewer" ou "{x:Type ScrollViewer}"),
    //     também o Setter com o nome SIMPLES
    //     Property="VerticalScrollBarVisibility": dentro desse
    //     estilo, o nome simples É essa propriedade. Em estilo de
    //     outro TargetType, o nome simples é propriedade do alvo
    //     (a do TextBox, por exemplo) e esta guarda não o toca;
    // (d) o próprio elemento PageSearchResults com a visibilidade
    //     desligada (forma anexada ou simples) ou com template
    //     inline cujo ScrollViewer a desliga;
    // (e) código C# do app chamando
    //     ScrollViewer.SetVerticalScrollBarVisibility(..., Disabled/
    //     Hidden) na forma direta.
    // FORA da guarda, declarado: desligamento por código via
    // variável intermediária ou pela propriedade da instância do
    // ScrollViewer interno do template — a forma textual não
    // distingue esse ScrollViewer dos demais do app (todos Auto por
    // XAML) e a guarda estrutural da casa não faz análise semântica;
    // ScrollViewer com atributo simples fora de template de
    // ListBox/ListBoxItem, que não é o ScrollViewer da paleta; e
    // ControlTemplate sem TargetType definido solto em dicionário
    // e ligado a uma lista só por referência (StaticResource/
    // DynamicResource) — a guarda cobre o template sem TargetType
    // quando ele está sob a lista (inline ou em estilo dela), mas
    // não resolve referências para dicionários.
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

    /// <summary>O estilo que contém este Setter mira o próprio
    /// ScrollViewer? TargetType="ScrollViewer" ou
    /// "{x:Type ScrollViewer}". Só nesse estilo o nome simples
    /// VerticalScrollBarVisibility é a propriedade anexada.</summary>
    private static bool EstiloMiraScrollViewer(XElement setter)
    {
        var estilo = setter.Ancestors().FirstOrDefault(
            a => a.Name.LocalName == "Style");
        string? alvo = estilo?.Attribute("TargetType")?.Value?.Trim();
        if (alvo is null)
            return false;
        if (alvo.StartsWith("{x:Type", StringComparison.Ordinal))
            alvo = alvo["{x:Type".Length..].Trim().TrimEnd('}').Trim();
        return alvo == "ScrollViewer";
    }

    /// <summary>Este ControlTemplate é o template de uma lista?
    /// Com TargetType, ele se declara (contém ListBox). SEM
    /// TargetType (que é opcional), quem o identifica é o contexto:
    /// estar sob um ListBox/ListBoxItem — inline no elemento,
    /// inclusive dentro do PageSearchResults — ou sob um estilo
    /// cujo TargetType é ListBox/ListBoxItem.</summary>
    private static bool EhTemplateDeLista(XElement template)
    {
        string? alvo = template.Attribute("TargetType")?.Value;
        if (alvo is not null)
            return alvo.Contains("ListBox");
        return template.Ancestors().Any(a =>
                a.Name.LocalName is "ListBox" or "ListBoxItem" ||
                a.Attribute(XNs + "Name")?.Value ==
                    "PageSearchResults" ||
                (a.Name.LocalName == "Style" &&
                 (a.Attribute("TargetType")?.Value ?? "")
                     .Contains("ListBox")));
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
            // (c) Setter em qualquer estilo, nas duas formas: com o
            // nome anexado, em estilo de qualquer alvo; com o nome
            // simples, só em estilo que mira o próprio ScrollViewer.
            if (no.Name.LocalName == "Setter" &&
                Desligado(ValorDoSetter(no)))
            {
                string? propriedade =
                    no.Attribute("Property")?.Value?.Trim();
                if (propriedade ==
                        "ScrollViewer.VerticalScrollBarVisibility")
                    return false;
                if (propriedade == "VerticalScrollBarVisibility" &&
                    EstiloMiraScrollViewer(no))
                    return false;
            }
            // (a) ScrollViewer de template de lista com o atributo
            // simples (a propriedade dele mesmo) — template com ou
            // sem TargetType, pelo contexto (EhTemplateDeLista).
            if (no.Name.LocalName == "ScrollViewer" &&
                Desligado(no.Attribute("VerticalScrollBarVisibility")?.Value) &&
                no.Ancestors().Any(a =>
                    a.Name.LocalName == "ControlTemplate" &&
                    EhTemplateDeLista(a)))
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
        if (v is not (null or "Auto" or "Visible"))
            return false;
        // Template inline no próprio elemento (com ou sem
        // TargetType): o ScrollViewer dentro dele é o rolador da
        // paleta — desligado ali, a barra some do mesmo jeito.
        return !lista.Descendants().Any(e =>
            e.Name.LocalName == "ScrollViewer" &&
            Desligado(e.Attribute("VerticalScrollBarVisibility")?.Value) &&
            e.Ancestors().TakeWhile(a => a != lista).Any(a =>
                a.Name.LocalName == "ControlTemplate"));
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
        // (a/V1) Template SEM TargetType inline no próprio
        // PageSearchResults: o ScrollViewer dentro dele é o rolador
        // da paleta — nasce vermelho nas duas funções da guarda.
        var plantadoTemplateInline = XDocument.Parse(
            $"<Window {ns}><ListBox x:Name=\"PageSearchResults\">"
            + "<ListBox.Template><ControlTemplate>"
            + "<ScrollViewer VerticalScrollBarVisibility=\"Disabled\">"
            + "<ItemsPresenter/></ScrollViewer>"
            + "</ControlTemplate></ListBox.Template>"
            + "</ListBox></Window>");
        Assert.False(BarraVerticalPreservada(plantadoTemplateInline));
        Assert.False(ElementoDaBuscaPreservaBarra(plantadoTemplateInline));
        // (a/V1) A mesma forma sob um ListBox qualquer (sem ser o
        // da busca): template sem TargetType sob a lista, pelo
        // contexto, é o template dela.
        var plantadoTemplateSemTipo = XDocument.Parse(
            $"<Window {ns}><ListBox><ListBox.Template>"
            + "<ControlTemplate>"
            + "<ScrollViewer VerticalScrollBarVisibility=\"Hidden\">"
            + "<ItemsPresenter/></ScrollViewer>"
            + "</ControlTemplate></ListBox.Template>"
            + "</ListBox></Window>");
        Assert.False(BarraVerticalPreservada(plantadoTemplateSemTipo));
        // Legítimo preservado: template sem TargetType FORA de
        // contexto de lista continua fora da fronteira declarada.
        var templateForaDeLista = XDocument.Parse(
            $"<Window {ns}><Window.Resources>"
            + "<ControlTemplate x:Key=\"DeBotao\">"
            + "<ScrollViewer VerticalScrollBarVisibility=\"Disabled\"/>"
            + "</ControlTemplate></Window.Resources></Window>");
        Assert.True(BarraVerticalPreservada(templateForaDeLista));
        // (c/V3) Setter de nome SIMPLES em estilo que mira o
        // próprio ScrollViewer: ali, o nome simples é a mesma
        // propriedade — nasce vermelho nas duas grafias de alvo e
        // também na forma de elemento.
        var plantadoEstiloScrollViewer = XDocument.Parse(
            $"<ResourceDictionary {ns}>"
            + "<Style x:Key=\"SemBarra\" TargetType=\"ScrollViewer\">"
            + "<Setter Property=\"VerticalScrollBarVisibility\" "
            + "Value=\"Disabled\"/></Style></ResourceDictionary>");
        Assert.False(BarraVerticalPreservada(plantadoEstiloScrollViewer));
        var plantadoEstiloScrollViewerTipo = XDocument.Parse(
            $"<ResourceDictionary {ns}>"
            + "<Style TargetType=\"{x:Type ScrollViewer}\">"
            + "<Setter Property=\"VerticalScrollBarVisibility\">"
            + "<Setter.Value>Hidden</Setter.Value></Setter>"
            + "</Style></ResourceDictionary>");
        Assert.False(BarraVerticalPreservada(
            plantadoEstiloScrollViewerTipo));
        // Legítimo preservado: nome simples em estilo de OUTRO
        // TargetType é a propriedade do alvo (a do TextBox), não a
        // anexada do ScrollViewer — passa; e estilo de ScrollViewer
        // com o nome simples em Auto também passa.
        var estiloDeTextBox = XDocument.Parse(
            $"<ResourceDictionary {ns}>"
            + "<Style TargetType=\"TextBox\">"
            + "<Setter Property=\"VerticalScrollBarVisibility\" "
            + "Value=\"Disabled\"/></Style></ResourceDictionary>");
        Assert.True(BarraVerticalPreservada(estiloDeTextBox));
        var estiloScrollViewerAuto = XDocument.Parse(
            $"<ResourceDictionary {ns}>"
            + "<Style TargetType=\"ScrollViewer\">"
            + "<Setter Property=\"VerticalScrollBarVisibility\" "
            + "Value=\"Auto\"/></Style></ResourceDictionary>");
        Assert.True(BarraVerticalPreservada(estiloScrollViewerAuto));
        // (e) Código com a chamada direta desligando — e com Auto.
        Assert.False(CodigoPreservaBarra(
            "ScrollViewer.SetVerticalScrollBarVisibility("
            + "PageSearchResults, ScrollBarVisibility.Disabled);"));
        Assert.True(CodigoPreservaBarra(
            "ScrollViewer.SetVerticalScrollBarVisibility("
            + "PageSearchResults, ScrollBarVisibility.Auto);"));
    }
}
