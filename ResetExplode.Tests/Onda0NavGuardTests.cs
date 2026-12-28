using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Onda 0, PR3 (navegação e foco, Direção A "Instrumento" — estudo
/// de design 2026-12-24, síntese seção 5): a navegação lateral troca
/// a pílula em degradê azul da pele Mac (descartada na virada de
/// 2026-12-24) por ELEVAÇÃO de superfície na escada — hover na
/// Superfície 2 (Card), marcado na Superfície 3 (Hover) com
/// SemiBold, texto sempre Fg. O foco tem UMA linguagem só: o
/// FocusRing de acento 2px afastado 2px (PR1); dentro do template,
/// o foco vira elevação de superfície — a borda Fg (segundo sinal,
/// família do anel branco) sai. O recurso NavActiveBrush
/// e seu espelho no ThemeManager saem juntos — degradê na navegação
/// não volta.
/// </summary>
public sealed class Onda0NavGuardTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static string Ler(string arquivo) =>
        File.ReadAllText(Path.Combine(Raiz, arquivo));

    private static string BlocoNavItem(string tema)
    {
        int a = tema.IndexOf("x:Key=\"NavItem\"", StringComparison.Ordinal);
        Assert.True(a >= 0, "estilo NavItem não encontrado");
        int b = tema.IndexOf("</Style>", a, StringComparison.Ordinal);
        return tema[a..b];
    }

    [Fact]
    public void NavItem_SelecaoEhElevacaoDeSuperficie()
    {
        string item = BlocoNavItem(Ler("Theme.xaml"));
        Assert.Contains("Property=\"IsMouseOver\"", item);
        Assert.Contains("Property=\"Background\" Value=\"{DynamicResource Card}\"", item);
        Assert.Contains("Property=\"IsChecked\"", item);
        Assert.Contains("Property=\"Background\" Value=\"{DynamicResource Hover}\"", item);
        Assert.Contains("Property=\"FontWeight\" Value=\"SemiBold\"", item);
    }

    [Fact]
    public void NavItem_SemDegradeSemTextoBranco_FocoEhElevacaoSemBorda()
    {
        string item = BlocoNavItem(Ler("Theme.xaml"));
        Assert.DoesNotContain("NavActiveBrush", item);
        Assert.DoesNotContain("DashOnPrimary", item);
        // O gatilho de foco do template NÃO some (a guarda de
        // acessibilidade da casa exige sinal de foco nos estilos
        // principais): ele muda de natureza — elevação de superfície
        // (Hover), nunca borda. A borda Fg antiga era o segundo
        // sinal da família do anel branco do rodízio.
        Assert.Contains("Property=\"IsKeyboardFocused\"", item);
        Assert.DoesNotContain("BorderBrush", item);
        Assert.DoesNotContain("BorderThickness", item);
    }

    [Fact]
    public void DegradeDaNavegacao_SaiuDoTemaEDoEspelho()
    {
        Assert.DoesNotContain("NavActiveBrush", Ler("Theme.xaml"));
        Assert.DoesNotContain("NavActiveBrush", Ler("ThemeManager.cs"));
    }

    [Fact]
    public void Foco_UmaLinguagemSo_TracoDeAcento2px()
    {
        string tema = Ler("Theme.xaml");
        int a = tema.IndexOf("x:Key=\"FocusRing\"", StringComparison.Ordinal);
        Assert.True(a >= 0, "FocusRing não encontrado");
        string bloco = tema[a..tema.IndexOf("</Style>", a, StringComparison.Ordinal)];
        Assert.Contains("Stroke=\"{DynamicResource Accent}\"", bloco);
        Assert.Contains("StrokeThickness=\"2\"", bloco);
        Assert.Contains("Margin=\"-2\"", bloco);
    }
}
