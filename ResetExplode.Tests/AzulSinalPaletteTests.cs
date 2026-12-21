using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Especificação Linear x Raycast (ordem de Gabriel em 2026-12-19,
/// files/design-linear-raycast/estudo-design-sofisticado.md, seção 1):
/// a paleta escura do ThemeManager precisa ser exatamente a da tabela
/// da especificação — fundo grafite, sólidos equivalentes de vidro,
/// bordas em branco translúcido, textos, acento e semânticas contidas.
/// Esta guarda substitui a antiga da direção Azul Sinal, supersedida.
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
    [InlineData("Bg", "#101012")]          // Brush.App.Background
    [InlineData("Panel", "#1B1B1E")]       // Brush.Surface.Elevated
    [InlineData("Card", "#2A2A2E")]        // Brush.Surface.Card
    [InlineData("Hover", "#242428")]       // Brush.Surface.Hero
    [InlineData("Line", "#14FFFFFF")]        // Brush.Border.Subtle
    [InlineData("LineStrong", "#24FFFFFF")]  // Brush.Border.Strong
    [InlineData("Fg", "#F5F5F7")]          // Brush.Text.Primary
    [InlineData("Muted", "#B8B8BC")]       // Brush.Text.Secondary
    [InlineData("Faint", "#98989F")]       // Brush.Text.Muted
    [InlineData("Accent", "#5EA8FF")]      // Brush.Accent
    [InlineData("AccentInk", "#0A1526")]   // Brush.Text.OnAccent
    [InlineData("Success", "#30D158")]     // Brush.Status.Ok
    [InlineData("Warning", "#E3B341")]     // Brush.Status.Warning
    [InlineData("GlassTop", "#242428")]    // topo do vidro = Surface.Hero (Hover, régua D3b)
    [InlineData("GlassBottom", "#1B1B1E")] // base do vidro = Surface.Inset (Panel, régua D3b)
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
