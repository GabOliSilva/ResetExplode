using System.Xml.Linq;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Frente S7 (fila D4, ficha-benchmark remedida em
/// especificacao-s7-benchmark.md): a PageBench recebe a fundação que
/// as irmãs S1–S6 já ganharam — teto de largura da casa, sem cabeçalho
/// interno duplicado, seletores em segmentado único, barra de 6px,
/// placar de 40px maior que o FPS ao vivo, botões em sentence case,
/// um primário por contexto no painel Disco e pílula de estado do
/// Render com tom por função pura. Guardas ancoradas no elemento
/// nomeado (molde do Fiscal 1001 nas S4–S6). Restantes nomeados na
/// spec: estrutura cena+trilho (#5), linhas do placar (#8), histórico
/// no Meter (#27) e pílula nos demais painéis.
/// </summary>
public sealed class BenchmarkPaginaGuardTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2006/xaml";

    private static XElement Pagina()
    {
        var janela = XDocument.Load(Path.Combine(Raiz, "MainWindow.xaml"));
        return janela.Descendants(Xaml + "Grid")
            .Single(e => e.Attribute(X + "Name")?.Value == "PageBench");
    }

    private static XElement PorNome(XElement raiz, string nome) =>
        raiz.Descendants().Single(e => e.Attribute(X + "Name")?.Value == nome);

    private static string Estilo(XElement e) => e.Attribute("Style")?.Value ?? "";

    private static string Codigo() => File.ReadAllText(Path.Combine(Raiz, "MainWindow.xaml.cs"));

    [Fact]
    public void Pagina_TetoDeLarguraERespiroDaCasa()
    {
        var pagina = Pagina();
        Assert.Equal("32,24,32,40", pagina.Attribute("Margin")?.Value);
        Assert.Equal("1280", pagina.Attribute("MaxWidth")?.Value);
        Assert.Equal("Center", pagina.Attribute("HorizontalAlignment")?.Value);
    }

    [Fact]
    public void Pagina_SemCabecalhoInternoDuplicado_SubtituloPreservado()
    {
        var pagina = Pagina();
        // Sem eyebrow "DESEMPENHO" e sem H1 interno: o título vive só
        // na topbar. O BenchSub fica (muda por teste via código).
        Assert.DoesNotContain(pagina.Descendants(),
            e => Estilo(e).Contains("Eyebrow") || Estilo(e).Contains("H1"));
        Assert.DoesNotContain(pagina.Descendants(Xaml + "TextBlock"),
            e => e.Attribute("Text")?.Value == "DESEMPENHO");
        _ = PorNome(pagina, "BenchSub");
    }

    [Fact]
    public void Seletores_SegmentadoUnicoEmTodosOsGrupos()
    {
        var pagina = Pagina();
        string[] grupos =
        {
            "BenchTestPanel", "BenchModePanel", "BenchDurationPanel",
            "GbResPanel", "GbDurPanel", "RtResPanel", "RtPresetPanel",
            "RtModePanel", "SimDurPanel", "DiskSizePanel", "DiskScanPanel",
        };
        foreach (string grupo in grupos)
        {
            var painel = PorNome(pagina, grupo);
            // O painel nomeado é o StackPanel interno do trilho único…
            Assert.Equal("StackPanel", painel.Name.LocalName);
            Assert.Equal("Horizontal", painel.Attribute("Orientation")?.Value);
            var trilho = painel.Parent!;
            Assert.Equal("Border", trilho.Name.LocalName);
            Assert.Contains("SegTrack", Estilo(trilho));
            // …e cada opção é SegItem, nunca Chip solto.
            var opcoes = painel.Elements(Xaml + "RadioButton").ToList();
            Assert.NotEmpty(opcoes);
            Assert.All(opcoes, o => Assert.Contains("SegItem", Estilo(o)));
        }
        // Nenhum Chip resta na página inteira.
        Assert.DoesNotContain(pagina.Descendants(),
            e => Estilo(e).Contains("Chip"));
    }

    [Fact]
    public void Barras_ProgressoDe6pxEmTodosOsPaineis()
    {
        var pagina = Pagina();
        string[] barras =
        {
            "BenchProgress", "GbProgress", "RtProgress",
            "SimProgress", "MemProgress", "DiskProgress",
        };
        foreach (string barra in barras)
        {
            var el = PorNome(pagina, barra);
            Assert.Equal("6", el.Attribute("Height")?.Value);
            Assert.Contains("ThinProgress", Estilo(el));
        }
    }

    [Fact]
    public void Placar_40pxMaiorQueFpsAoVivo()
    {
        var pagina = Pagina();
        Assert.Equal("40", PorNome(pagina, "BenchMt").Attribute("FontSize")?.Value);
        Assert.Equal("40", PorNome(pagina, "BenchSt").Attribute("FontSize")?.Value);
        Assert.Equal("30", PorNome(pagina, "GbFpsNow").Attribute("FontSize")?.Value);
        Assert.Equal("30", PorNome(pagina, "RtFpsNow").Attribute("FontSize")?.Value);
    }

    [Fact]
    public void Botoes_SentenceCaseENomesAcessiveis()
    {
        var pagina = Pagina();
        (string Nome, string Conteudo)[] botoes =
        {
            ("BtnBench", "Iniciar"), ("BtnGpuBench", "Iniciar"),
            ("BtnRtBench", "Iniciar"), ("BtnSimBench", "Iniciar"),
            ("BtnMemBench", "Iniciar"), ("BtnDiskBench", "Iniciar"),
            ("BtnDiskScan", "Verificar"),
        };
        foreach ((string nome, string conteudo) in botoes)
        {
            var botao = PorNome(pagina, nome);
            Assert.Equal(conteudo, botao.Attribute("Content")?.Value);
            string acessivel = botao.Attribute("AutomationProperties.Name")?.Value ?? "";
            Assert.StartsWith(conteudo, acessivel);
        }
        // Nenhum texto visível da página manda "INICIAR"/"VERIFICAR".
        Assert.DoesNotContain(pagina.Descendants(),
            e => (e.Attribute("Content")?.Value ?? e.Attribute("Text")?.Value ?? "")
                .Contains("INICIAR") || (e.Attribute("Content")?.Value ?? e.Attribute("Text")?.Value ?? "")
                .Contains("VERIFICAR"));
    }

    [Fact]
    public void Disco_UmPrimarioPorContexto()
    {
        var pagina = Pagina();
        var painelDisco = PorNome(pagina, "BenchPanelDisk");
        var primarios = painelDisco.Descendants(Xaml + "Button")
            .Where(b => Estilo(b).Contains("PrimaryButton")).ToList();
        var unico = Assert.Single(primarios);
        Assert.Equal("BtnDiskBench", unico.Attribute(X + "Name")?.Value);
        Assert.Contains("OutlineButton", Estilo(PorNome(pagina, "BtnDiskScan")));
    }

    [Fact]
    public void CartaoDaCena_Padding24ETrilhoComGap24()
    {
        var pagina = Pagina();
        // Cartões da cena (Render e Simulação) com padding de painel.
        foreach (string painel in new[] { "BenchPanelRender", "BenchPanelSim" })
        {
            var cena = PorNome(pagina, painel).Elements(Xaml + "Border").First();
            Assert.Equal("24", cena.Attribute("Padding")?.Value);
        }
        // Nenhum cartão do trilho com gap de 12: o respiro é 24.
        Assert.DoesNotContain(pagina.Descendants(Xaml + "Border"),
            b => Estilo(b).Contains("GlassCard") && b.Attribute("Margin")?.Value == "0,0,0,12");
    }

    [Fact]
    public void Resultado_PilulaDeEstadoDaCasaNoRender()
    {
        var pagina = Pagina();
        var pilula = PorNome(pagina, "BenchStatePill");
        Assert.Contains("StatePillNeutral", Estilo(pilula));
        var ponto = PorNome(pagina, "BenchStatePillDot");
        Assert.Contains("StatePillDotNeutral", Estilo(ponto));
        Assert.Equal(pilula, ponto.Parent?.Parent);
        var texto = PorNome(pagina, "BenchStatePillText");
        Assert.Contains("StatePillText", Estilo(texto));
        Assert.Equal("Pronto", texto.Attribute("Text")?.Value);
        Assert.Equal(pilula, texto.Parent?.Parent);
    }

    [Theory]
    [InlineData("Concluído em 01:23", BenchCpuPresentation.StatusKind.Ok, "Concluído")]
    [InlineData("Falhou", BenchCpuPresentation.StatusKind.Error, "Falhou")]
    [InlineData("Cancelado", BenchCpuPresentation.StatusKind.Warn, "Cancelado")]
    [InlineData("Vários núcleos · 45%", BenchCpuPresentation.StatusKind.Neutral, "Rodando")]
    [InlineData("Pronto", BenchCpuPresentation.StatusKind.Neutral, "Pronto")]
    [InlineData(null, BenchCpuPresentation.StatusKind.Neutral, "Pronto")]
    [InlineData("", BenchCpuPresentation.StatusKind.Neutral, "Pronto")]
    public void Status_TomETextoDaPilula(string? status, BenchCpuPresentation.StatusKind tom, string texto)
    {
        Assert.Equal(tom, BenchCpuPresentation.StatusKindFor(status));
        Assert.Equal(texto, BenchCpuPresentation.StatusPillText(status));
    }

    [Fact]
    public void Fiacao_StatusDoRenderPassaPeloHelperDaPilula()
    {
        string codigo = Codigo();
        // As 4 atribuições do fluxo do Render usam o helper que também
        // pinta a pílula; nenhuma atribuição direta resta nesse fluxo.
        Assert.Contains("SetBenchStatus(\"Falhou\")", codigo);
        Assert.Contains("SetBenchStatus(\"Cancelado\")", codigo);
        Assert.Contains("SetBenchStatus(BenchCpuPresentation.CompletedText(", codigo);
        Assert.Contains("SetBenchStatus(\n                BenchCpuPresentation.StatusText(", codigo.Replace("\r\n", "\n"));
        // A única atribuição direta que resta é a de dentro do helper.
        Assert.Equal(1, codigo.Split("BenchStatus.Text =").Length - 1);
        // O helper resolve o tom pela função pura e aplica fundo+ponto.
        Assert.Contains("BenchCpuPresentation.StatusKindFor(status)", codigo);
        Assert.Contains("BenchStatePill.Style = (Style)FindResource(pilula)", codigo);
        Assert.Contains("BenchStatePillDot.Style = (Style)FindResource(ponto)", codigo);
        Assert.Contains("BenchStatePillText.Text = BenchCpuPresentation.StatusPillText(status)", codigo);
    }

    [Fact]
    public void Fiacao_TextosDeRepousoDosBotoesEmSentenceCase()
    {
        string codigo = Codigo();
        Assert.Contains("SetActionState(BtnBench, true, \"Iniciar\", \"Iniciar benchmark de CPU\", \"PARAR\"", codigo);
        Assert.Contains("SetActionState(BtnBench, false, \"Iniciar\", \"Iniciar benchmark de CPU\", \"PARAR\"", codigo);
        Assert.Contains("\"BtnGpuBench\" => (\"Iniciar\", \"Iniciar benchmark de GPU\"", codigo);
        Assert.Contains("\"BtnDiskScan\" => (\"Verificar\", \"Verificar superfície do disco\"", codigo);
        Assert.DoesNotContain("\"INICIAR benchmark", codigo);
        Assert.DoesNotContain("\"VERIFICAR superfície", codigo);
        // O repouso do BtnDiskScan volta como Outline (não primário):
        // o SetGameBenchRunning escolhe o estilo de repouso por botão.
        Assert.Contains("\"BtnDiskScan\" => \"OutlineButton\"", codigo);
    }
}
