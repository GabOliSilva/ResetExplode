using System.Xml.Linq;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// P1 Sensores (teste de fumaça de Gabriel, 2026-12-21): na página
/// Sensores, os botões EXPANDIR TUDO / RECOLHER TUDO desenham POR CIMA
/// da faixa de filtros (chips Todos/Carga/.../Ventoinhas cortada atrás
/// dos botões). Causa provada no XAML da main bf9b474: a grade da linha 1
/// da página é de célula única — o WrapPanel CategoryChips e o
/// StackPanel dos botões moram na MESMA célula, e o painel alinhado à
/// direita pinta sobre os chips. Estas guardas leem o XAML como XML
/// (comentários não contam), ancoradas na página PageSensors, e falham
/// por asserção sem a correção: (1) a grade da faixa tem exatamente 2
/// colunas, nesta ordem: "*" (chips, espaço restante) e depois "Auto"
/// (botões, largura própria) — coluna em WPF é posicional, ordem
/// trocada devolve o defeito em outra forma; (2) os filhos diretos da
/// grade são só os chips na coluna 0 e o painel de botões na coluna 1,
/// nenhum com Grid.ColumnSpan; (3) os DOIS botões moram dentro desse
/// painel da coluna 1. Com colunas separadas, sobreposição é
/// impossível por construção.
/// Rodada 2 (veto do Fiscal 1001 na rodada 1): a guarda textual virou
/// estrutural em XML, com ordem/contagem das colunas, os dois botões
/// ancorados e a busca ancorada em PageSensors.
/// </summary>
public sealed class SensoresFaixaGuardTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2006/xaml";

    private static XElement Faixa()
    {
        var doc = XDocument.Load(Path.Combine(Raiz, "MainWindow.xaml"));
        var pagina = doc.Descendants(Xaml + "Grid")
            .Single(e => e.Attribute(X + "Name")?.Value == "PageSensors");
        return pagina.Elements(Xaml + "Grid")
            .Single(e => e.Attribute("Grid.Row")?.Value == "1");
    }

    [Fact]
    public void FaixaSensores_TemDuasColunasNaOrdemCerta()
    {
        var definicoes = Faixa().Elements(Xaml + "Grid.ColumnDefinitions").Single()
            .Elements(Xaml + "ColumnDefinition").ToList();
        Assert.Equal(2, definicoes.Count);
        Assert.Equal("*", definicoes[0].Attribute("Width")?.Value);
        Assert.Equal("Auto", definicoes[1].Attribute("Width")?.Value);
    }

    [Fact]
    public void FaixaSensores_FilhosDiretosUmPorColunaSemSpan()
    {
        var filhos = Faixa().Elements()
            .Where(e => e.Name != Xaml + "Grid.ColumnDefinitions").ToList();
        Assert.Equal(2, filhos.Count);
        var chips = filhos[0];
        Assert.Equal("WrapPanel", chips.Name.LocalName);
        Assert.Equal("CategoryChips", chips.Attribute(X + "Name")?.Value);
        Assert.Equal("0", chips.Attribute("Grid.Column")?.Value);
        var painel = filhos[1];
        Assert.Equal("StackPanel", painel.Name.LocalName);
        Assert.Equal("1", painel.Attribute("Grid.Column")?.Value);
        Assert.All(filhos, f => Assert.Null(f.Attribute("Grid.ColumnSpan")));
    }

    [Fact]
    public void FaixaSensores_DoisBotoesDentroDoPainelDaColunaUm()
    {
        var painel = Faixa().Elements()
            .Single(e => e.Attribute("Grid.Column")?.Value == "1");
        var botoes = painel.Elements(Xaml + "Button")
            .Select(b => b.Attribute(X + "Name")?.Value).ToList();
        Assert.Equal(2, botoes.Count);
        Assert.Contains("BtnSensorExpandAll", botoes);
        Assert.Contains("BtnSensorCollapseAll", botoes);
    }
}
