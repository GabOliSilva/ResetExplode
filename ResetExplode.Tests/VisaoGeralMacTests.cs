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
}
