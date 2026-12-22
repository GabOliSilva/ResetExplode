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
        Assert.Equal(expected, ByteSize.Binary(bytes,
            System.Globalization.CultureInfo.InvariantCulture));

    [Theory]
    [InlineData(-1, "0 B")]
    [InlineData(-1024, "0 B")]
    [InlineData(long.MinValue, "0 B")]
    [InlineData(long.MaxValue, "8192 PB")] // satura na maior unidade
    public void Binaria_Bordas(long bytes, string expected) =>
        Assert.Equal(expected, ByteSize.Binary(bytes,
            System.Globalization.CultureInfo.InvariantCulture));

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
        Assert.Equal(expected, ByteSize.Decimal(bytes,
            System.Globalization.CultureInfo.InvariantCulture));

    [Fact]
    public void Cultura_ExplicitaNaoDependeDaMaquina()
    {
        // Sem cultura explícita o teste era verde no CI (invariante) e
        // vermelho no PC em pt-BR, sem indicar o porquê.
        Assert.Equal("1,5 KB", ByteSize.Binary(1536,
            System.Globalization.CultureInfo.GetCultureInfo("pt-BR")));
        Assert.Equal("1.5 KB", ByteSize.Binary(1536,
            System.Globalization.CultureInfo.InvariantCulture));
    }

    [Fact]
    public void Decimal_CulturaExplicitaNosValoresDoDiskCapacity()
    {
        // Os mesmos bytes dos casos de DiskCapacity que quebraram em
        // pt-BR (MF-CULTURA): com a cultura passada explicitamente, o
        // separador é o da cultura em qualquer máquina — a prova não
        // depende do idioma do ambiente que roda a suíte.
        Assert.Equal("480,1 GB", ByteSize.Decimal(480103981056L,
            System.Globalization.CultureInfo.GetCultureInfo("pt-BR")));
        Assert.Equal("480.1 GB", ByteSize.Decimal(480103981056L,
            System.Globalization.CultureInfo.GetCultureInfo("en-US")));
        Assert.Equal("480.1 GB", ByteSize.Decimal(480103981056L,
            System.Globalization.CultureInfo.InvariantCulture));
        Assert.Equal("256,1 GB", ByteSize.Decimal(256060514304L,
            System.Globalization.CultureInfo.GetCultureInfo("pt-BR")));
        Assert.Equal("256.1 GB", ByteSize.Decimal(256060514304L,
            System.Globalization.CultureInfo.InvariantCulture));
    }
}
