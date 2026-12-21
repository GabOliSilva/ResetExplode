using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// P1 Sensores (teste de fumaça de Gabriel, 2026-12-21): na página
/// Sensores, os botões EXPANDIR TUDO / RECOLHER TUDO desenham POR CIMA
/// da faixa de filtros (chips Todos/Carga/.../Ventoinhas cortada atrás
/// dos botões). Causa provada no XAML da main bf9b474: a grade da linha 1
/// da página é de célula única — o WrapPanel CategoryChips e o
/// StackPanel dos botões moram na MESMA célula, e o painel alinhado à
/// direita pinta sobre os chips. Estas guardas são estruturais sobre o
/// trecho exato da faixa: compilam contra a main e falham por asserção
/// sem a correção — (1) a grade da faixa tem duas colunas nomeadas
/// (chips com o espaço restante, botões com a largura própria); (2) os
/// chips moram na coluna 0; (3) o painel dos botões mora na coluna 1.
/// Com colunas separadas, sobreposição é impossível por construção.
/// </summary>
public sealed class SensoresFaixaGuardTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static string Fonte(string rel) =>
        File.ReadAllText(Path.Combine(Raiz, rel)).Replace("\r\n", "\n");

    private static string FaixaSensores()
    {
        string xaml = Fonte("MainWindow.xaml");
        int inicio = xaml.IndexOf("<Grid Grid.Row=\"1\" Margin=\"0,0,0,16\">", StringComparison.Ordinal);
        Assert.True(inicio >= 0, "grade da faixa de filtros dos Sensores não encontrada");
        int fim = xaml.IndexOf("<ScrollViewer Grid.Row=\"2\"", inicio, StringComparison.Ordinal);
        Assert.True(fim > inicio, "fim da faixa de filtros dos Sensores não encontrado");
        return xaml[inicio..fim];
    }

    [Fact]
    public void FaixaSensores_TemDuasColunasNomeadas()
    {
        string faixa = FaixaSensores();
        Assert.Contains("<Grid.ColumnDefinitions>", faixa);
        Assert.Contains("<ColumnDefinition Width=\"*\"/>", faixa);
        Assert.Contains("<ColumnDefinition Width=\"Auto\"/>", faixa);
    }

    [Fact]
    public void FaixaSensores_ChipsNaColunaZero()
    {
        string faixa = FaixaSensores();
        int chips = faixa.IndexOf("x:Name=\"CategoryChips\"", StringComparison.Ordinal);
        Assert.True(chips >= 0, "WrapPanel CategoryChips não encontrado na faixa");
        int abre = faixa.LastIndexOf("<WrapPanel", chips);
        int fecha = faixa.IndexOf("/>", chips, StringComparison.Ordinal);
        Assert.True(abre >= 0 && fecha > chips, "tag do CategoryChips não delimitada");
        string tag = faixa[abre..(fecha + 2)];
        Assert.Contains("Grid.Column=\"0\"", tag);
    }

    [Fact]
    public void FaixaSensores_BotoesNaColunaUm()
    {
        string faixa = FaixaSensores();
        int botao = faixa.IndexOf("x:Name=\"BtnSensorExpandAll\"", StringComparison.Ordinal);
        Assert.True(botao >= 0, "BtnSensorExpandAll não encontrado na faixa");
        int abre = faixa.LastIndexOf("<StackPanel", botao);
        Assert.True(abre >= 0, "StackPanel dos botões não encontrado na faixa");
        int fechaTag = faixa.IndexOf(">", abre, StringComparison.Ordinal);
        Assert.True(fechaTag > abre && fechaTag < botao, "tag do StackPanel dos botões não delimitada");
        string tag = faixa[abre..(fechaTag + 1)];
        Assert.Contains("Grid.Column=\"1\"", tag);
    }
}
