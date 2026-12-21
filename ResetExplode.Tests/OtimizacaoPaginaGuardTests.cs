using System.Xml.Linq;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Frente S6 (fila D4, ficha-otimiza-o remedida em
/// especificacao-s6-otimizacao.md): a PageOptimize recebe a fundação
/// que as irmãs S1–S5 já ganharam — teto de largura da casa, herói
/// sem cabeçalho duplicado nem título interno extra, barra de 6px,
/// primário na régua, pílulas de estado de verdade (StatePill com
/// ponto e tom), aviso "só leitura" uma única vez, estado vazio
/// desenhado do resultado, marcação quadrada nos programas,
/// interruptor SettingsSwitch à direita nos ajustes e selos
/// separados sem pílula fantasma. Guardas ancoradas no elemento
/// nomeado (molde do Fiscal 1001 nas S4/S5): asserção solta na fatia
/// inteira não basta. Os itens de ordem/nomes das checagens e de
/// nomes amigáveis são da Frente P (#1263) e ficam fora daqui.
/// </summary>
public sealed class OtimizacaoPaginaGuardTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2006/xaml";

    private static XElement Pagina()
    {
        var janela = XDocument.Load(Path.Combine(Raiz, "MainWindow.xaml"));
        return janela.Descendants(Xaml + "ScrollViewer")
            .Single(e => e.Attribute(X + "Name")?.Value == "PageOptimize");
    }

    private static XElement PorNome(XElement raiz, string nome) =>
        raiz.Descendants().Single(e => e.Attribute(X + "Name")?.Value == nome);

    private static string Estilo(XElement e) => e.Attribute("Style")?.Value ?? "";

    [Fact]
    public void Pagina_TetoDeLarguraRespiroEPaddingDaCasa()
    {
        var conteudo = Pagina().Element(Xaml + "StackPanel")!;
        Assert.Equal("32,24,32,40", conteudo.Attribute("Margin")?.Value);
        Assert.Equal("1280", conteudo.Attribute("MaxWidth")?.Value);
        Assert.Equal("Center", conteudo.Attribute("HorizontalAlignment")?.Value);
        // Sem cabeçalho de página duplicado acima do herói (item 4):
        // nenhum H1 vive dentro da PageOptimize.
        Assert.DoesNotContain(Pagina().Descendants(),
            e => Estilo(e).Contains("H1"));
    }

    [Fact]
    public void Heroi_FundoHeroPadding32SemTituloInternoExtra()
    {
        var heroi = PorNome(Pagina(), "OptHeroCard");
        Assert.Equal("32", heroi.Attribute("Padding")?.Value);
        Assert.Contains("CardHero", heroi.Attribute("Background")?.Value ?? "");
        // O título interno "Limpeza de memória" (H2) competia com a
        // headline de estado: nenhum H2 dentro do herói (item 8).
        Assert.DoesNotContain(heroi.Descendants(),
            e => Estilo(e).Contains("H2"));
    }

    [Fact]
    public void Heroi_HeadlineEm700BarraDe6pxRaio999SemLinhaDe28()
    {
        var pagina = Pagina();
        var headline = PorNome(pagina, "OptRamHeadline");
        Assert.Equal("Bold", headline.Attribute("FontWeight")?.Value);
        // A linha extra de números em 28px sobre a barra some (item 10):
        // nenhum FontSize 28 na página e o OptRamText é texto de 15px.
        Assert.DoesNotContain(pagina.Descendants(),
            e => e.Attribute("FontSize")?.Value == "28");
        var ram = PorNome(pagina, "OptRamText");
        Assert.Equal("15", ram.Attribute("FontSize")?.Value);
        // Barra do herói: 6px e raio 999 no Border nomeado (item 11).
        var barra = PorNome(pagina, "OptRamBarBorder");
        Assert.Equal("6", barra.Attribute("Height")?.Value);
        Assert.Equal("999", barra.Attribute("CornerRadius")?.Value);
    }

    [Fact]
    public void Primario_NaReguaDaCasaSemTamanhoLocal()
    {
        var primario = PorNome(Pagina(), "BtnOptimize");
        Assert.Null(primario.Attribute("FontSize"));
        Assert.Null(primario.Attribute("Padding"));
        Assert.Contains("PrimaryButton", Estilo(primario));
    }

    [Fact]
    public void Pilulas_HeroiEPerfil_SaoStatePillComPontoETextoDe12()
    {
        var pagina = Pagina();
        var pilulaHeroi = PorNome(pagina, "OptHeroPill");
        Assert.Contains("StatePill", Estilo(pilulaHeroi));
        Assert.Contains(pilulaHeroi.Descendants(),
            e => Estilo(e).Contains("StatePillDot"));
        var textoHeroi = PorNome(pagina, "OptHeroPillText");
        Assert.Contains("StatePillText", Estilo(textoHeroi));
        Assert.Equal("Pronto para otimizar", textoHeroi.Attribute("Text")?.Value);

        var pilulaPerfil = PorNome(pagina, "OptProfilePillBorder");
        Assert.Contains("StatePill", Estilo(pilulaPerfil));
        Assert.Contains(pilulaPerfil.Descendants(),
            e => Estilo(e).Contains("StatePillDot"));
        var textoPerfil = PorNome(pagina, "OptProfilePill");
        Assert.Contains("StatePillText", Estilo(textoPerfil));
    }

    [Fact]
    public void Checagens_AvisoSoLeituraUmaUnicaVez()
    {
        string fatia = Pagina().ToString();
        int vezes = fatia.Split("SÓ LEITURA").Length - 1;
        Assert.Equal(1, vezes);
        // A caixa repetida "(SÓ LEITURA) — nada é alterado…" some:
        // nenhum texto da página carrega esse começo de frase.
        Assert.DoesNotContain(Pagina().Descendants(Xaml + "TextBlock"),
            e => (e.Attribute("Text")?.Value ?? "").StartsWith("(SÓ LEITURA)", StringComparison.Ordinal));
    }

    [Fact]
    public void Checagens_PilulaDaLinha_TemTomPorEstadoComPonto()
    {
        var lista = PorNome(Pagina(), "OptChecksList").ToString();
        // Tom por estado via DataTrigger sobre o StateText da linha
        // (molde S4): os três tons e o ponto tingido estão na fatia
        // da lista, não numa pílula neutra única.
        Assert.Contains("DataTrigger", lista);
        Assert.Contains("PillOkSoft", lista);
        Assert.Contains("PillWarnSoft", lista);
        Assert.Contains("PillNeutralSoft", lista);
        Assert.Contains("StatePillDot", lista);
        Assert.Contains("Binding StateText", lista);
    }

    [Fact]
    public void Resultado_EstadoVazioDesenhadoAntesDaLimpeza()
    {
        var pagina = Pagina();
        var vazio = PorNome(pagina, "OptResultEmpty");
        // Nasce visível (sem Visibility Collapsed): é o estado inicial
        // desenhado no lugar dos ±90px de vazio do item 14.
        Assert.Null(vazio.Attribute("Visibility"));
        Assert.Contains("três blocos", vazio.ToString());
    }

    [Fact]
    public void Heroi_MetaDaMaquinaTemElementoProprio()
    {
        var meta = PorNome(Pagina(), "OptHeroMeta");
        Assert.Equal("TextBlock", meta.Name.LocalName);
    }

    [Fact]
    public void Programas_MarcacaoEhQuadradaNaoInterruptor()
    {
        var lista = PorNome(Pagina(), "OptApps");
        var caixa = lista.Descendants(Xaml + "CheckBox").Single();
        Assert.Contains("SquareCheckBox", Estilo(caixa));
    }

    [Fact]
    public void Ajustes_InterruptorSettingsSwitchNaColunaDaDireita()
    {
        var lista = PorNome(Pagina(), "OptTweaks");
        var caixa = lista.Descendants(Xaml + "CheckBox").Single();
        Assert.Contains("SettingsSwitch", Estilo(caixa));
        Assert.Equal("1", caixa.Attribute("Grid.Column")?.Value);
    }

    [Fact]
    public void Ajustes_SelosSeparadosComVisibilidadePorCondicao_SemBadgeFundido()
    {
        var lista = PorNome(Pagina(), "OptTweaks").ToString();
        Assert.Contains("Binding BadgeAdmin", lista);
        Assert.Contains("Binding BadgeRestart", lista);
        Assert.Contains("Binding NeedsAdmin", lista);
        Assert.Contains("Binding NeedsRestart", lista);
        Assert.Contains("BoolVis", lista);
        // O texto fundido antigo ("{Binding Badge}") não é mais o que
        // a linha desenha: sem ele, linha sem selo não desenha pílula.
        Assert.DoesNotContain("{Binding Badge}", lista);
    }

    [Fact]
    public void Programas_StatusEhCaixaDesenhadaNomeada()
    {
        var caixa = PorNome(Pagina(), "OptAppsStatusBox");
        Assert.Equal("Border", caixa.Name.LocalName);
        Assert.Contains(caixa.Descendants(),
            e => e.Attribute(X + "Name")?.Value == "OptAppsStatus");
    }

    // ---------- comportamento puro (molde do veto da Frente P) ----------

    [Theory]
    [InlineData(true, false, "REQUER ADMINISTRADOR", "")]
    [InlineData(false, true, "", "REQUER REINICIAR")]
    [InlineData(true, true, "REQUER ADMINISTRADOR", "REQUER REINICIAR")]
    [InlineData(false, false, "", "")]
    public void Selos_SeparadosPorCondicao(bool admin, bool restart,
        string esperadoAdmin, string esperadoRestart)
    {
        var ajuste = new Tweak { NeedsAdmin = admin, NeedsRestart = restart };
        Assert.Equal(esperadoAdmin, ajuste.BadgeAdmin);
        Assert.Equal(esperadoRestart, ajuste.BadgeRestart);
    }

    [Theory]
    [InlineData("AMD Ryzen 5 3600", "Radeon RX 570 Series", "5,6 de 16 GB · 35 %",
        "AMD Ryzen 5 3600 · Radeon RX 570 Series · 5,6 de 16 GB · 35 %")]
    [InlineData("", "", "5,6 de 16 GB · 35 %", "5,6 de 16 GB · 35 %")]
    [InlineData("  ", null, "", "")]
    [InlineData(null, null, null, "")]
    public void HeroMeta_JuntaSoPartesPresentes(string? cpu, string? gpu,
        string? ram, string esperado)
    {
        Assert.Equal(esperado, OptimizePresentation.HeroMeta(cpu, gpu, ram));
    }
}
