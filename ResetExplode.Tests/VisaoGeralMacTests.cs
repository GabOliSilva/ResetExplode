using System.Xml.Linq;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Recomposição da Visão geral na pele Mac (composição aprovada por
/// Gabriel em 2026-12-19 18:20, pele congelada às 19:03 —
/// files/design-do-zero/mockups-mac-verdadeiro/visao-geral-mac.html):
/// herói com pílula de estado e linha da máquina, gráfico com título
/// próprio e controles em cápsula, componentes com "Ver todos" e
/// nota de rodapé honesta. A fiação é a de sempre; o que muda é a
/// composição. A guarda N2 da fundação (#1213) vigia os estilos
/// implícitos da janela inteira; aqui, a página inteira fica sob a
/// regra mais estrita: nenhum botão ou chip sem estilo explícito.
/// </summary>
public sealed class VisaoGeralMacTests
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

    [Fact]
    public void Heroi_TemPilulaDeEstadoELinhaDaMaquina()
    {
        var pagina = PaginaDash(Janela());
        var heroi = PorNome(pagina, "DashVerdictCard").ToString();
        Assert.Contains("DashVerdictPill", heroi);
        Assert.Contains("DashVerdictPillText", heroi);
        Assert.Contains("DashVerdictMeta", heroi);
        // A pílula é alimentada pelo mesmo veredito da frase — no
        // sucesso e na falha da coleta contida.
        string codigo = Codigo("MainWindow.Dash.cs");
        Assert.Contains("SetVerdictPill(verdict.Kind)", codigo);
        Assert.Contains("SetVerdictPill(HomeVerdictKind.Unknown)", codigo);
        // A linha da máquina usa os nomes curtos e a RAM instalada.
        Assert.Contains("DashVerdictMeta.Text = memTotal > 0", codigo);
        Assert.Contains("DashOverlayRules.RamModel(memTotal", codigo);
        // Refação Mac (fatia PageDash): o primário da página
        // mora no herói, no handler de elevação existente; o
        // cartão usa o tom próprio e os botões antigos saem.
        Assert.Contains("BtnDashElevate", heroi);
        // Meta do herói no FontSize 12 da spec (D2-6), com Faint.
        var meta = PorNome(pagina, "DashVerdictMeta");
        Assert.Equal("12", meta.Attribute("FontSize")?.Value);
        Assert.Contains("BtnFixCpuSensors_Click", heroi);
        Assert.Contains("CardHero", heroi);
        Assert.Contains("Ver o que falta", heroi);
        Assert.DoesNotContain("Content=\"OTIMIZAR\"", heroi);
        Assert.DoesNotContain("Content=\"PEDIR AJUDA\"", heroi);
    }

    [Fact]
    public void AltoContraste_PrimarioDoHeroiEChipSeguemOParDoSistema()
    {
        // Correção do ALTO 1 da revisão da PR #1233: em alto
        // contraste, DashHeroPrimaryBrush e SegSelectedBrush
        // viram o realce do sistema (Highlight) e o texto sobre
        // eles é o recurso dinâmico DashOnPrimary, que o Resolve
        // mapeia para HighlightText — o par fundo×texto do
        // sistema. Antes, fundo = Window com texto #FFFFFF
        // literal: branco sobre branco no HC claro. Plantado:
        // voltar qualquer fundo HC para system.Window, ou o
        // Foreground para o literal, nasce vermelho aqui.
        // CRLF normalizado: o checkout do Windows entrega CRLF
        // e as asserções de bloco abaixo usam \n.
        string gerente = Codigo("ThemeManager.cs").Replace("\r\n", "\n");
        Assert.Contains("(\"DashOnPrimary\", \"#FFFFFF\", \"#FFFFFF\")", gerente);
        Assert.Contains("(\"DashOnPrimary\", system.HighlightText)", gerente);
        Assert.Contains("res[\"DashHeroPrimaryBrush\"] = IsHighContrast\n"
            + "            ? (Brush)new SolidColorBrush((Color)ColorConverter.ConvertFromString(system.Highlight))", gerente);
        Assert.Contains("res[\"SegSelectedBrush\"] = IsHighContrast\n"
            + "            ? (Brush)new SolidColorBrush((Color)ColorConverter.ConvertFromString(system.Highlight))", gerente);
        Assert.DoesNotContain("ConvertFromString(system.Window))\n"
            + "            : new LinearGradientBrush(\n"
            + "                (Color)ColorConverter.ConvertFromString(\"#2F8CFF\")", gerente);
        // O par resolvido: sem HC, branco; com HC, o HighlightText
        // da paleta fictícia (aqui, branco sobre o Highlight preto).
        var system = new ThemeManager.SystemPalette(
            "#FFFFFF", "#000000", "#000000", "#FFFFFF", "#000000", "#000000");
        var hc = ThemeManager.Resolve(light: false, highContrast: true, system)
            .Where(p => p.Key is string)
            .ToDictionary(p => (string)p.Key, p => p.Hex);
        Assert.Equal("#FFFFFF", hc["DashOnPrimary"]);
        var normal = ThemeManager.Resolve(light: true, highContrast: false, system)
            .Where(p => p.Key is string)
            .ToDictionary(p => (string)p.Key, p => p.Hex);
        Assert.Equal("#FFFFFF", normal["DashOnPrimary"]);
        // Nos estilos, o Foreground dos dois é o recurso dinâmico
        // — nenhum literal #FFFFFF como Foreground neles.
        string tema = Codigo("Theme.xaml");
        int iHeroi = tema.IndexOf("x:Key=\"DashHeroPrimary\"", StringComparison.Ordinal);
        int iHeroiFim = tema.IndexOf("</Style>", iHeroi, StringComparison.Ordinal);
        string heroiEstilo = tema[iHeroi..iHeroiFim];
        Assert.Contains("Foreground\" Value=\"{DynamicResource DashOnPrimary}\"", heroiEstilo);
        Assert.DoesNotContain("Foreground\" Value=\"#FFFFFF\"", heroiEstilo);
        int iChip = tema.IndexOf("x:Key=\"DashSegChip\"", StringComparison.Ordinal);
        int iChipFim = tema.IndexOf("</Style>", iChip, StringComparison.Ordinal);
        string chipEstilo = tema[iChip..iChipFim];
        Assert.Contains("Foreground\" Value=\"{DynamicResource DashOnPrimary}\"", chipEstilo);
        Assert.DoesNotContain("Foreground\" Value=\"#FFFFFF\"", chipEstilo);
    }

    [Fact]
    public void Grafico_TemTituloProprioEControlesEmCapsula()
    {
        var pagina = PaginaDash(Janela());
        var linha = PorNome(pagina, "DashChartRow");
        Assert.Contains("CPU e GPU ao longo do tempo", linha.ToString());
        // Intervalo e métrica moram cada um numa cápsula (Border pai).
        foreach (string painel in new[] { "DashRangePanel", "DashMetricPanel" })
        {
            var el = PorNome(linha, painel);
            Assert.Equal("Border", el.Parent?.Name.LocalName);
        }
        // Os valores atuais do gráfico estão na legenda sob ele.
        string texto = linha.ToString();
        Assert.Contains("DashChartValue", texto);
        Assert.Contains("Atualiza a cada segundo", texto);
    }

    [Fact]
    public void Componentes_TemVerTodosParaAPaginaDeComponentes()
    {
        var pagina = PaginaDash(Janela());
        var cartao = PorNome(pagina, "DashComponentsCard");
        Assert.Contains("Resumo da máquina", cartao.ToString());
        var botao = cartao.Descendants(Xaml + "Button")
            .Single(e => e.Attribute("Tag")?.Value == "PageComponents");
        Assert.Equal("DashGo_Click", botao.Attribute("Click")?.Value);
        Assert.Equal("Ver todos", botao.Attribute("Content")?.Value);
    }

    [Fact]
    public void NotaDeRodape_ExplicaAsLeiturasDaSessao()
    {
        var pagina = PaginaDash(Janela());
        var nota = PorNome(pagina, "DashFootNote");
        Assert.Contains("Leituras ao vivo desta sessão",
            nota.Attribute("Text")?.Value);
    }

    [Fact]
    public void Low_EscondeCartoesDeLeituraENotaDeRodape()
    {
        string janela = Codigo("MainWindow.xaml.cs");
        Assert.Contains(
            "DashLiveRow.Visibility = low ? Visibility.Collapsed : Visibility.Visible",
            janela);
        Assert.Contains(
            "DashFootNote.Visibility = low ? Visibility.Collapsed : Visibility.Visible",
            janela);
    }

    [Fact]
    public void PaginaDash_NenhumBotaoOuChipSemEstiloExplicito()
    {
        var pagina = PaginaDash(Janela());
        foreach (string tipo in new[] { "Button", "RadioButton" })
        {
            var semEstilo = pagina.Descendants(Xaml + tipo)
                .Where(e => e.Attribute("Style") is null)
                .Select(e => e.ToString())
                .ToList();
            Assert.True(semEstilo.Count == 0,
                $"{tipo} sem Style na PageDash: {string.Join(" | ", semEstilo)}");
        }
    }

    [Fact]
    public void PaginaDash_SemTituloDuplicadoEHeadlineEhONivel1()
    {
        var pagina = PaginaDash(Janela());
        string texto = pagina.ToString();
        Assert.DoesNotContain("Style=\"{StaticResource H1}\"", texto);
        Assert.DoesNotContain("Text=\"Visão geral\"", texto);
        var headline = PorNome(pagina, "DashVerdictHeadline");
        Assert.Equal("Level1",
            headline.Attribute("AutomationProperties.HeadingLevel")?.Value);
        var raiz = pagina.Elements(Xaml + "StackPanel").Single();
        Assert.Equal("32,24,32,40", raiz.Attribute("Margin")?.Value);
        Assert.Equal("1280", raiz.Attribute("MaxWidth")?.Value);
    }

    [Fact]
    public void Leituras_ValorEUnidadeSeparados()
    {
        var pagina = PaginaDash(Janela());
        foreach (string nome in new[]
                 { "DashLiveGpuTemp", "DashLiveCpuLoad", "DashLiveRam", "DashLiveDisk" })
        {
            var valor = PorNome(pagina, nome);
            var runs = valor.Elements(Xaml + "Run").ToList();
            Assert.Equal(2, runs.Count);
            Assert.Equal(nome + "Value", runs[0].Attribute(X + "Name")?.Value);
            Assert.Equal(nome + "Unit", runs[1].Attribute(X + "Name")?.Value);
            Assert.Equal("15", runs[1].Attribute("FontSize")?.Value);
        }
        string codigo = Codigo("MainWindow.Dash.cs");
        Assert.Contains("DashLiveGpuTempValue.Text = F(gpuTemp, \"0\", \"\")", codigo);
        Assert.Contains("DashLiveDiskUnit.Text = \"% usado\"", codigo);
    }

    [Fact]
    public void Leituras_PilulasSemBordaComFundoTingido()
    {
        var pagina = PaginaDash(Janela());
        foreach (string nome in new[]
                 { "DashVerdictPill", "DashLiveGpuPill", "DashLiveDiskPill" })
        {
            var pilula = PorNome(pagina, nome);
            Assert.Equal("0", pilula.Attribute("BorderThickness")?.Value);
            Assert.Equal("10,3", pilula.Attribute("Padding")?.Value);
        }
        string codigo = Codigo("MainWindow.Dash.cs");
        Assert.Contains("FindResource(\"PillOkSoft\")", codigo);
        Assert.Contains("FindResource(\"PillWarnSoft\")", codigo);
        // A barra do disco acompanha o estado da pílula.
        Assert.Contains("DashLiveDiskBar.Foreground", codigo);
    }

    [Fact]
    public void Grafico_Altura240_SegmentadoCinza_SemBalao()
    {
        var pagina = PaginaDash(Janela());
        Assert.Equal("240", PorNome(pagina, "DashChart").Attribute("Height")?.Value);
        var linha = PorNome(pagina, "DashChartRow");
        int segChips = linha.Descendants(Xaml + "RadioButton")
            .Count(e => e.Attribute("Style")?.Value == "{StaticResource DashSegChip}");
        Assert.Equal(6, segChips);
        // Rodízio 2026-12-23 (defeito 1): os dois trilhos do gráfico
        // usam o estilo SegTrack (nada de pintura à mão).
        int trilhos = linha.Descendants(Xaml + "Border")
            .Count(e => e.Attribute("Style")?.Value == "{StaticResource SegTrack}");
        Assert.Equal(2, trilhos);
        string codigo = Codigo("MainWindow.Dash.cs");
        Assert.Contains("FindResource(\"ChartCpu\")", codigo);
        Assert.Contains("FindResource(\"ChartGpu\")", codigo);
        Assert.DoesNotContain("BubblePos", codigo);
        Assert.DoesNotContain("bubble", codigo);
    }

    [Fact]
    public void Benchmark_Nota40_SemCaixaDeNomes_BotaoDeVidro()
    {
        var pagina = PaginaDash(Janela());
        string cartao = PorNome(pagina, "DashScoreCard").ToString();
        Assert.Equal("40", PorNome(pagina, "DashScore").Attribute("FontSize")?.Value);
        Assert.DoesNotContain("DashCpuName", cartao);
        Assert.DoesNotContain("DashGpuName", cartao);
        Assert.Contains("DashBenchButton", cartao);
        Assert.Contains("Content=\"Rodar benchmark\"", cartao);
        Assert.Contains("DashScoreRow", cartao);
        string codigo = Codigo("MainWindow.Dash.cs");
        Assert.DoesNotContain("DashCpuName.Text", codigo);
        Assert.DoesNotContain("DashGpuName.Text", codigo);
    }
}
