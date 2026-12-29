using System.Xml.Linq;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Onda 1, PR2 (recomposição espacial da Visão geral — mockup
/// visao-geral-A do estudo de design 2026-12-24): a primeira linha
/// da página é veredito (1/3) ao lado do gráfico-herói de
/// temperatura (2/3), dentro da DashChartRow (o nome fica porque o
/// code-behind alterna a Visibility da linha no modo Low); os
/// quatro cartões de leitura vêm depois; e a linha do meio
/// (DashMidRow) abriga o Desempenho (coluna 0) ao lado dos
/// componentes (coluna 2). Nenhum nome, handler ou leitura muda —
/// só a posição dos blocos.
/// </summary>
public sealed class Onda1RecomposicaoGuardTests
{
    private static readonly XNamespace X =
        "http://schemas.microsoft.com/winfx/2006/xaml";

    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static XElement Janela() => XElement.Parse(
        File.ReadAllText(Path.Combine(Raiz, "MainWindow.xaml")));

    private static XElement PaginaDash(XElement janela) => janela
        .Descendants()
        .Single(e => e.Attribute(X + "Name")?.Value == "PageDash");

    private static XElement PorNome(XElement raiz, string nome) => raiz
        .Descendants()
        .Single(e => e.Attribute(X + "Name")?.Value == nome);

    [Fact]
    public void Topo_VereditoNaColunaZero()
    {
        var pagina = PaginaDash(Janela());
        var topo = PorNome(pagina, "DashChartRow");
        // O Grid do veredito é o pai direto da sombra irmã do cartão.
        var gridVeredito = PorNome(topo, "DashVerdictCardShadow").Parent;
        Assert.NotNull(gridVeredito);
        Assert.Equal("0", gridVeredito!.Attribute("Grid.Column")?.Value ?? "0");
        Assert.Contains("DashVerdictCard", gridVeredito.ToString());
    }

    [Fact]
    public void Topo_GraficoNaColunaDois_SemPlacar()
    {
        var pagina = PaginaDash(Janela());
        var topo = PorNome(pagina, "DashChartRow");
        var cartaoGrafico = topo.Elements()
            .Single(e => e.Name.LocalName == "ContentControl");
        Assert.Equal("2", cartaoGrafico.Attribute("Grid.Column")?.Value);
        Assert.Contains("DashChart", cartaoGrafico.ToString());
        Assert.DoesNotContain("DashScoreCard", topo.ToString());
    }

    [Fact]
    public void Ordem_TopoDepoisCartoesDepoisMeio()
    {
        string xaml = PaginaDash(Janela()).ToString();
        int topo = xaml.IndexOf("DashChartRow", StringComparison.Ordinal);
        int cartoes = xaml.IndexOf("DashLiveRow", StringComparison.Ordinal);
        int meio = xaml.IndexOf("DashMidRow", StringComparison.Ordinal);
        Assert.True(topo >= 0 && cartoes > topo && meio > cartoes,
            "ordem: topo, cartões de leitura, linha do meio");
    }

    [Fact]
    public void Meio_DesempenhoEComponentes()
    {
        var pagina = PaginaDash(Janela());
        var meio = PorNome(pagina, "DashMidRow");
        Assert.Equal("0", PorNome(meio, "DashScoreCard")
            .Attribute("Grid.Column")?.Value);
        Assert.Equal("2", PorNome(meio, "DashComponentsCard")
            .Attribute("Grid.Column")?.Value);
    }
}
