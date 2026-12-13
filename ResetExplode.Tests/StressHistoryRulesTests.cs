using Xunit;

namespace ResetExplode.Tests;

/// <summary>Histórico circular de temperatura do stress.</summary>
public sealed class StressHistoryRulesTests
{
    [Fact]
    public void SemAmostra_NaoMudaNada()
    {
        var history = new List<double> { 50 };
        float max = StressHistoryRules.Append(history, null, 3, true, 60f);
        Assert.Equal(60f, max);
        Assert.Equal(new double[] { 50 }, history);
    }

    [Fact]
    public void CapacidadeExata_NaoRemove()
    {
        var history = new List<double>();
        float max = 0;
        max = StressHistoryRules.Append(history, 50f, 3, true, max);
        max = StressHistoryRules.Append(history, 70f, 3, true, max);
        max = StressHistoryRules.Append(history, 60f, 3, true, max);
        Assert.Equal(new double[] { 50, 70, 60 }, history);
        Assert.Equal(70f, max);
    }

    [Fact]
    public void Estouro_RemoveSoAMaisAntiga()
    {
        var history = new List<double> { 1, 2, 3, 4, 5 }; // já acima da capacidade
        StressHistoryRules.Append(history, 6f, 3, true, 0f);
        // Comportamento preservado: uma remoção por amostra, sem laço.
        Assert.Equal(new double[] { 2, 3, 4, 5, 6 }, history);
    }

    [Fact]
    public void Maxima_SoSobeESoQuandoAcompanhando()
    {
        var history = new List<double>();
        Assert.Equal(80f, StressHistoryRules.Append(history, 80f, 10, true, 0f));
        Assert.Equal(80f, StressHistoryRules.Append(history, 70f, 10, true, 80f));
        Assert.Equal(80f, StressHistoryRules.Append(history, 95f, 10, false, 80f));
        Assert.Equal(3, history.Count);
    }

    [Fact]
    public void NaN_EntraNoHistoricoMasNaoViraMaxima()
    {
        var history = new List<double>();
        float max = StressHistoryRules.Append(history, float.NaN, 10, true, 50f);
        Assert.Equal(50f, max);
        Assert.Single(history);
        Assert.True(double.IsNaN(history[0]));
    }
}
