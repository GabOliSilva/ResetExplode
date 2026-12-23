using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// MF-LOW-EXPLAIN-LIGACAO (residuo E3-01/E3-05): o glossario do
/// programa (LowMode.Explain, 13 termos) existia pronto e testado,
/// mas nenhum codigo de interface o chamava — o conteudo de ajuda
/// mais valioso do Low era invisivel. A ligacao: os termos
/// canonicos viram botoes dentro do cartao inicial do Low e o
/// clique mostra a frase do Explain no proprio cartao, sem sair
/// da pagina. Estas guardas prendem a fiacao (termos x superficie
/// x chamada de producao) para o glossario nunca mais ficar orfao.
/// </summary>
public sealed class LowExplainSurfaceGuardTests
{
    [Fact]
    public void TermosDaSuperficie_TodosExplicaveisEDistintos()
    {
        Assert.True(LowMode.ExplainableTerms.Length >= 8);
        Assert.Equal(LowMode.ExplainableTerms.Length,
            LowMode.ExplainableTerms.Distinct().Count());
        Assert.All(LowMode.ExplainableTerms, termo =>
        {
            Assert.False(string.IsNullOrWhiteSpace(termo));
            Assert.False(string.IsNullOrWhiteSpace(LowMode.Explain(termo)),
                "Termo da superficie sem explicacao: " + termo);
        });
    }

    [Fact]
    public void Producao_ChamaExplainNaSuperficieDoLow()
    {
        string raiz = GuardasContencaoTests.RaizPublica();
        string janela = File.ReadAllText(Path.Combine(raiz, "MainWindow.xaml.cs"));
        // A chamada de producao (nao so os testes) consome o glossario.
        Assert.Contains("LowMode.Explain(", janela);
        Assert.Contains("LowGlossaryTerm_Click", janela);
        Assert.Contains("LowMode.ExplainableTerms", janela);
    }

    [Fact]
    public void Superficie_MoraDentroDoCartaoInicialDoLow()
    {
        string raiz = GuardasContencaoTests.RaizPublica();
        string xaml = File.ReadAllText(Path.Combine(raiz, "MainWindow.xaml"));
        int cartao = xaml.IndexOf("x:Name=\"LowHomeCard\"", StringComparison.Ordinal);
        int painel = xaml.IndexOf("x:Name=\"LowGlossaryPanel\"", StringComparison.Ordinal);
        int texto = xaml.IndexOf("x:Name=\"LowGlossaryText\"", StringComparison.Ordinal);
        int proximoCartao = xaml.IndexOf("x:Name=\"DashVerdictCardShadow\"", StringComparison.Ordinal);
        Assert.True(cartao >= 0);
        Assert.True(painel > cartao && painel < proximoCartao,
            "LowGlossaryPanel precisa estar dentro do LowHomeCard.");
        Assert.True(texto > painel && texto < proximoCartao,
            "LowGlossaryText precisa estar dentro do LowHomeCard, depois do painel de termos.");
    }
}
