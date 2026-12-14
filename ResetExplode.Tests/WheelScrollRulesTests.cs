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
    public void AltaResolucao_ResiduoAcumulaNosDoisSentidos()
    {
        // GAB-6: passo de 0,4 px por evento era truncado descendo (nunca
        // saía do lugar) e movia subindo. Com resíduo, três eventos de
        // 0,4 somam 1 px inteiro nos dois sentidos.
        double resto = 0;
        double total = 0;
        for (int i = 0; i < 3; i++)
        {
            (double passo, resto) = WheelScrollRules.AccumulateStep(resto, 0.4);
            total += passo;
        }
        Assert.Equal(1, total);
        Assert.Equal(0.2, resto, precision: 10);

        resto = 0;
        total = 0;
        for (int i = 0; i < 3; i++)
        {
            (double passo, resto) = WheelScrollRules.AccumulateStep(resto, -0.4);
            total += passo;
        }
        Assert.Equal(-1, total);
        Assert.Equal(-0.2, resto, precision: 10);
    }

    [Fact]
    public void Residuo_TrocaDeSentidoDescartaAnterior()
    {
        // Inverter a rodinha não pode andar para o lado errado com o
        // resíduo do sentido anterior.
        (double passo, double resto) = WheelScrollRules.AccumulateStep(0.9, -0.4);
        Assert.Equal(0, passo);
        Assert.Equal(-0.4, resto, precision: 10);
        // Passo inteiro passa direto, sem resíduo.
        (passo, resto) = WheelScrollRules.AccumulateStep(0, 48);
        Assert.Equal(48, passo);
        Assert.Equal(0, resto);
        // Entrada inválida não move nem envenena o resíduo.
        (passo, resto) = WheelScrollRules.AccumulateStep(0.5, double.NaN);
        Assert.Equal(0, passo);
        Assert.Equal(0.5, resto);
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
        Assert.Contains("WheelScrollRules.NewOffset(", wheel);
        Assert.Contains("viewer.ScrollToVerticalOffset(before + step)", wheel);
        Assert.Contains("WheelScrollRules.CanScroll(", wheel);
        Assert.Contains("WheelScrollRules.AccumulateStep(", wheel);
        Assert.Contains("viewer.TemplatedParent is ItemsControl", wheel);
        // Só marca tratado se moveu: alvo interno que absorve sem mover
        // devolve falso e o próximo ancestral assume (GAB-6).
        Assert.Contains("Math.Abs(after - before) < 0.001", wheel);
        Assert.Contains("ViewerUnderPoint(e.GetPosition(this), e.Delta, tried)", wheel);
        // Diagnóstico uma vez por sentido no log local.
        Assert.Contains("AppLog.InfoOnce(\"rodinha\"", wheel);
    }

    [Fact]
    public void ValoresAbsurdos_PresosSemEstourar()
    {
        // GAB-6: descer lançava OverflowException no PC real. Delta e
        // linhas gigantes vindos do sistema/mouse ficam numa faixa sã
        // e o resultado continua dentro do rolável, nos dois sentidos.
        Assert.Equal(1000, WheelScrollRules.NewOffset(
            0, 1000, 600, int.MinValue, int.MaxValue));
        Assert.Equal(0, WheelScrollRules.NewOffset(
            1000, 1000, 600, int.MaxValue, int.MaxValue));
        double desce = WheelScrollRules.NewOffset(0, 100000, 600, -240, 3);
        Assert.Equal(96, desce);
        var (step, _) = WheelScrollRules.AccumulateStep(0, double.MaxValue);
        Assert.True(step <= 100000);
    }
}
