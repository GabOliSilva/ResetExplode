using Xunit;

namespace ResetExplode.Tests;

/// <summary>Formatação de tamanho: escalas binária e decimal explícitas.</summary>
public sealed class ByteSizeTests
{
    [Theory]
    [InlineData(0, "0 B")]
    [InlineData(999, "999 B")]
    [InlineData(1000, "1000 B")]
    [InlineData(1023, "1023 B")]
    [InlineData(1024, "1 KB")]
    [InlineData(1536, "1.5 KB")]
    [InlineData(1099511627776, "1 TB")]
    [InlineData(1048575, "1 MB")] // promove após arredondar
    [InlineData(1125899906842624, "1 PB")]
    public void Binaria_Escala1024(long bytes, string expected) =>
        Assert.Equal(expected, ByteSize.Binary(bytes));

    [Theory]
    [InlineData(0, "")]
    [InlineData(-5, "")]
    [InlineData(999, "999 B")]
    [InlineData(1000, "1 KB")]
    [InlineData(1024, "1 KB")]
    [InlineData(1500, "1.5 KB")]
    [InlineData(1000000000000, "1 TB")]
    [InlineData(999999, "1 MB")]
    [InlineData(1000000000000000, "1 PB")]
    public void Decimal_Escala1000SemTamanhoVazio(long bytes, string expected) =>
        Assert.Equal(expected, ByteSize.Decimal(bytes));
}
