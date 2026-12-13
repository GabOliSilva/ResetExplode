using Xunit;

namespace ResetExplode.Tests;

/// <summary>Exclusão mútua dos testes pesados.</summary>
public sealed class BenchGuardRulesTests
{
    [Theory]
    [InlineData(false, false, false, 0)]
    [InlineData(false, true, false, 2)]
    [InlineData(false, false, true, 2)]
    [InlineData(false, true, true, 2)]
    [InlineData(true, false, false, 1)]
    [InlineData(true, true, false, 1)]
    [InlineData(true, false, true, 1)]
    [InlineData(true, true, true, 1)]
    public void Decide_MatrizCompleta(bool own, bool other, bool stress,
        int expected) =>
        Assert.Equal(expected, (int)BenchGuardRules.Decide(own, other, stress));

    [Fact]
    public void IsBlocked_SoComTesteRodando()
    {
        Assert.False(BenchGuardRules.IsBlocked(false, false));
        Assert.True(BenchGuardRules.IsBlocked(true, false));
        Assert.True(BenchGuardRules.IsBlocked(false, true));
        Assert.True(BenchGuardRules.IsBlocked(true, true));
    }
}
