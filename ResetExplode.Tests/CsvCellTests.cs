using Xunit;

namespace ResetExplode.Tests;

public sealed class CsvCellTests
{
    [Theory]
    [InlineData("=1+1")]
    [InlineData("+1+1")]
    [InlineData("-1+1")]
    [InlineData("=2+5+cmd|' /C calc'!A0")]
    [InlineData("@SUM(A1:A9)")]
    [InlineData("\t=1+1")]
    [InlineData("\r=1+1")]
    [InlineData("\n@SUM(A1:A9)")]
    [InlineData(" \r-1+1")]
    [InlineData("  =1+1")]
    [InlineData("-5+cmd")]
    public void Neutralize_FormulaViraTexto(string value) =>
        Assert.StartsWith("'", CsvCell.Neutralize(value));

    [Theory]
    [InlineData("-5")]
    [InlineData("-5 °C")]
    [InlineData("+3 °C")]
    [InlineData("-1,5 W")]
    [InlineData("42 °C")]
    [InlineData("Core #0")]
    [InlineData("")]
    public void Neutralize_NumeroETextoComumPreservados(string value) =>
        Assert.Equal(value, CsvCell.Neutralize(value));

    [Fact]
    public void Neutralize_NuloViraVazio() => Assert.Equal("", CsvCell.Neutralize(null));

    [Fact]
    public void CsvSessao_MarcadorFormulaNeutralizado()
    {
        var recorder = new SensorSessionRecorder();
        var at = new DateTimeOffset(2026, 12, 14, 2, 0, 0, TimeSpan.Zero);
        recorder.Start(at);
        recorder.Mark("=1+1", at);
        Assert.Contains(";'=1+1", recorder.ToCsv());
    }
}
