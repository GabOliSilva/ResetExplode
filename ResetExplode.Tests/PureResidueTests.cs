using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Métodos puros que só tinham cobertura indireta: temperaturas do
/// gargalo, primeira frase do resumo, chave de desempenho, texto de
/// desconexão Corsair, nomes distintos do Maker e armazenamento USB.
/// </summary>
public sealed class PureResidueTests
{
    [Fact]
    public void Temperatures_BarraPelaMaiorEAusenteViraTraco()
    {
        var m = BottleneckPresentation.Temperatures(80f, 60f);
        Assert.Equal("80 °C / 60 °C", m.Value);
        Assert.Equal(0.8, m.Fraction, 3);
        var semCpu = BottleneckPresentation.Temperatures(50f, null);
        Assert.Equal("50 °C / —", semCpu.Value);
        Assert.Equal(0.5, semCpu.Fraction, 3);
        var nenhuma = BottleneckPresentation.Temperatures(null, float.NaN);
        Assert.Equal("— / —", nenhuma.Value);
        Assert.Equal(0, nenhuma.Fraction);
        // Acima de 100 °C a barra satura, não estoura.
        Assert.Equal(1, BottleneckPresentation.Temperatures(120f, null).Fraction);
    }

    [Theory]
    [InlineData(null, "")]
    [InlineData("  ", "")]
    [InlineData("Sem ponto final", "Sem ponto final.")]
    [InlineData("Primeira frase. Segunda frase.", "Primeira frase.")]
    // Decimal não é fim de frase: antes cortava em "Chegou a 42."
    [InlineData("Chegou a 42.1 °C no núcleo. Depois caiu.", "Chegou a 42.1 °C no núcleo.")]
    [InlineData("Versão v0.17 disponível. Atualize.", "Versão v0.17 disponível.")]
    public void FirstSentence_NaoCortaDecimal(string? texto, string esperado) =>
        Assert.Equal(esperado, DashSummaryPresentation.FirstSentence(texto));

    [Theory]
    [InlineData("multi", true)]
    [InlineData("SINGLE", true)]
    [InlineData(" score:gpu ", true)]
    [InlineData("score:", false)]
    [InlineData("score", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void IsPerformanceKey_SoChaveComparavel(string? chave, bool esperado) =>
        Assert.Equal(esperado, HistoryComparison.IsPerformanceKey(chave));

    [Fact]
    public void CorsairDisconnectedText_NomeiaEstadoEAcao() =>
        Assert.Equal("O iCUE desconectou (fechado). Clique em CONECTAR TUDO.",
            IntegPresentation.CorsairDisconnectedText("fechado"));

    [Fact]
    public void DistinctNames_OrdemSemVaziosNemRepetidos()
    {
        Assert.Equal(new[] { "Arduino", "CH340" },
            MakerPresentation.DistinctNames(
                new string?[] { " Arduino ", "arduino", null, "", "CH340", " ch340 " }));
        Assert.Empty(MakerPresentation.DistinctNames(null));
    }

    [Fact]
    public void Usb_IsStorageEBest()
    {
        Assert.True(UsbChangeDiff.IsStorage(
            new UsbDevice { Name = "USB Mass Storage Device" }));
        Assert.True(UsbChangeDiff.IsStorage(
            new UsbDevice { Name = "Dispositivo de Armazenamento USB" }));
        Assert.False(UsbChangeDiff.IsStorage(
            new UsbDevice { Name = "Arduino Uno" }));

        var composto = new UsbDevice { Name = "USB Composite Device" };
        var comFabricante = new UsbDevice { Name = "Arduino Uno", Maker = "Arduino" };
        var comPorta = new UsbDevice { Name = "Arduino Uno", Port = "COM3" };
        Assert.Same(comPorta, UsbChangeDiff.Best(new[] { composto, comFabricante, comPorta }));
        Assert.Same(comFabricante, UsbChangeDiff.Best(new[] { composto, comFabricante }));
        Assert.Same(composto, UsbChangeDiff.Best(new[] { composto }));
        Assert.Null(UsbChangeDiff.Best(Array.Empty<UsbDevice>()));
    }
}
