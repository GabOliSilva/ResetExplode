using System.Xml.Linq;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Frente S15 da Onda Excelência Visual (ficha de Ajustes remedida
/// contra a main 6fad96b em especificacao-s15-ajustes.md): a página
/// fecha 7 itens — respiro da casa mantendo o teto próprio de 880,
/// respiro 18,13 das linhas, as 4 pílulas na forma da casa
/// (StatePill*/StatePillDot*/StatePillText, com a troca de Style em
/// RefreshSettingsPills no lugar dos pincéis soltos), linha de estado
/// da atualização no degrau 13, rodapé nomeado em 12/Faint e a
/// caixa-sentença do botão de verificar em TODOS os lugares (XAML e
/// os três SetActionState de MainWindow.Update.cs — é no finally que
/// a caixa alta voltava). Guardas ancoradas por elemento nomeado
/// dentro do recorte da PageSettings: presença solta não conta.
/// Fora da frente, nomeado na especificação: #31 (pílula Desktop da
/// Bateria — sinal rigoroso indisponível na página sem custo novo,
/// spec §5.2, D-S15-1), #14 (migração CardFrame, frente própria,
/// D-S15-3), #17 (degrau da casa 15/600, D-S15-4), #26 (gramática
/// D3b da casa, D-S15-2), rótulos de cancelar (padrão transversal,
/// D-S15-5) e a classe C de fundação (#03/#06/#07/#10/#12/#19/#23/#24).
/// </summary>
public sealed class AjustesPaginaGuardTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2006/xaml";

    private static XDocument Janela() =>
        XDocument.Load(Path.Combine(Raiz, "MainWindow.xaml"));

    private static XElement Pagina() =>
        Janela().Descendants(Xaml + "ScrollViewer")
            .Single(e => e.Attribute(X + "Name")?.Value == "PageSettings");

    private static XElement PorNome(XContainer raiz, string nome) =>
        raiz.Descendants()
            .Single(e => e.Attribute(X + "Name")?.Value == nome);

    private static string Attr(XElement e, string nome) =>
        e.Attribute(nome)?.Value ?? "";

    private static string Codigo(string arquivo) =>
        File.ReadAllText(Path.Combine(Raiz, arquivo));

    private static string Corpo(string fonte, string assinatura)
    {
        int i = fonte.IndexOf(assinatura, StringComparison.Ordinal);
        Assert.True(i >= 0, assinatura);
        int abre = fonte.IndexOf('{', i);
        int prof = 0;
        for (int j = abre; j < fonte.Length; j++)
        {
            if (fonte[j] == '{') prof++;
            else if (fonte[j] == '}' && --prof == 0) return fonte[abre..(j + 1)];
        }
        throw new InvalidOperationException(assinatura);
    }

    [Fact]
    public void Pagina_Teto880ERespiroDaCasa()
    {
        XElement painel = Pagina().Descendants(Xaml + "StackPanel").First();
        Assert.Equal("32,24,32,40", Attr(painel, "Margin"));
        Assert.Equal("880", Attr(painel, "MaxWidth"));
        Assert.Equal("Center", Attr(painel, "HorizontalAlignment"));
    }

    [Fact]
    public void Linhas_Respiro18_13EmTodosOsBlocos()
    {
        XElement pagina = Pagina();
        var blocos = pagina.Descendants()
            .Where(e => Attr(e, "Margin") == "18,13,18,13").ToList();
        Assert.Equal(8, blocos.Count);
        Assert.DoesNotContain(pagina.Descendants(),
            e => Attr(e, "Margin") == "18,14,18,14");
    }

    [Fact]
    public void PilulasFixas_OkDaCasaComPontoETexto()
    {
        XElement pagina = Pagina();
        foreach (string nome in new[] { "PillThermal", "PillResource" })
        {
            XElement pilula = PorNome(pagina, nome);
            Assert.Equal(Xaml + "Border", pilula.Name);
            Assert.Equal("{StaticResource StatePillOk}", Attr(pilula, "Style"));
            Assert.True(pilula.Attribute("Background") is null,
                $"{nome} não pode forçar Background local: vale o do StatePillOk");
            Assert.True(pilula.Attribute("CornerRadius") is null,
                $"{nome} não pode forçar CornerRadius local: vale o raio 999 do StatePill");
            Assert.True(pilula.Attribute("Padding") is null,
                $"{nome} não pode forçar Padding local: vale o do StatePill");
            Assert.Single(pilula.Descendants(Xaml + "Border"),
                b => Attr(b, "Style") == "{StaticResource StatePillDotOk}");
            Assert.Single(pilula.Descendants(Xaml + "TextBlock"),
                t => Attr(t, "Style") == "{StaticResource StatePillText}"
                    && Attr(t, "Text") == "Ativo");
        }
    }

    [Fact]
    public void PilulasDinamicas_NascemNeutrasComPontoNomeado()
    {
        XElement pagina = Pagina();
        foreach ((string pilula, string ponto, string texto, string rotulo) in new[]
        {
            ("PillSentinel", "PillSentinelDot", "PillSentinelText", "Desligada"),
            ("PillLow", "PillLowDot", "PillLowText", "Modo completo ativo"),
        })
        {
            XElement borda = PorNome(pagina, pilula);
            Assert.Equal("{StaticResource StatePillNeutral}", Attr(borda, "Style"));
            Assert.True(borda.Attribute("Background") is null,
                $"{pilula} não pode nascer com Background local: vale o do StatePillNeutral");
            XElement pontoEl = PorNome(borda, ponto);
            Assert.Equal("{StaticResource StatePillDotNeutral}", Attr(pontoEl, "Style"));
            XElement textoEl = PorNome(borda, texto);
            Assert.Equal("{StaticResource StatePillText}", Attr(textoEl, "Style"));
            Assert.Equal(rotulo, Attr(textoEl, "Text"));
            Assert.True(textoEl.Attribute("FontSize") is null,
                $"{texto} não pode forçar FontSize local: vale o do StatePillText");
            Assert.True(textoEl.Attribute("Foreground") is null,
                $"{texto} não pode forçar Foreground local: a cor vem do estilo da pílula");
        }
    }

    [Fact]
    public void PilulasDinamicas_RefreshTrocaEstiloNaoPincel()
    {
        string ajudante = Corpo(Codigo("MainWindow.History.cs"),
            "private void RefreshSettingsPills()");
        Assert.Contains("PillSentinel.Style = (Style)FindResource(sentinel ? \"StatePillOk\" : \"StatePillNeutral\")", ajudante);
        Assert.Contains("PillSentinelDot.Style = (Style)FindResource(sentinel ? \"StatePillDotOk\" : \"StatePillDotNeutral\")", ajudante);
        Assert.Contains("PillLow.Style = (Style)FindResource(low ? \"StatePillOk\" : \"StatePillNeutral\")", ajudante);
        Assert.Contains("PillLowDot.Style = (Style)FindResource(low ? \"StatePillDotOk\" : \"StatePillDotNeutral\")", ajudante);
        Assert.DoesNotContain("PillOkSoft", ajudante);
        Assert.DoesNotContain("GlassFloating", ajudante);
        Assert.DoesNotContain(".Background = (Brush)FindResource", ajudante);
        Assert.DoesNotContain(".Foreground = (Brush)FindResource", ajudante);
    }

    [Fact]
    public void LinhaDeEstadoDaAtualizacao_Degrau13()
    {
        XElement pagina = Pagina();
        XElement status = PorNome(pagina, "UpdateStatusText");
        Assert.Equal("13", Attr(status, "FontSize"));
        Assert.Equal("{DynamicResource Muted}", Attr(status, "Foreground"));
        XElement ponto = pagina.Descendants(Xaml + "TextBlock")
            .Single(e => Attr(e, "Text") == "●");
        Assert.Equal("13", Attr(ponto, "FontSize"));
        Assert.Equal("{DynamicResource Success}", Attr(ponto, "Foreground"));
        // O ponto e o status são irmãos no mesmo StackPanel da linha.
        Assert.Same(ponto.Parent, status.Parent);
    }

    [Fact]
    public void Rodape_Nomeado12Faint()
    {
        XElement rodape = PorNome(Pagina(), "SettingsFootNote");
        Assert.Equal("12", Attr(rodape, "FontSize"));
        Assert.Equal("{DynamicResource Faint}", Attr(rodape, "Foreground"));
        Assert.Equal("0,26,0,0", Attr(rodape, "Margin"));
        Assert.Contains("Tudo fica neste PC, sem telemetria externa.",
            Attr(rodape, "Text"));
    }

    [Fact]
    public void Verificar_CaixaSentencaNoXamlENosTresSetActionState()
    {
        XElement botao = PorNome(Pagina(), "BtnCheckUpdate");
        Assert.Equal("Verificar atualização", Attr(botao, "Content"));
        Assert.Equal("{StaticResource OutlineButton}", Attr(botao, "Style"));
        Assert.Equal("BtnCheckUpdate_Click", Attr(botao, "Click"));
        Assert.Equal("Verificar atualização do RESET EXPLODE agora",
            Attr(botao, "AutomationProperties.Name"));

        string upd = Codigo("MainWindow.Update.cs");
        Assert.DoesNotContain("\"VERIFICAR ATUALIZAÇÃO\"", upd);
        Assert.Equal(3, upd.Split("\"Verificar atualização\"").Length - 1);
        // As três ocorrências são o rótulo de repouso de SetActionState
        // do BtnCheckUpdate (abertura, transição p/ download, finally),
        // nesta ordem no arquivo.
        int anterior = -1;
        for (int k = 0; k < 3; k++)
        {
            int pos = upd.IndexOf(
                "SetActionState(BtnCheckUpdate,", anterior + 1,
                StringComparison.Ordinal);
            Assert.True(pos > anterior, "SetActionState(BtnCheckUpdate) #" + k);
            int rotulo = upd.IndexOf("\"Verificar atualização\"",
                pos, StringComparison.Ordinal);
            int seguinte = upd.IndexOf("SetActionState(", pos + 1,
                StringComparison.Ordinal);
            Assert.True(rotulo > pos && (seguinte < 0 || rotulo < seguinte),
                "o rótulo de repouso em caixa-sentença precisa morar na chamada #" + k);
            anterior = pos;
        }
    }
}
