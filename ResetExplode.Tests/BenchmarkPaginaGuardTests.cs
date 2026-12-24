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

    // Cartão da casa nesta página, nas DUAS formas vigentes: o
    // Border no GlassCard (camada secundária) e, desde a camada de
    // sofisticação do rodízio de 2026-12-23, o ContentControl no
    // ElevatedCardFrame (cartões principais dos painéis). As
    // guardas de respiro abaixo valem para as duas formas — o que
    // elas vigiam é o respiro do cartão, não o tipo do elemento.
    private static bool EhCartaoDaCasa(XElement e) =>
        (e.Name == Xaml + "Border" && Estilo(e).Contains("GlassCard"))
        || (e.Name == Xaml + "ContentControl" && Estilo(e).Contains("ElevatedCardFrame"));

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
            // O painel nomeado é o WrapPanel interno do trilho único…
            Assert.Equal("WrapPanel", painel.Name.LocalName); // Rodízio 2026-12-23 (defeito 1): hospedeiro quebrável, nunca StackPanel que corta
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
    public void Seletores_IdentidadeDas31OpcoesPreservada()
    {
        // Correção do veto do Fiscal 1001 (rodada 1): a conversão para
        // SegItem não pode trocar Tag, perder o IsChecked padrão nem
        // soltar o handler Checked — CheckedTag e a troca de painéis
        // dependem disso em runtime. Tabela = estado da base (main
        // 84dfba4), opção por opção, na ordem.
        var esperado = new Dictionary<string, (string Grupo, string Tag, string Marcado, string Handler)[]>
        {
            ["BenchTestPanel"] = new[]
            {
                ("BenchTest", "render", "True", "BenchTest_Checked"),
                ("BenchTest", "gpu", "", "BenchTest_Checked"),
                ("BenchTest", "rt", "", "BenchTest_Checked"),
                ("BenchTest", "sim", "", "BenchTest_Checked"),
                ("BenchTest", "mem", "", "BenchTest_Checked"),
                ("BenchTest", "disk", "", "BenchTest_Checked"),
            },
            ["BenchModePanel"] = new[]
            {
                ("BenchMode", "mt", "", ""), ("BenchMode", "st", "", ""),
                ("BenchMode", "both", "True", ""),
            },
            ["BenchDurationPanel"] = new[]
            {
                ("BenchDur", "0", "True", ""), ("BenchDur", "10", "", ""),
            },
            ["GbResPanel"] = new[]
            {
                ("GbRes", "1920x1080", "True", ""), ("GbRes", "2560x1440", "", ""),
                ("GbRes", "3840x2160", "", ""),
            },
            ["GbDurPanel"] = new[] { ("GbDur", "30", "", ""), ("GbDur", "60", "True", "") },
            ["RtResPanel"] = new[]
            {
                ("RtRes", "1920x1080", "", ""), ("RtRes", "2560x1440", "True", ""),
                ("RtRes", "3840x2160", "", ""),
            },
            ["RtPresetPanel"] = new[]
            {
                ("RtPreset", "normal", "", ""), ("RtPreset", "alta", "True", ""),
                ("RtPreset", "extrema", "", ""),
            },
            ["RtModePanel"] = new[] { ("RtMode", "std", "True", ""), ("RtMode", "quick", "", "") },
            ["SimDurPanel"] = new[] { ("SimDur", "20", "True", ""), ("SimDur", "60", "", "") },
            ["DiskSizePanel"] = new[]
            {
                ("DiskSize", "512", "", ""), ("DiskSize", "1024", "True", ""),
                ("DiskSize", "4096", "", ""),
            },
            ["DiskScanPanel"] = new[] { ("DiskScan", "quick", "True", ""), ("DiskScan", "full", "", "") },
        };
        var pagina = Pagina();
        int total = 0;
        foreach ((string grupo, var itens) in esperado)
        {
            var painel = PorNome(pagina, grupo);
            var atuais = painel.Elements(Xaml + "RadioButton")
                .Select(o => (o.Attribute("GroupName")?.Value ?? "",
                              o.Attribute("Tag")?.Value ?? "",
                              o.Attribute("IsChecked")?.Value ?? "",
                              o.Attribute("Checked")?.Value ?? ""))
                .ToList();
            Assert.Equal(itens.Length, atuais.Count);
            for (int i = 0; i < itens.Length; i++)
                Assert.Equal(itens[i], atuais[i]);
            total += atuais.Count;
        }
        Assert.Equal(31, total);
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
        (string Nome, string Conteudo, string Acessivel)[] botoes =
        {
            ("BtnBench", "Iniciar", "Iniciar benchmark de CPU"),
            ("BtnGpuBench", "Iniciar", "Iniciar benchmark de GPU"),
            ("BtnRtBench", "Iniciar", "Iniciar benchmark de ray tracing"),
            ("BtnSimBench", "Iniciar", "Iniciar simulação de jogo"),
            ("BtnMemBench", "Iniciar", "Iniciar benchmark de memória"),
            ("BtnDiskBench", "Iniciar", "Iniciar benchmark de disco"),
            ("BtnDiskScan", "Verificar", "Verificar superfície do disco"),
        };
        foreach ((string nome, string conteudo, string acessivelEsperado) in botoes)
        {
            var botao = PorNome(pagina, nome);
            Assert.Equal(conteudo, botao.Attribute("Content")?.Value);
            // Nome acessível EXATO (correção D3 do Fiscal 1001):
            // StartsWith deixava o nome encurtado passar verde.
            Assert.Equal(acessivelEsperado,
                botao.Attribute("AutomationProperties.Name")?.Value);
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
        // Desde a camada de sofisticação (rodízio de 2026-12-23) o
        // cartão da cena é o cartão ELEVADO (ContentControl): a
        // guarda procura o primeiro cartão da casa filho do painel,
        // nas duas formas — o fato vigiado é o padding de painel.
        foreach (string painel in new[] { "BenchPanelRender", "BenchPanelSim" })
        {
            var cena = PorNome(pagina, painel).Elements().First(EhCartaoDaCasa);
            Assert.Equal("24", cena.Attribute("Padding")?.Value);
        }
        // Todo cartão da casa na página com margem declarada usa o
        // respiro 24 (correção do veto: proibir só o "12" deixava a
        // mutação 24→16 passar verde). A contagem cobre as duas
        // formas do cartão (EhCartaoDaCasa): os 13 cartões com
        // margem são hoje os elevados dos painéis.
        var comMargem = pagina.Descendants()
            .Where(b => EhCartaoDaCasa(b) && b.Attribute("Margin") != null)
            .ToList();
        Assert.NotEmpty(comMargem);
        // Contagem exata (resíduo da rodada 2 do Fiscal): apagar a
        // margem de um cartão também tem que reprovar — são 13.
        Assert.Equal(13, comMargem.Count);
        Assert.All(comMargem, b => Assert.Equal("0,0,0,24", b.Attribute("Margin")?.Value));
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
    [InlineData("Concluído em 01:23", "Ok", "Concluído")]
    [InlineData("Falhou", "Error", "Falhou")]
    [InlineData("Cancelado", "Warn", "Cancelado")]
    [InlineData("Vários núcleos · 45%", "Neutral", "Rodando")]
    [InlineData("Pronto", "Neutral", "Pronto")]
    [InlineData(null, "Neutral", "Pronto")]
    [InlineData("", "Neutral", "Pronto")]
    public void Status_TomETextoDaPilula(string? status, string tom, string texto)
    {
        // Tom comparado por nome: o enum é interno e a assinatura
        // pública da teoria não pode expô-lo (CS0051).
        Assert.Equal(tom, BenchCpuPresentation.StatusKindFor(status).ToString());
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
        // O helper resolve o tom pela função pura e aplica fundo+ponto
        // com o pareamento EXATO tom→estilo (correção D1 do Fiscal
        // 1001: trocar os ramos Error↔Ok tem que reprovar).
        Assert.Contains("BenchCpuPresentation.StatusKindFor(status)", codigo);
        Assert.Contains("BenchCpuPresentation.StatusKind.Error => (\"StatePillError\", \"StatePillDotError\")", codigo);
        Assert.Contains("BenchCpuPresentation.StatusKind.Ok => (\"StatePillOk\", \"StatePillDotOk\")", codigo);
        Assert.Contains("BenchCpuPresentation.StatusKind.Warn => (\"StatePillWarn\", \"StatePillDotWarn\")", codigo);
        Assert.Contains("_ => (\"StatePillNeutral\", \"StatePillDotNeutral\")", codigo);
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
        Assert.Contains("\"BtnRtBench\" => (\"Iniciar\", \"Iniciar benchmark de ray tracing\"", codigo);
        Assert.Contains("\"BtnSimBench\" => (\"Iniciar\", \"Iniciar simulação de jogo\"", codigo);
        Assert.Contains("\"BtnMemBench\" => (\"Iniciar\", \"Iniciar benchmark de memória\"", codigo);
        Assert.Contains("\"BtnDiskBench\" => (\"Iniciar\", \"Iniciar benchmark de disco\"", codigo);
        Assert.Contains("\"BtnDiskScan\" => (\"Verificar\", \"Verificar superfície do disco\"", codigo);
        Assert.DoesNotContain("\"INICIAR benchmark", codigo);
        Assert.DoesNotContain("\"VERIFICAR superfície", codigo);
        // O repouso do BtnDiskScan volta como Outline (não primário):
        // o SetGameBenchRunning escolhe o estilo de repouso por botão.
        Assert.Contains("\"BtnDiskScan\" => \"OutlineButton\"", codigo);
    }
}
