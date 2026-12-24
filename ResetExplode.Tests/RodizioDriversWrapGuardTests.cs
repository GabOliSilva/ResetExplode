using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Rodízio de 2026-12-23, defeito 8 (página Drivers, capturas do
/// Gabriel em janela menor): as linhas do checklist do preparo do
/// DDU cortavam na lateral direita — a frase "...escolher só GPU e
/// a marca certa sem mexer nas opções" sumia da tela.
/// Causa: os itens são CheckBox DduCheck1..5 com o estilo
/// SquareCheckBox, cujo modelo (Theme.xaml) hospedava o conteúdo
/// num StackPanel HORIZONTAL com um ContentPresenter comum, sem
/// TextBlock.TextWrapping. StackPanel horizontal mede o conteúdo
/// com largura infinita → o texto nunca quebra; em janela menor
/// ele vaza do cartão e é cortado (a página rola só na vertical).
/// Os textos vizinhos do mesmo cartão (DduWhen/DduNotOurs/
/// DduSteps) são TextBlock com Wrap explícito — por isso só o
/// checklist cortava.
/// Correção na base (precedente dos defeitos 1 e 6): o modelo do
/// SquareCheckBox passa a um Grid de duas colunas (caixa Auto +
/// conteúdo em coluna estrela) e o estilo ganha um ContentTemplate
/// cujo TextBlock tem Wrap — texto longo de qualquer CheckBox da
/// casa quebra de linha em qualquer largura, sem corte e sem
/// rolagem horizontal. (A 1ª forma tentada, TextBlock.TextWrapping
/// como propriedade anexada no ContentPresenter, não compila:
/// MC3015 — TextWrapping não é propriedade anexada; o
/// ContentTemplate é o caminho válido.)
/// </summary>
public sealed class RodizioDriversWrapGuardTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static string Fonte(string rel) =>
        File.ReadAllText(Path.Combine(Raiz, rel)).Replace("\r\n", "\n");

    private static string Bloco(string fonte, string inicio)
    {
        int i = fonte.IndexOf(inicio, StringComparison.Ordinal);
        Assert.True(i >= 0, inicio);
        int fim = fonte.IndexOf("</Style>", i, StringComparison.Ordinal);
        Assert.True(fim > i, inicio);
        return fonte[i..(fim + "</Style>".Length)];
    }

    private static string Modelo() =>
        Bloco(Fonte("Theme.xaml"), "<Style x:Key=\"SquareCheckBox\"");

    [Fact]
    public void Modelo_ConteudoEmColunaEstrela()
    {
        // Sem coluna estrela o conteúdo é medido com largura
        // infinita e nunca quebra — é o corte da captura.
        string bloco = Modelo();
        Assert.Contains("<ColumnDefinition Width=\"Auto\"/>", bloco);
        Assert.Contains("<ColumnDefinition Width=\"*\"/>", bloco);
        Assert.Contains("Grid.Column=\"1\"", bloco);
    }

    [Fact]
    public void Modelo_ContentTemplateQuebraTexto()
    {
        // O texto do conteúdo nasce num TextBlock com Wrap via
        // ContentTemplate do estilo — o apresentador comum não
        // quebra texto e TextBlock.TextWrapping não é propriedade
        // anexada utilizável nele (MC3015).
        string bloco = Modelo();
        Assert.Contains("<Setter Property=\"ContentTemplate\">", bloco);
        Assert.Contains("<TextBlock Text=\"{Binding}\" TextWrapping=\"Wrap\"/>", bloco);
    }

    [Fact]
    public void Modelo_SemStackPanelHorizontal()
    {
        Assert.DoesNotContain(
            "<StackPanel x:Name=\"root\" Orientation=\"Horizontal\"",
            Modelo());
    }

    [Fact]
    public void Modelo_CaixaEMarcaIntactas()
    {
        // Vigia anti-regressão: a caixa de 20x20 e a marca do
        // gesto de marcar não mudam (Frente0FundacaoTests vigia
        // o mesmo contrato pelo outro lado).
        string bloco = Modelo();
        Assert.Contains("Width=\"20\" Height=\"20\"", bloco);
        Assert.Contains("x:Name=\"mark\"", bloco);
        Assert.Contains("x:Name=\"box\"", bloco);
    }
}
