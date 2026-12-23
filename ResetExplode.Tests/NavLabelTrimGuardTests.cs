using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Frente MF-ROTULO-LATERAL (rodízio de 2026-12-22, análise profunda
/// dos prints, 23:57, defeito confirmado nº 3): no print dos Ajustes,
/// o rótulo da lateral aparecia cortado como "Portas e dispositivos
/// seri", sem reticências. Causa provada por medição do XAML: a
/// coluna da lateral tem 278px; descontadas as margens do item
/// NavItem (12+12), as do ContentPresenter (12+12), o ladrilho (24)
/// e a margem do texto (10), sobram ~196px para o rótulo a 14px —
/// "Portas e dispositivos seriais" (29 caracteres) é o único rótulo
/// da navegação que estoura esse espaço, e o TextBlock não declarava
/// TextTrimming, então o corte era seco, sem sinal de continuação.
/// Correção: o rótulo visível vira "Portas seriais" (cabe com folga),
/// o nome completo segue no título da página, no nome de
/// acessibilidade do item e no ToolTip, e o TextBlock declara
/// CharacterEllipsis numa coluna de largura limitada (Grid), para
/// nenhum rótulo futuro voltar a cortar seco.
/// </summary>
public sealed class NavLabelTrimGuardTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static string Fonte(string rel) =>
        File.ReadAllText(Path.Combine(Raiz, rel)).Replace("\r\n", "\n");

    private static string BlocoNavMakerPorts()
    {
        string fonte = Fonte("MainWindow.xaml");
        int i = fonte.IndexOf("x:Name=\"NavMakerPorts\"", StringComparison.Ordinal);
        Assert.True(i >= 0, "NavMakerPorts");
        int fim = fonte.IndexOf("</RadioButton>", i, StringComparison.Ordinal);
        Assert.True(fim > i, "fim do NavMakerPorts");
        return fonte[i..fim];
    }

    [Fact]
    public void RotuloVisivel_CabeNaLateral()
    {
        string bloco = BlocoNavMakerPorts();
        Assert.Contains("Text=\"Portas seriais\"", bloco, StringComparison.Ordinal);
        Assert.DoesNotContain("Text=\"Portas e dispositivos seriais\"",
            bloco, StringComparison.Ordinal);
    }

    [Fact]
    public void Rotulo_ComReticenciasENomeCompletoNoToolTip()
    {
        string bloco = BlocoNavMakerPorts();
        Assert.Contains("TextTrimming=\"CharacterEllipsis\"",
            bloco, StringComparison.Ordinal);
        Assert.Contains("ToolTip=\"Portas e dispositivos seriais\"",
            bloco, StringComparison.Ordinal);
        // A coluna do texto é limitada (segunda coluna do Grid), sem a
        // qual o StackPanel horizontal mede o texto sem limite e a
        // reticência nunca aparece — o corte seco voltaria.
        Assert.Contains("<Grid>", bloco, StringComparison.Ordinal);
        Assert.Contains("<ColumnDefinition Width=\"*\"/>",
            bloco, StringComparison.Ordinal);
    }

    [Fact]
    public void NomeCompleto_PreservadoNaAcessibilidadeENoTituloDaPagina()
    {
        string bloco = BlocoNavMakerPorts();
        Assert.Contains(
            "AutomationProperties.Name=\"Portas e dispositivos seriais\"",
            bloco, StringComparison.Ordinal);
        string fonte = Fonte("MainWindow.xaml");
        Assert.Contains(
            "<TextBlock Text=\"Portas e dispositivos seriais\" Style=\"{StaticResource H1}\"/>",
            fonte, StringComparison.Ordinal);
    }
}
