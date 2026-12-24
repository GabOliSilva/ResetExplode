using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Revalidação de 2026-12-24, defeito 2 da revisão das capturas
/// (anel branco): nas abas do Benchmark e no sub-menu "Detalhes do
/// sistema" do Minha máquina, o item selecionado renderiza com um
/// contorno branco oval — cara de círculo rabiscado — destoando do
/// padrão da casa (selecionado = pílula preenchida).
/// Causa com evidência: nos modelos de SegItem e de ListNavItem
/// (Theme.xaml), o gatilho IsKeyboardFocused pinta BorderBrush = Fg
/// (branco) — no SegItem, CornerRadius RadiusPill (999) e espessura
/// 2, e o gatilho é o ÚLTIMO do modelo, por cima do IsChecked. Depois
/// do clique do mouse, o item selecionado segura o foco de teclado
/// (IsKeyboardFocused = true) de forma persistente, e o "segundo
/// sinal" de foco fica desenhado ao redor do item clicado em todas
/// as capturas; o item selecionado por padrão, sem clique
/// ("Render (CPU)"), aparece sem anel — o padrão confirma a causa.
/// Correção: os dois modelos perdem o gatilho de borda branca; o
/// foco de teclado segue perceptível pelo sinal normativo da casa,
/// o FocusVisualStyle FocusRing (acento, camada de adorno, §4.5),
/// que os dois estilos já declaram — acessibilidade preservada.
/// </summary>
public sealed class RevalidacaoAnelSelecaoGuardTests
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

    [Fact]
    public void SegItem_SemGatilhoDeBordaBrancaNoFoco()
    {
        string bloco = Bloco(Fonte("Theme.xaml"), "<Style x:Key=\"SegItem\"");
        Assert.DoesNotContain("IsKeyboardFocused", bloco);
        // A seleção segue limpa: o IsChecked zera a borda do item.
        Assert.Contains(
            "<Setter TargetName=\"b\" Property=\"BorderBrush\" Value=\"Transparent\"/>",
            bloco);
        // Nota: a borda Fg de 1px do IsMouseOver NÃO é o defeito —
        // é o sinal transitório de hover sobre item NÃO selecionado
        // (no selecionado, o IsChecked a zera); o defeito era o
        // anel persistente do foco de teclado sobre o selecionado.
    }

    [Fact]
    public void ListNavItem_SemGatilhoDeBordaBrancaNoFoco()
    {
        string bloco = Bloco(Fonte("Theme.xaml"), "<Style x:Key=\"ListNavItem\"");
        Assert.DoesNotContain("IsKeyboardFocused", bloco);
        Assert.DoesNotContain("BorderBrush\" Value=\"{DynamicResource Fg}\"", bloco);
    }

    [Fact]
    public void FocoDeTeclado_SeguePerceptivelPeloFocusRingNormativo()
    {
        string tema = Fonte("Theme.xaml");
        string seg = Bloco(tema, "<Style x:Key=\"SegItem\"");
        string nav = Bloco(tema, "<Style x:Key=\"ListNavItem\"");
        Assert.Contains(
            "<Setter Property=\"FocusVisualStyle\" Value=\"{StaticResource FocusRing}\"/>", seg);
        Assert.Contains(
            "<Setter Property=\"FocusVisualStyle\" Value=\"{StaticResource FocusRing}\"/>", nav);
    }

    [Fact]
    public void Selecao_SeguePilulaPreenchida()
    {
        string bloco = Bloco(Fonte("Theme.xaml"), "<Style x:Key=\"SegItem\"");
        Assert.Contains("<Trigger Property=\"IsChecked\" Value=\"True\">", bloco);
        Assert.Contains("SegSelectedBrush", bloco);
    }
}
