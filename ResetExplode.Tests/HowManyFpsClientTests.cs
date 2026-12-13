using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Cliente HowManyFPS: chave e validade do cache (7 dias) e mensagens de erro
/// da API. Não faz requisição alguma.
/// </summary>
public sealed class HowManyFpsClientTests
{
    [Fact]
    public void CacheKey_JuntaCombinacaoCompleta()
    {
        Assert.Equal("ryzen 5|rtx 4060|jogo x|1920x1080|dlss",
            HowManyFpsClient.CacheKey("Ryzen 5", "RTX 4060", "Jogo X", "1920x1080", "dlss"));
        // Campos ausentes não quebram a chave.
        Assert.Equal("||||", HowManyFpsClient.CacheKey(null, null, null, null, null));
        // Combinações diferentes geram chaves diferentes.
        Assert.NotEqual(
            HowManyFpsClient.CacheKey("A", "B", "C", "1080p", ""),
            HowManyFpsClient.CacheKey("A", "B", "C", "1440p", ""));
    }

    [Fact]
    public void IsFresh_ValidoPorSeteDias()
    {
        var fetched = new DateTime(2026, 12, 6, 12, 0, 0, DateTimeKind.Utc);
        Assert.True(HowManyFpsClient.IsFresh(fetched, fetched));
        Assert.True(HowManyFpsClient.IsFresh(fetched, fetched.AddDays(6.9)));
        Assert.False(HowManyFpsClient.IsFresh(fetched, fetched.AddDays(7)));
        Assert.False(HowManyFpsClient.IsFresh(fetched, fetched.AddDays(30)));
    }

    [Theory]
    [InlineData(401, "chave recusada pela API")]
    [InlineData(403, "chave recusada pela API")]
    [InlineData(404, "jogo ou hardware não encontrado na base")]
    [InlineData(429, "cota de requisições esgotada")]
    [InlineData(500, "HTTP 500")]
    [InlineData(418, "HTTP 418")]
    public void ErrorMessage_PorCodigoHttp(int status, string expected) =>
        Assert.Equal(expected, HowManyFpsClient.ErrorMessage(status));

    [Fact]
    public void Configured_ExigeChavePreenchida()
    {
        var client = new HowManyFpsClient();
        Assert.False(client.Configured);
        client.ApiKey = "   ";
        Assert.False(client.Configured);
        client.ApiKey = "chave-de-teste";
        Assert.True(client.Configured);
    }

    [Fact]
    public void CacheKey_NormalizaCaixaEspacosESeparador()
    {
        Assert.Equal(
            HowManyFpsClient.CacheKey(" Ryzen  5 ", "RTX 4060", "Jogo", "1080p", ""),
            HowManyFpsClient.CacheKey("ryzen 5", "rtx 4060", "jogo", "1080p", ""));
        Assert.NotEqual(
            HowManyFpsClient.CacheKey("a|b", "c", "", "", ""),
            HowManyFpsClient.CacheKey("a", "b|c", "", "", ""));
    }

    [Fact]
    public void IsFresh_DataNoFuturoNaoEhFresco()
    {
        var now = new DateTime(2026, 12, 13, 12, 0, 0, DateTimeKind.Utc);
        Assert.False(HowManyFpsClient.IsFresh(now.AddDays(1), now));
        Assert.False(HowManyFpsClient.IsFresh(now.AddYears(10), now));
    }

    [Theory]
    [InlineData(120, 90, true)]
    [InlineData(0, 0, false)]
    [InlineData(-10, 0, false)]
    [InlineData(100, 101, false)]
    [InlineData(double.NaN, 0, false)]
    public void IsPlausible_FaixaValida(double avg, double min1, bool esperado) =>
        Assert.Equal(esperado, HowManyFpsClient.IsPlausible(avg, min1));
}
