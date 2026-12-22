using System.Xml.Linq;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Frente S14 da Onda Excelência Visual (ficha de Instalar apps
/// remedida contra a main 437627f em especificacao-s14-instalar-apps.md):
/// a página fecha 13 itens — teto/respiro da casa, eyebrow SISTEMA,
/// caixa-sentença em TODOS os lugares (XAML, os dois SetActionState
/// de MainWindow.Apps.cs, a frase de AppsSelectionRules.InitialStatus
/// e o nome acessível — decisão D-S14-3: caixa alta aqui é defeito de
/// tempo de execução, não só de XAML), barra sem o Height local que
/// anulava o ThinProgress, linha de status no degrau 13, CardTitle no
/// cartão, explicação em 13, respiro 0,13 das linhas, seletor como
/// SquareCheckBox (bindings Selected/CanSelect/nome preservados),
/// descrição em 12, status por app em 13 e o selo INSTALADO como
/// pílula da casa (StatePillOk/DotOk/Text) ligada pelo MESMO
/// DataTrigger do booleano Installed — sem conversor nem função nova.
/// Guardas ancoradas por elemento nomeado dentro do recorte da
/// PageApps: presença solta na fatia não conta.
/// Fora da frente, nomeado na especificação: #05/#15/#19 (débito
/// global de fundação), #16 (migração CardFrame, decisão P8),
/// #26 (monograma por app, frente própria — D-S14-1), #31-erro
/// (bloco de erro exige ligação nova — D-S14-2) e #32 (vazio
/// inalcançável com o catálogo fixo de 7 apps).
/// </summary>
public sealed class AppsPaginaGuardTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2006/xaml";

    private static XDocument Janela() =>
        XDocument.Load(Path.Combine(Raiz, "MainWindow.xaml"));

    private static XElement Pagina() =>
        Janela().Descendants()
            .Single(e => e.Attribute(X + "Name")?.Value == "PageApps");

    private static XElement PorNome(XContainer raiz, string nome) =>
        raiz.Descendants()
            .Single(e => e.Attribute(X + "Name")?.Value == nome);

    private static string Attr(XElement e, string nome) =>
        e.Attribute(nome)?.Value ?? "";

    private static string Codigo(string arquivo) =>
        File.ReadAllText(Path.Combine(Raiz, arquivo));

    [Fact]
    public void Pagina_TetoERespiroDaCasa()
    {
        XElement pagina = Pagina();
        XElement painel = pagina.Descendants(Xaml + "StackPanel").First();
        Assert.Equal("32,24,32,40", Attr(painel, "Margin"));
        Assert.Equal("1280", Attr(painel, "MaxWidth"));
        Assert.Equal("Center", Attr(painel, "HorizontalAlignment"));
    }

    [Fact]
    public void Cabecalho_EyebrowSistemaAcimaDoTitulo()
    {
        XElement pagina = Pagina();
        var blocos = pagina.Descendants(Xaml + "TextBlock").ToList();
        int eyebrow = blocos.FindIndex(e =>
            Attr(e, "Text") == "SISTEMA"
            && Attr(e, "Style") == "{StaticResource Eyebrow}");
        int titulo = blocos.FindIndex(e =>
            Attr(e, "Text") == "Instalar apps"
            && Attr(e, "Style") == "{StaticResource H1}");
        Assert.True(eyebrow >= 0, "eyebrow SISTEMA ausente na PageApps");
        Assert.True(titulo > eyebrow, "eyebrow SISTEMA deve nascer acima do H1");
        // Fiscal 1001 D7b: duplicar o eyebrow passava no FindIndex.
        Assert.Equal(1, blocos.Count(e =>
            Attr(e, "Text") == "SISTEMA"
            && Attr(e, "Style") == "{StaticResource Eyebrow}"));
    }

    [Fact]
    public void Primario_CaixaSentencaSemOverrideLocal()
    {
        XElement botao = PorNome(Pagina(), "BtnAppsInstall");
        Assert.Equal("Instalar selecionados", Attr(botao, "Content"));
        Assert.Equal("Instalar selecionados aplicativos",
            Attr(botao, "AutomationProperties.Name"));
        // Fiscal 1001 D4/D7a: estilo exato da casa e FontSize também
        // travado (a forma vem do PrimaryButton, não de override local).
        Assert.Equal("{StaticResource PrimaryButton}", Attr(botao, "Style"));
        Assert.Equal("BtnAppsInstall_Click", Attr(botao, "Click"));
        Assert.True(botao.Attribute("Padding") is null,
            "BtnAppsInstall não pode forçar Padding local: vale o do PrimaryButton");
        Assert.True(botao.Attribute("FontSize") is null,
            "BtnAppsInstall não pode forçar FontSize local: vale o do PrimaryButton");
    }

    [Fact]
    public void Secundarios_CaixaSentencaSemOverridesLocais()
    {
        XElement pagina = Pagina();
        foreach ((string nome, string rotulo, string clique) in new[]
        {
            ("BtnAppsAll", "Marcar todos", "BtnAppsAll_Click"),
            ("BtnAppsNone", "Desmarcar", "BtnAppsNone_Click"),
            ("BtnAppsStore", "Atualizar o Instalador de Aplicativo (Microsoft Store)", "BtnAppsStore_Click"),
        })
        {
            XElement botao = PorNome(pagina, nome);
            Assert.Equal(rotulo, Attr(botao, "Content"));
            // Fiscal 1001 rodada 2 (resíduo): o Click também é da forma.
            Assert.Equal(clique, Attr(botao, "Click"));
            // Fiscal 1001 D4: estilo exato OutlineButton nos três.
            Assert.Equal("{StaticResource OutlineButton}", Attr(botao, "Style"));
            Assert.True(botao.Attribute("Padding") is null,
                $"{nome} não pode forçar Padding local");
            Assert.True(botao.Attribute("FontSize") is null,
                $"{nome} não pode forçar FontSize local");
        }
        // Fiscal 1001 D4: a Store nasce recolhida (#31-parcial/D-S14-2) —
        // só aparece quando InitApps detecta a ausência do winget.
        Assert.Equal("Collapsed",
            Attr(PorNome(pagina, "BtnAppsStore"), "Visibility"));
        // Fiscal 1001 D7b: contagem fecha duplicação sem x:Name —
        // a página tem exatamente 1 primário e 3 secundários.
        var botoes = pagina.Descendants(Xaml + "Button").ToList();
        Assert.Equal(1, botoes.Count(b =>
            Attr(b, "Style") == "{StaticResource PrimaryButton}"));
        Assert.Equal(3, botoes.Count(b =>
            Attr(b, "Style") == "{StaticResource OutlineButton}"));
    }

    [Fact]
    public void BarraDeProgresso_SemHeightLocalQueAnulaOEstilo()
    {
        XElement barra = PorNome(Pagina(), "AppsProgress");
        Assert.Equal("{StaticResource ThinProgress}", Attr(barra, "Style"));
        Assert.True(barra.Attribute("Height") is null,
            "AppsProgress com Height local anula os 6px do ThinProgress");
    }

    [Fact]
    public void LinhaDeStatus_Degrau13Faint()
    {
        XElement status = PorNome(Pagina(), "AppsStatus");
        Assert.Equal("13", Attr(status, "FontSize"));
        Assert.Equal("{DynamicResource Faint}", Attr(status, "Foreground"));
    }

    [Fact]
    public void Cartao_TituloCardTitleSobORotulo()
    {
        XElement pagina = Pagina();
        var textos = pagina.Descendants(Xaml + "TextBlock").ToList();
        int rotulo = textos.FindIndex(e =>
            Attr(e, "Text") == "APPS"
            && Attr(e, "Style") == "{StaticResource Label}");
        int titulo = textos.FindIndex(e =>
            Attr(e, "Style") == "{StaticResource CardTitle}");
        Assert.True(rotulo >= 0, "rótulo APPS ausente no cartão");
        Assert.True(titulo > rotulo,
            "o cartão precisa abrir com CardTitle sob o rótulo APPS");
        // Fiscal 1001 D3/D7b: texto pinado, CardTitle único na página e
        // pareamento estrutural — ele é o 2º filho do mesmo StackPanel
        // do rótulo, dentro do cartão e antes da lista de apps.
        Assert.Equal(1, textos.Count(e =>
            Attr(e, "Style") == "{StaticResource CardTitle}"));
        XElement tituloEl = textos[titulo];
        Assert.Equal("Aplicativos essenciais", Attr(tituloEl, "Text"));
        var filhos = tituloEl.Parent!.Elements(Xaml + "TextBlock").ToList();
        Assert.Equal(2, filhos.Count);
        Assert.Equal("APPS", Attr(filhos[0], "Text"));
        Assert.Same(tituloEl, filhos[1]);
        var ordem = pagina.Descendants().ToList();
        int lista = ordem.FindIndex(e =>
            e.Attribute(X + "Name")?.Value == "AppsList");
        Assert.True(ordem.IndexOf(tituloEl) < lista,
            "CardTitle precisa abrir o cartão, antes da lista de apps");
        // Fiscal 1001 rodada 2 (D3): o par rótulo+título mora DENTRO
        // do cartão GlassCard — mover o StackPanel para fora dele
        // deixava o cartão abrindo sem título com a guarda verde.
        Assert.Contains(tituloEl.Ancestors(Xaml + "Border"),
            b => Attr(b, "Style") == "{StaticResource GlassCard}");
    }

    [Fact]
    public void ExplicacaoWinget_Degrau13()
    {
        XElement nota = PorNome(Pagina(), "AppsWingetNote");
        Assert.Equal("13", Attr(nota, "FontSize"));
        Assert.Equal("{DynamicResource Faint}", Attr(nota, "Foreground"));
    }

    [Fact]
    public void Linhas_Respiro013ESeletorQuadradoComBindings()
    {
        XElement pagina = Pagina();
        XElement linha = pagina.Descendants(Xaml + "Border")
            .Single(e => Attr(e, "BorderThickness") == "0,1,0,0");
        Assert.Equal("0,13", Attr(linha, "Padding"));

        XElement seletor = linha.Descendants(Xaml + "CheckBox").Single();
        Assert.Equal("{StaticResource SquareCheckBox}", Attr(seletor, "Style"));
        Assert.Equal("{Binding Selected}", Attr(seletor, "IsChecked"));
        Assert.Equal("{Binding CanSelect}", Attr(seletor, "IsEnabled"));
        // Fiscal 1001 D6: igualdade exata — com Contains, trocar a fonte
        // do binding de Name para Description passava e o leitor de tela
        // anunciaria a descrição no lugar do nome do app.
        Assert.Equal("{Binding Name, StringFormat=Selecionar {0} para instalar}",
            Attr(seletor, "AutomationProperties.Name"));
    }

    [Fact]
    public void Linha_Descricao12EStatusPorApp13()
    {
        XElement descricao = PorNome(Pagina(), "AppsDescText");
        Assert.Equal("{Binding Description}", Attr(descricao, "Text"));
        Assert.Equal("12", Attr(descricao, "FontSize"));
        // Fiscal 1001 D5: a cor Muted do #28 também é da forma.
        Assert.Equal("{DynamicResource Muted}", Attr(descricao, "Foreground"));

        XElement status = PorNome(Pagina(), "AppsStatusText");
        Assert.Equal("{Binding Status}", Attr(status, "Text"));
        Assert.Equal("13", Attr(status, "FontSize"));
    }

    [Fact]
    public void SeloInstalado_PilulaDaCasaLigadaAoBooleanoInstalled()
    {
        XElement pagina = Pagina();
        // Style ancorado no Border.Style DESTE Border: com Descendants,
        // os Borders ancestrais (cartão e separador) também casavam por
        // conter a pílula dentro deles — foi o vermelho do run 50941668084
        // ("Sequence contains more than one matching element").
        XElement pilula = pagina.Descendants(Xaml + "Border")
            .Single(e => e.Elements(Xaml + "Border.Style")
                .Elements(Xaml + "Style")
                .Any(s => Attr(s, "BasedOn") == "{StaticResource StatePillOk}"));
        XElement estilo = pilula.Elements(Xaml + "Border.Style")
            .Elements(Xaml + "Style").Single();
        // Fiscal 1001 D2: BasedOn por igualdade exata (acima), o setter
        // Collapsed como FILHO DIRETO do Style (mover para dentro de uma
        // trigger deixava a pílula nascendo visível) e a pílula ancorada
        // na linha do template. Emenda declarada da MF-MONOGRAMA-APPS:
        // o ladrilho do monograma entrou como coluna 1 e a pílula foi
        // para a coluna 3 do Grid da linha (0,1,2,3).
        Assert.Equal("3", Attr(pilula, "Grid.Column"));
        Assert.Contains(pilula.Ancestors(Xaml + "Border"),
            b => Attr(b, "BorderThickness") == "0,1,0,0");
        // Fiscal 1001 rodada 2 (D2): atributo + ancestral não bastam —
        // dentro de um StackPanel o Grid.Column vira inerte e a pílula
        // sairia da coluna do selo com a guarda verde. Pai estrutural:
        // o Grid filho direto do Border da linha.
        XElement grade = pilula.Parent!;
        Assert.Equal(Xaml + "Grid", grade.Name);
        Assert.Equal("0,1,0,0",
            Attr(grade.Parent!, "BorderThickness"));
        Assert.Contains(estilo.Elements(Xaml + "Setter"),
            s => Attr(s, "Property") == "Visibility"
                && Attr(s, "Value") == "Collapsed");
        XElement gatilho = estilo.Descendants(Xaml + "DataTrigger").Single();
        Assert.Equal("{Binding Installed}", Attr(gatilho, "Binding"));
        Assert.Equal("True", Attr(gatilho, "Value"));
        Assert.Contains(gatilho.Elements(Xaml + "Setter"),
            s => Attr(s, "Property") == "Visibility"
                && Attr(s, "Value") == "Visible");
        Assert.Single(pilula.Descendants(Xaml + "Border"),
            b => Attr(b, "Style") == "{StaticResource StatePillDotOk}");
        Assert.Single(pilula.Descendants(Xaml + "TextBlock"),
            t => Attr(t, "Style") == "{StaticResource StatePillText}"
                && Attr(t, "Text") == "INSTALADO");
    }

    [Fact]
    public void CaixaSentenca_TambemNoCodigoENasRegras()
    {
        // D-S14-3: a caixa alta voltava no primeiro clique — os dois
        // SetActionState e a frase de InitialStatus fazem parte da
        // forma do botão, não só o XAML de nascença.
        string apps = Codigo("MainWindow.Apps.cs");
        Assert.Equal(2, apps.Split("SetActionState(BtnAppsInstall,")
            .Length - 1);
        // Fiscal 1001 D1: as DUAS chamadas pinadas por inteiro, com o
        // booleano — trocar true↔false entre elas ou degradar uma só
        // para sinônimo em caixa-sentença agora fica vermelho.
        const string chamadaTrue =
            "SetActionState(BtnAppsInstall, true, \"Instalar selecionados\", \"Instalar selecionados aplicativos\", \"Parar\", \"Parar instalação de aplicativos\")";
        const string chamadaFalse =
            "SetActionState(BtnAppsInstall, false, \"Instalar selecionados\", \"Instalar selecionados aplicativos\", \"Parar\", \"Parar instalação de aplicativos\")";
        Assert.Contains(chamadaTrue, apps);
        Assert.Contains(chamadaFalse, apps);
        // Fiscal 1001 rodada 2 (D1): existência não basta — a TROCA
        // CRUZADA true↔false mantinha as duas cadeias e a contagem.
        // A ordem é da forma: true abre a instalação, false restaura.
        Assert.True(apps.IndexOf(chamadaTrue, StringComparison.Ordinal)
            < apps.IndexOf(chamadaFalse, StringComparison.Ordinal),
            "SetActionState: a chamada true (abertura) precede a false (restauração)");
        // E o nome "Parando…" é único e mora no ramo do _appsBusy,
        // não em qualquer lugar do arquivo.
        const string setNameParando =
            "AutomationProperties.SetName(BtnAppsInstall, \"Parando instalação de aplicativos\")";
        Assert.Equal(1, apps.Split(setNameParando).Length - 1);
        int ramoBusy = apps.IndexOf("if (_appsBusy)", StringComparison.Ordinal);
        int fimRamo = apps.IndexOf("return;", ramoBusy, StringComparison.Ordinal);
        Assert.True(ramoBusy >= 0 && fimRamo > ramoBusy,
            "ramo if (_appsBusy) com return não encontrado em MainWindow.Apps.cs");
        Assert.Contains(setNameParando,
            apps.Substring(ramoBusy, fimRamo - ramoBusy));
        Assert.DoesNotContain("INSTALAR SELECIONADOS", apps);
        Assert.DoesNotContain("PARANDO", apps);
        Assert.DoesNotContain("\"PARAR\"", apps);

        string regras = Codigo("AppsSelectionRules.cs");
        Assert.Contains("clique em Instalar selecionados.", regras);
        Assert.DoesNotContain("INSTALAR SELECIONADOS", regras);
    }
}
