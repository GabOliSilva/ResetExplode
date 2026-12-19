using System.Globalization;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Texto da bateria do notebook (NotebookCollector.BatteryText):
/// desgaste finito vira percentual inteiro limitado a 0–100; ausência
/// ou valor não finito vira a frase honesta de saúde não informada,
/// nunca um número inventado na tela.
/// </summary>
public sealed class NotebookBatteryTextTests
{
    private static readonly CultureInfo PtBr = new("pt-BR");

    [Theory]
    [InlineData(0, "desgaste de 0%")]
    [InlineData(23.4, "desgaste de 23%")]
    [InlineData(23.6, "desgaste de 24%")]
    [InlineData(100, "desgaste de 100%")]
    public void DesgasteFinito_ViraPercentualInteiro(double wear, string esperado) =>
        Assert.Equal(esperado, NotebookCollector.BatteryText(wear, PtBr));

    [Theory]
    [InlineData(-5)]   // desgaste negativo não existe: limita em 0
    [InlineData(-0.4)]
    public void DesgasteNegativo_LimitaEmZero(double wear) =>
        Assert.Equal("desgaste de 0%", NotebookCollector.BatteryText(wear, PtBr));

    [Theory]
    [InlineData(150)] // acima de 100 não existe: limita em 100
    [InlineData(100.6)]
    public void DesgasteAcimaDeCem_LimitaEmCem(double wear) =>
        Assert.Equal("desgaste de 100%", NotebookCollector.BatteryText(wear, PtBr));

    [Fact]
    public void SemLeitura_ViraSaudeNaoInformada() =>
        Assert.Equal("saúde não informada pelo Windows",
            NotebookCollector.BatteryText(null, PtBr));

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void ValorNaoFinito_ViraSaudeNaoInformada(double wear) =>
        Assert.Equal("saúde não informada pelo Windows",
            NotebookCollector.BatteryText(wear, PtBr));
}
