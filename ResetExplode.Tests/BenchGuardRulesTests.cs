using Xunit;

namespace ResetExplode.Tests;

/// <summary>Exclusão mútua dos testes pesados.</summary>
public sealed class BenchGuardRulesTests
{
    [Theory]
    [InlineData(false, false, false, BenchStartDecision.Start)]
    [InlineData(false, true, false, BenchStartDecision.Blocked)]
    [InlineData(false, false, true, BenchStartDecision.Blocked)]
    [InlineData(false, true, true, BenchStartDecision.Blocked)]
    [InlineData(true, false, false, BenchStartDecision.CancelOwn)]
    [InlineData(true, true, false, BenchStartDecision.CancelOwn)]
    [InlineData(true, false, true, BenchStartDecision.CancelOwn)]
    [InlineData(true, true, true, BenchStartDecision.CancelOwn)]
    public void Decide_MatrizCompleta(bool own, bool other, bool stress,
        BenchStartDecision expected) =>
        Assert.Equal(expected, BenchGuardRules.Decide(own, other, stress));

    [Fact]
    public void IsBlocked_SoComTesteRodando()
    {
        Assert.False(BenchGuardRules.IsBlocked(false, false));
        Assert.True(BenchGuardRules.IsBlocked(true, false));
        Assert.True(BenchGuardRules.IsBlocked(false, true));
        Assert.True(BenchGuardRules.IsBlocked(true, true));
    }
}
