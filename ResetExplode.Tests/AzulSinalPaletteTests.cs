using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Especificação Linear x Raycast (ordem de Gabriel em 2026-12-19,
/// files/design-linear-raycast/estudo-design-sofisticado.md, seção 1):
/// a paleta escura do ThemeManager precisa ser exatamente a da tabela
/// da especificação — fundo grafite, sólidos equivalentes de vidro,
/// bordas em branco translúcido, textos, acento e semânticas contidas.
/// Esta guarda substitui a antiga da direção Azul Sinal, supersedida.
/// ATUALIZAÇÃO Onda 0 Direção A "Instrumento" (2026-12-28, virada
/// ordenada pelo Gabriel em 2026-12-24): a tabela abaixo é a da
/// Direção A — canvas quase preto azulado, escada de superfícies,
/// acento único #4F8CFF; a tabela Linear x Raycast fica supersedida.
/// Sem esta guarda, a paleta pode derivar em silêncio do aprovado.
/// O modo claro segue intacto nesta frente e o alto contraste continua
/// mandando pelas cores do sistema (ThemeManagerTests).
/// </summary>
public sealed class LinearRaycastPaletteTests
{
    private static string Dark(string key) => ThemeManager.Palette
        .Where(p => p.Key is string)
        .ToDictionary(p => (string)p.Key)[key].Dark;

    [Theory]
    [InlineData("Bg", "#0A0C10")]          // Brush.App.Background
    [InlineData("Panel", "#10131A")]       // Brush.Surface.Elevated
    [InlineData("Card", "#161B24")]        // Brush.Surface.Card
    [InlineData("Hover", "#1D2431")]       // Brush.Surface.Hero
    [InlineData("Line", "#12FFFFFF")]        // Brush.Border.Subtle
    [InlineData("LineStrong", "#24FFFFFF")]  // Brush.Border.Strong
    [InlineData("Fg", "#F2F5F9")]          // Brush.Text.Primary
    [InlineData("Muted", "#9AA7B8")]       // Brush.Text.Secondary
    [InlineData("Faint", "#7C8DA3")]       // Brush.Text.Muted
    [InlineData("Accent", "#4F8CFF")]      // Brush.Accent
    [InlineData("AccentInk", "#0A1526")]   // Brush.Text.OnAccent
    [InlineData("Success", "#35C48D")]     // Brush.Status.Ok
    [InlineData("Warning", "#E8B33C")]     // Brush.Status.Warning
    [InlineData("GlassTop", "#1D2431")]    // topo do vidro = Surface.Hero (Hover, régua D3b)
    [InlineData("GlassBottom", "#10131A")] // base do vidro = Surface.Inset (Panel, régua D3b)
    public void PaletaEscura_SegueAEspecificacaoLinearRaycast(string key, string esperado)
    {
        Assert.Equal(esperado, Dark(key), ignoreCase: true);
    }

    [Fact]
    public void PaletaEscura_NenhumaSuperficieBrancaOuClara()
    {
        // Regra da direção aprovada: superfície branca ou clara é proibida
        // no modo escuro (foi o defeito dos cartões do "Meu gabinete").
        foreach (string key in new[] { "Bg", "Panel", "Card", "Hover", "GlassTop", "GlassBottom" })
            Assert.False(string.Equals("#FFFFFF", Dark(key), StringComparison.OrdinalIgnoreCase), key);
    }
}
