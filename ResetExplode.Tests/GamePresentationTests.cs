using System.Globalization;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>Apresentação pura da página de jogos.</summary>
public sealed class GamePresentationTests
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    [Fact]
    public void LimiterText_Todos()
    {
        Assert.Equal("gargalo: CPU", GamePresentation.LimiterText(Bottleneck.Cpu, 0, Inv));
        Assert.Equal("gargalo: GPU", GamePresentation.LimiterText(Bottleneck.Gpu, 0, Inv));
        Assert.Equal("trava do jogo em 60 FPS", GamePresentation.LimiterText(Bottleneck.Engine, 60, Inv));
        Assert.Equal("", GamePresentation.LimiterText(Bottleneck.None, 0, Inv));
    }

    [Fact]
    public void SourceFor_ComESemChave()
    {
        var api = GamePresentation.SourceFor(true);
        Assert.Contains("dados reais", api.Title);
        Assert.Equal("ATUALIZAR CHAVE", api.Button);
        var local = GamePresentation.SourceFor(false);
        Assert.Contains("estimativa local", local.Title);
        Assert.Equal("SALVAR CHAVE", local.Button);
        Assert.Contains("info@howmanyfps.com", local.Text);
        Assert.Equal("FPS esperado no seu PC · RTX 4070 · Ryzen 7",
            GamePresentation.Subtitle("RTX 4070", "Ryzen 7"));
    }

    [Fact]
    public void Api_ErroFatalEResumo()
    {
        Assert.True(GamePresentation.IsFatalApiError("chave inválida"));
        Assert.True(GamePresentation.IsFatalApiError("cota esgotada"));
        Assert.False(GamePresentation.IsFatalApiError("timeout"));
        Assert.False(GamePresentation.IsFatalApiError(null));
        Assert.Contains("recusou", GamePresentation.ApiRefusedText("cota esgotada"));
        Assert.Equal("3 de 10 jogos com dados da HowManyFPS; os demais usam a estimativa local.",
            GamePresentation.FetchSummary(3, 10));
    }
}
