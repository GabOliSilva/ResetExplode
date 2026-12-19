using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Fundação da repaginação "Azul Sinal" (direção de arte aprovada por
/// Gabriel em 2026-12-18, files/design-elite/01-direcao-de-arte.md):
/// a paleta escura do ThemeManager precisa ser exatamente a da direção
/// aprovada — fundo, superfícies, bordas, textos, acento e status.
/// Sem esta guarda, a paleta pode derivar em silêncio do aprovado.
/// O modo claro segue intacto nesta frente e o alto contraste continua
/// mandando pelas cores do sistema (ThemeManagerTests).
/// </summary>
public sealed class AzulSinalPaletteTests
{
    private static string Dark(string key) => ThemeManager.Palette
        .Where(p => p.Key is string)
        .ToDictionary(p => (string)p.Key)[key].Dark;

    [Theory]
    [InlineData("Bg", "#070B14")]          // Brush.App.Background
    [InlineData("Panel", "#0B1120")]       // Brush.Surface.Elevated
    [InlineData("Card", "#111A2E")]        // Brush.Surface.Card
    [InlineData("Hover", "#182238")]       // Brush.Surface.Hero
    [InlineData("Line", "#24304D")]        // Brush.Border.Subtle
    [InlineData("LineStrong", "#3D5A8F")]  // Brush.Border.Strong
    [InlineData("Fg", "#F2F6FF")]          // Brush.Text.Primary
    [InlineData("Muted", "#B9C4DC")]       // Brush.Text.Secondary
    [InlineData("Faint", "#8494B3")]       // Brush.Text.Muted
    [InlineData("Accent", "#5EA8FF")]      // Brush.Accent
    [InlineData("AccentInk", "#06101F")]   // Brush.Text.OnAccent
    [InlineData("Success", "#3ECF8E")]     // Brush.Status.Ok
    [InlineData("Warning", "#FFB454")]     // Brush.Status.Warning
    [InlineData("GlassTop", "#182238")]    // topo do vidro = Surface.Hero
    [InlineData("GlassBottom", "#0D1526")] // base do vidro = Surface.Inset
    public void PaletaEscura_SegueADirecaoAzulSinal(string key, string esperado)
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
