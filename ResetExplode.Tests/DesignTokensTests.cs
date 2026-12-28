using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Design system v2 (Linear x Raycast, 2026-12-19): os tokens do
/// Theme.xaml e o espelho DesignTokens precisam concordar, os raios e
/// espaçamentos precisam ser crescentes, o movimento precisa ficar na
/// faixa 120–180 ms e os pisos de fonte não podem regredir (corpo 14,
/// mínimo 12). Sem esta guarda, token e tema derivam em silêncio.
/// </summary>
public sealed class DesignTokensTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static string Tema() =>
        File.ReadAllText(Path.Combine(Raiz, "Theme.xaml"));

    [Fact]
    public void Raios_CrescemDePainelParaModalEPilulaEhTotal()
    {
        // Escala da Direção A (Onda 0, 2026-12-28; era pele Mac
        // 12/14/20/24): painel interno 10, cartão 14, modal/casca
        // 20, pílula total — raios 6/10/14/20 da especificação.
        Assert.Equal(10, DesignTokens.RadiusPanel);
        Assert.Equal(14, DesignTokens.RadiusCard);
        Assert.Equal(20, DesignTokens.RadiusModal);
        Assert.Equal(20, DesignTokens.RadiusShell);
        Assert.Equal(999, DesignTokens.RadiusPill);
    }

    [Fact]
    public void Espacamentos_FormamEscalaEstritamenteCrescente()
    {
        double[] escala =
        {
            DesignTokens.SpaceXs, DesignTokens.SpaceS, DesignTokens.SpaceM,
            DesignTokens.SpaceL, DesignTokens.SpaceXl, DesignTokens.SpaceXxl,
        };
        for (int i = 1; i < escala.Length; i++)
            Assert.True(escala[i] > escala[i - 1], $"passo {i}");
    }

    [Fact]
    public void Movimento_FicaNaFaixaCurtaAprovada()
    {
        Assert.InRange(DesignTokens.MotionFastMs, 120, 180);
        Assert.InRange(DesignTokens.MotionBaseMs, 120, 180);
        Assert.InRange(DesignTokens.MotionSlowMs, 120, 180);
        Assert.True(DesignTokens.MotionFastMs < DesignTokens.MotionBaseMs);
        Assert.True(DesignTokens.MotionBaseMs < DesignTokens.MotionSlowMs);
    }

    [Fact]
    public void PisosDeFonte_NaoRegridem()
    {
        Assert.Equal(14, DesignTokens.FontBody);
        Assert.Equal(12, DesignTokens.FontMinimum);
        Assert.True(DesignTokens.FontSecondary is >= 12 and < DesignTokens.FontBody);
    }

    [Fact]
    public void Vidro_TresDegrausDeAlfaCrescenteEBordaTranslucida()
    {
        int a1 = DesignTokens.AlphaOf(DesignTokens.GlassSurface1);
        int a2 = DesignTokens.AlphaOf(DesignTokens.GlassSurface2);
        int a3 = DesignTokens.AlphaOf(DesignTokens.GlassFloating);
        Assert.True(a1 > 0 && a1 < a2 && a2 < a3 && a3 < 255, $"{a1}/{a2}/{a3}");
        int linha = DesignTokens.AlphaOf(DesignTokens.GlassLine);
        Assert.True(linha is > 0 and < 128, linha.ToString());
        Assert.Equal(-1, DesignTokens.AlphaOf("#FFFFFF"));
        Assert.Equal(-1, DesignTokens.AlphaOf("azul"));
        Assert.Equal(-1, DesignTokens.AlphaOf(null!));
    }

    [Theory]
    [InlineData("GlassSurface1", DesignTokens.GlassSurface1)]
    [InlineData("GlassSurface2", DesignTokens.GlassSurface2)]
    [InlineData("GlassFloating", DesignTokens.GlassFloating)]
    [InlineData("GlassLine", DesignTokens.GlassLine)]
    public void Tema_ExpoeOVidroComOMesmoValorDoEspelho(string chave, string hex)
    {
        Assert.Contains($"x:Key=\"{chave}\" Color=\"{hex}\"", Tema());
    }

    [Theory]
    [InlineData("RadiusCard", "14")]
    [InlineData("RadiusPanel", "10")]
    [InlineData("RadiusModal", "20")]
    [InlineData("RadiusShell", "20")]
    [InlineData("RadiusPill", "999")]
    [InlineData("RadiusSegTrack", "18")]
    public void Tema_ExpoeOsRaiosDoEspelho(string chave, string valor)
    {
        Assert.Contains($"x:Key=\"{chave}\">{valor}<", Tema());
    }

    [Theory]
    [InlineData("SpaceXs", "4")]
    [InlineData("SpaceS", "8")]
    [InlineData("SpaceM", "12")]
    [InlineData("SpaceL", "16")]
    [InlineData("SpaceXl", "24")]
    [InlineData("SpaceXxl", "32")]
    public void Tema_ExpoeOsEspacamentosDoEspelho(string chave, string valor)
    {
        Assert.Contains($"x:Key=\"{chave}\">{valor}<", Tema());
    }

    [Theory]
    [InlineData("MotionFast", "0:0:0.12")]
    [InlineData("MotionBase", "0:0:0.15")]
    [InlineData("MotionSlow", "0:0:0.18")]
    public void Tema_ExpoeAsDuracoesDoEspelho(string chave, string valor)
    {
        Assert.Contains($"x:Key=\"{chave}\">{valor}<", Tema());
    }
}
