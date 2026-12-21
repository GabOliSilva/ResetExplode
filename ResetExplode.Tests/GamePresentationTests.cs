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
        Assert.Equal("Atualizar chave", api.Button);
        var local = GamePresentation.SourceFor(false);
        Assert.Contains("estimativa local", local.Title);
        Assert.Equal("Salvar chave", local.Button);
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


    [Fact]
    public void SearchEmptyText_SoQuandoBuscaNaoAcha()
    {
        Assert.Equal("", GamePresentation.SearchEmptyText("", 10, 10));
        Assert.Equal("", GamePresentation.SearchEmptyText("zelda", 10, 2));
        Assert.Equal("", GamePresentation.SearchEmptyText(null, 0, 0));
        Assert.Contains("Nenhum jogo encontrado para \"zelda\"",
            GamePresentation.SearchEmptyText("  zelda  ", 10, 0));
        Assert.Contains("ver 10 jogos",
            GamePresentation.SearchEmptyText("zelda", 10, 0));
        Assert.Contains("ver 1 jogo.",
            GamePresentation.SearchEmptyText("zelda", 1, 0));
        Assert.Equal("Nenhum jogo na lista.",
            GamePresentation.SearchEmptyText("zelda", 0, 0));
        // Consulta gigante é cortada na linha.
        string longa = GamePresentation.SearchEmptyText(new string('a', 100), 5, 0);
        Assert.Contains("…", longa);
        Assert.True(longa.Length < 120);
    }

    [Fact]
    public void ApiKeySavedText_SalvarERemover()
    {
        Assert.Contains("Chave salva", GamePresentation.ApiKeySavedText(true));
        Assert.Contains("Chave removida", GamePresentation.ApiKeySavedText(false));
    }
}

public sealed class GamePresentationUnknownHardwareTests
{
    [Fact]
    public void ModeloForaDaTabela_SemEstimativaDita()
    {
        Assert.Equal("", GamePresentation.UnknownHardwareText(100, 100));
        Assert.Contains("GPU fora da tabela", GamePresentation.UnknownHardwareText(0, 100));
        Assert.Contains("CPU fora da tabela", GamePresentation.UnknownHardwareText(100, 0));
        Assert.Contains("GPU e CPU fora da tabela", GamePresentation.UnknownHardwareText(0, 0));
        Assert.Null(GameCatalog.GpuPerf("AMD Radeon RX 9060 XT"));
        Assert.Null(GameCatalog.CpuPerf("Intel(R) Core(TM) i5-11300H"));
    }

    [Fact]
    public void FetchingText_NaoAfirmaDadosReaisDuranteBusca()
    {
        string texto = GamePresentation.FetchingText();
        Assert.Contains("Buscando", texto);
        Assert.Contains("estimativa local", texto);
    }
}

