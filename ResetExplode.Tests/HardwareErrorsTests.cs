using Xunit;

namespace ResetExplode.Tests;

public sealed class HardwareErrorsTests
{
    [Theory]
    [InlineData(0, false, "0")]
    [InlineData(7, false, "7")]
    [InlineData(1000, true, "1000+")]
    [InlineData(1000, false, "1000")]
    [InlineData(-3, false, "0")] // contagem impossível vira 0
    [InlineData(-3, true, "0+")]
    public void CountText_CappedNegativoECultura(int count, bool capped, string expected) =>
        Assert.Equal(expected, HardwareErrors.CountText(count, capped));
}
