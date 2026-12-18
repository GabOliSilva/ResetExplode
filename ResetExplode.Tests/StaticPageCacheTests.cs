using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Cache das páginas quase estáticas (O-4): reabrir dentro da
/// validade aproveita a leitura; forçar (botão ATUALIZAR), passar da
/// validade, nunca ter lido ou relógio voltando atrás sempre relê.
/// </summary>
public sealed class StaticPageCacheTests
{
    private static readonly DateTimeOffset T0 =
        new(2026, 12, 18, 10, 0, 0, TimeSpan.FromHours(-3));

    [Fact]
    public void SemLeituraAnterior_NuncaFresco()
    {
        Assert.False(StaticPageCache.IsFresh(null, false, T0));
    }

    [Fact]
    public void DentroDaValidade_Fresco()
    {
        Assert.True(StaticPageCache.IsFresh(
            T0, false, T0 + StaticPageCache.MaxAge - TimeSpan.FromSeconds(1)));
        Assert.True(StaticPageCache.IsFresh(T0, false, T0));
    }

    [Fact]
    public void NoLimiteExatoOuDepois_Rele()
    {
        Assert.False(StaticPageCache.IsFresh(T0, false, T0 + StaticPageCache.MaxAge));
        Assert.False(StaticPageCache.IsFresh(
            T0, false, T0 + StaticPageCache.MaxAge + TimeSpan.FromMinutes(30)));
    }

    [Fact]
    public void Forcar_SempreRele()
    {
        Assert.False(StaticPageCache.IsFresh(T0, true, T0 + TimeSpan.FromSeconds(1)));
    }

    [Fact]
    public void RelogioVoltandoAtras_Rele()
    {
        Assert.False(StaticPageCache.IsFresh(T0, false, T0 - TimeSpan.FromSeconds(1)));
    }
}
