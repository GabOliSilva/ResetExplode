using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Rodinha do mouse (GAB-6): para baixo desce, para cima sobe, presa nas
/// pontas e proporcional em rodinha de alta resolução.
/// </summary>
public sealed class WheelScrollRulesTests
{
    [Fact]
    public void RodinhaParaBaixo_DesceAPagina()
    {
        // Um clique (delta -120), 3 linhas do Windows: 3 x 16 = 48.
        Assert.Equal(48, WheelScrollRules.NewOffset(0, 1000, 600, -120, 3));
        Assert.True(WheelScrollRules.CanScroll(0, 1000, -120));
    }

    [Fact]
    public void RodinhaParaCima_SobeAPagina()
    {
        Assert.Equal(52, WheelScrollRules.NewOffset(100, 1000, 600, 120, 3));
        Assert.True(WheelScrollRules.CanScroll(100, 1000, 120));
    }

    [Fact]
    public void Pontas_PresasSemPassar()
    {
        Assert.Equal(1000, WheelScrollRules.NewOffset(990, 1000, 600, -120, 3));
        Assert.Equal(0, WheelScrollRules.NewOffset(10, 1000, 600, 120, 3));
        Assert.False(WheelScrollRules.CanScroll(1000, 1000, -120));
        Assert.False(WheelScrollRules.CanScroll(0, 1000, 120));
        // Resíduo de arredondamento perto da ponta não prende a rolagem.
        Assert.False(WheelScrollRules.CanScroll(999.8, 1000, -120));
        Assert.False(WheelScrollRules.CanScroll(0.2, 1000, 120));
    }

    [Fact]
    public void AltaResolucao_MoveProporcional()
    {
        // Delta parcial de rodinha suave: um quarto do clique, um quarto
        // do passo, nos dois sentidos.
        Assert.Equal(12, WheelScrollRules.NewOffset(0, 1000, 600, -30, 3));
        Assert.Equal(88, WheelScrollRules.NewOffset(100, 1000, 600, 30, 3));
    }

    [Fact]
    public void ConfiguracaoDoWindows_Respeitada()
    {
        // Linhas configuradas mandam no passo.
        Assert.Equal(80, WheelScrollRules.NewOffset(0, 1000, 600, -120, 5));
        // Negativo é uma página inteira por clique.
        Assert.Equal(600, WheelScrollRules.NewOffset(0, 2000, 600, -120, -1));
        // Zero cai para o padrão de 3 linhas em vez de não rolar.
        Assert.Equal(48, WheelScrollRules.NewOffset(0, 1000, 600, -120, 0));
    }

    [Fact]
    public void ListaEGrade_PassoEmItensNaoEmPixels()
    {
        // Rolagem lógica: deslocamento em itens. Um clique move as 3
        // linhas em itens, não 48 itens.
        Assert.Equal(3, WheelScrollRules.NewOffset(
            0, 100, 10, -120, 3, logicalUnits: true));
        Assert.Equal(7, WheelScrollRules.NewOffset(
            10, 100, 10, 120, 3, logicalUnits: true));
        // Página inteira usa o viewport, que já está em itens.
        Assert.Equal(10, WheelScrollRules.NewOffset(
            0, 100, 10, -120, -1, logicalUnits: true));
    }

    [Fact]
    public void SemRolagemOuDeltaZero_NaoMove()
    {
        Assert.Equal(0, WheelScrollRules.NewOffset(0, 0, 600, -120, 3));
        Assert.Equal(100, WheelScrollRules.NewOffset(100, 1000, 600, 0, 3));
        Assert.False(WheelScrollRules.CanScroll(100, 1000, 0));
        Assert.False(WheelScrollRules.CanScroll(double.NaN, 1000, -120));
        Assert.Equal(0, WheelScrollRules.NewOffset(double.NaN, 1000, 600, -120, 3));
    }

    [Fact]
    public void Janela_LigaARodinhaExplicita()
    {
        // Guarda do defeito real: sem o PreviewMouseWheel na janela e o
        // deslocamento explícito, a página volta a depender só do
        // MouseWheel padrão que não descia (GAB-6).
        string raiz = GuardasContencaoTests.RaizPublica();
        string xaml = File.ReadAllText(Path.Combine(raiz, "MainWindow.xaml"));
        Assert.Contains("PreviewMouseWheel=\"Window_PreviewMouseWheel\"", xaml);
        string wheel = File.ReadAllText(Path.Combine(raiz, "MainWindow.Wheel.cs"));
        Assert.Contains("ScrollToVerticalOffset(WheelScrollRules.NewOffset(", wheel);
        Assert.Contains("WheelScrollRules.CanScroll(", wheel);
        Assert.Contains("viewer.TemplatedParent is ItemsControl", wheel);
    }
}
