using System.Globalization;
using System.Xml.Linq;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Frente VISÃO GERAL da Onda Excelência Visual (ficha 1, §2 + §0):
/// herói, cartões de leitura, gráfico e benchmark da PageDash contra
/// o mockup Mac aprovado (visao-geral-mac.html, valores medidos na
/// ficha). Guarda-primeiro: cada fato abaixo reprova o estado medido
/// na ficha e só passa com a correção da frente. Itens já conformes
/// pela fundação (raio 14 dos cartões, chip 12.5, desenho do gráfico,
/// barra do disco âmbar no código) NÃO são re-afirmados aqui — a
/// evidência deles está registrada na PR da frente.
/// </summary>
public sealed class VisaoGeralExcelenciaTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2006/xaml";

    private static XDocument Janela() =>
        XDocument.Load(Path.Combine(Raiz, "MainWindow.xaml"));

    private static XElement PaginaDash(XDocument janela) =>
        janela.Descendants(Xaml + "ScrollViewer")
            .Single(e => e.Attribute(X + "Name")?.Value == "PageDash");

    private static XElement PorNome(XElement raiz, string nome) =>
        raiz.Descendants()
            .Single(e => e.Attribute(X + "Name")?.Value == nome);

    private static string Codigo(string arquivo) =>
        File.ReadAllText(Path.Combine(Raiz, arquivo));

    private static string Bloco(string codigo, string inicio, string fim)
    {
        int i = codigo.IndexOf(inicio, StringComparison.Ordinal);
        Assert.True(i >= 0, $"trecho não encontrado: {inicio}");
        int j = codigo.IndexOf(fim, i, StringComparison.Ordinal);
        Assert.True(j > i, $"fim do trecho não encontrado: {fim}");
        return codigo[i..j];
    }

    [Fact]
    public void Heroi_SombraEhADaReferencia_18x44()
    {
        var pagina = PaginaDash(Janela());
        var sombra = PorNome(pagina, "DashVerdictCardShadow");
        var efeito = sombra.Descendants(Xaml + "DropShadowEffect").Single();
        // Ficha §2: sombra 0 18px 44px rgba(0,0,0,.35) — o medido era
        // Blur 24 / Depth 8 (herói "chapado").
        Assert.Equal("44", efeito.Attribute("BlurRadius")?.Value);
        Assert.Equal("18", efeito.Attribute("ShadowDepth")?.Value);
        Assert.Equal("0.35", efeito.Attribute("Opacity")?.Value);
    }

    [Fact]
    public void Heroi_PilulaNeutraUsaFundoDeDezPorCento()
    {
        var pagina = PaginaDash(Janela());
        var pilula = PorNome(pagina, "DashVerdictPill");
        // Ficha §2: pílula neutra em rgba(255,255,255,.10) — o token
        // PillNeutralSoft (#1AFFFFFF); o medido era GlassFloating (8%).
        Assert.Equal("{DynamicResource PillNeutralSoft}",
            pilula.Attribute("Background")?.Value);
        string dash = Codigo("MainWindow.Dash.cs");
        string metodo = Bloco(dash, "private void SetVerdictPill(", "private void UpdateDashScores()");
        Assert.Contains("FindResource(\"PillNeutralSoft\")", metodo);
        Assert.DoesNotContain("FindResource(\"GlassFloating\")", metodo);
    }

    [Fact]
    public void Heroi_PrimarioTemIconeDeEscudoDe16()
    {
        var pagina = PaginaDash(Janela());
        var botao = PorNome(pagina, "BtnDashElevate");
        // Ficha §2: primário com ícone de escudo de 16px antes do texto.
        var icone = botao.Descendants(Xaml + "TextBlock")
            .Single(e => e.Attribute("FontFamily")?.Value == "{StaticResource Icons}");
        Assert.Equal("16", icone.Attribute("FontSize")?.Value);
        Assert.Contains("Elevar e ler os sensores", botao.ToString());
    }

    [Fact]
    public void Heroi_MetaTemMarginTop20()
    {
        var pagina = PaginaDash(Janela());
        var meta = PorNome(pagina, "DashVerdictMeta");
        Assert.Equal("0,20,0,0", meta.Attribute("Margin")?.Value);
    }

    [Fact]
    public void BarrasDeLeitura_TemMarginTop12()
    {
        var pagina = PaginaDash(Janela());
        foreach (string nome in new[] { "DashLiveRamBar", "DashLiveDiskBar" })
        {
            var barra = PorNome(pagina, nome);
            Assert.Equal("6", barra.Attribute("Height")?.Value);
            Assert.Equal("0,12,0,0", barra.Attribute("Margin")?.Value);
        }
    }

    [Fact]
    public void Grafico_LegendaValoresMono12()
    {
        var pagina = PaginaDash(Janela());
        foreach (string nome in new[] { "DashChartValue", "DashChartValue2" })
        {
            var valor = PorNome(pagina, nome);
            Assert.Equal("12", valor.Attribute("FontSize")?.Value);
            Assert.Equal("{StaticResource Mono}", valor.Attribute("FontFamily")?.Value);
        }
    }

    [Fact]
    public void Benchmark_SemDeltaNoCartao()
    {
        var pagina = PaginaDash(Janela());
        // Ficha §2: a referência não tem delta no cartão de benchmark.
        Assert.DoesNotContain("DashScoreDelta", pagina.ToString());
        string dash = Codigo("MainWindow.Dash.cs");
        Assert.DoesNotContain("DashScoreDelta.Text", dash);
    }

    [Fact]
    public void Benchmark_BotaoTemMarginTop20()
    {
        var pagina = PaginaDash(Janela());
        var cartao = PorNome(pagina, "DashScoreCard");
        var botao = cartao.Descendants(Xaml + "Button")
            .Single(e => e.Attribute("Content")?.Value == "Rodar benchmark");
        Assert.Equal("0,20,0,0", botao.Attribute("Margin")?.Value);
    }

    [Fact]
    public void Benchmark_LinhasTemOsNomesDaReferencia()
    {
        var runs = new List<BenchRun>
        {
            new(new DateTime(2026, 12, 13, 14, 5, 0), 21000, 2100, false, "CPU"),
            new(new DateTime(2026, 12, 12, 14, 5, 0), 20000, 2000, false, "CPU"),
        };
        var records = new List<BenchRecord>
        {
            new(new DateTime(2026, 12, 13, 14, 5, 0), "gpu", 500, "500 pts · 120 FPS"),
            new(new DateTime(2026, 12, 13, 14, 5, 0), "sim", 300, "300 pts"),
        };
        var scores = DashSummaryPresentation.BuildScores(
            runs, records, CultureInfo.InvariantCulture);
        // Ficha §2 / mockup: "Render — 1 núcleo", "Render — vários
        // núcleos" e "Estimativa em jogo", com os dados da casa
        // (1 núcleo, vários núcleos e a simulação, nesta ordem).
        Assert.Equal(
            new[] { "Render — 1 núcleo", "Render — vários núcleos", "Estimativa em jogo" },
            scores.Rows.Select(r => r.Key).ToArray());
        Assert.Equal("2,100 pts", scores.Rows[0].Value);
        Assert.Equal("21,000 pts", scores.Rows[1].Value);
        Assert.Equal("300 pts", scores.Rows[2].Value);
    }

    [Fact]
    public void Componentes_LinhaTemRespiroVertical16()
    {
        var pagina = PaginaDash(Janela());
        var componentes = PorNome(pagina, "DashComponents");
        var linha = componentes.Descendants(Xaml + "Border").First();
        // Ficha §2: td com padding vertical 16 (o medido era 11).
        Assert.Equal("0,16", linha.Attribute("Padding")?.Value);
    }
}
