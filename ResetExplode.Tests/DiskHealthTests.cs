using System.Globalization;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Saúde de disco sem WMI: veredito Classify sobre leituras já coletadas,
/// saneamento de números do driver (Num), tamanho decimal (FmtSize) e o
/// selo do cartão. Cultura fixada pelos decimais.
/// </summary>
public sealed class DiskHealthTests : IDisposable
{
    private readonly CultureInfo _previous = CultureInfo.CurrentCulture;

    public DiskHealthTests() => CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

    public void Dispose() => CultureInfo.CurrentCulture = _previous;

    private static (DiskVerdict Verdict, string Reasons) Classify(
        int health = 0, bool? predictFail = false, double? wear = 10, double? temp = 40,
        bool isSsd = true, bool isUsb = false, long? readErr = 0, long? writeErr = 0,
        bool anyData = true) =>
        DiskHealth.Classify(health, predictFail, wear, temp, isSsd, isUsb, readErr, writeErr, anyData);

    [Fact]
    public void Classify_Saudavel()
    {
        var result = Classify();
        Assert.Equal(DiskVerdict.Good, result.Verdict);
        Assert.Contains("Nenhum problema", result.Reasons);
    }

    [Fact]
    public void Classify_SemDados_E USB_SemDados()
    {
        Assert.Equal(DiskVerdict.Unknown,
            Classify(health: 5, predictFail: null, wear: null, temp: null, anyData: false).Verdict);
        Assert.Equal(DiskVerdict.Unknown,
            Classify(health: 5, predictFail: null, wear: null, temp: null,
                isUsb: true, anyData: false).Verdict);
        Assert.Contains("não informa dados de saúde",
            Classify(health: 5, predictFail: null, wear: null, temp: null, anyData: false).Reasons);
    }

    [Fact]
    public void Classify_FalhaPrevistaESaudeDoWindows()
    {
        var smart = Classify(predictFail: true);
        Assert.Equal(DiskVerdict.Critical, smart.Verdict);
        Assert.Contains("Faça backup agora", smart.Reasons);
        Assert.Equal(DiskVerdict.Critical, Classify(health: 2).Verdict);
        Assert.Equal(DiskVerdict.Warning, Classify(health: 1).Verdict);
    }

    [Theory]
    [InlineData(79.0, DiskVerdict.Good)]
    [InlineData(80.0, DiskVerdict.Warning)]
    [InlineData(94.0, DiskVerdict.Warning)]
    [InlineData(95.0, DiskVerdict.Critical)]
    public void Classify_DesgasteDoSsd(double wear, DiskVerdict expected) =>
        Assert.Equal(expected, Classify(wear: wear).Verdict);

    [Theory]
    [InlineData(true, 69.0, DiskVerdict.Good)]
    [InlineData(true, 70.0, DiskVerdict.Warning)]
    [InlineData(true, 85.0, DiskVerdict.Critical)]
    [InlineData(false, 54.0, DiskVerdict.Good)]
    [InlineData(false, 55.0, DiskVerdict.Warning)]
    [InlineData(false, 65.0, DiskVerdict.Critical)]
    public void Classify_TemperaturaSsdEHdd(bool isSsd, double temp, DiskVerdict expected) =>
        Assert.Equal(expected, Classify(temp: temp, isSsd: isSsd).Verdict);

    [Fact]
    public void Classify_ErrosNaoCorrigidos_Atencao()
    {
        var result = Classify(readErr: 2, writeErr: null);
        Assert.Equal(DiskVerdict.Warning, result.Verdict);
        Assert.Contains("2 de leitura e 0 de escrita", result.Reasons);
    }

    [Fact]
    public void Num_SaneiaValoresDoDriver()
    {
        Assert.Equal(42, DiskHealth.Num(42));
        Assert.Equal(42.5, DiskHealth.Num("42.5"));
        Assert.Null(DiskHealth.Num(null));
        Assert.Null(DiskHealth.Num(-1));
        Assert.Null(DiskHealth.Num(1e13));
        Assert.Null(DiskHealth.Num("não é número"));
    }

    [Theory]
    [InlineData(0L, "")]
    [InlineData(500L, "500 B")]
    [InlineData(1500L, "1.5 KB")]
    [InlineData(500_000_000_000L, "500 GB")]
    [InlineData(2_000_000_000_000L, "2 TB")]
    public void FmtSize_EscalaDecimal(long bytes, string expected) =>
        Assert.Equal(expected, DiskHealth.FmtSize(bytes));

    [Theory]
    [InlineData(DiskVerdict.Good, "SAUDÁVEL", false)]
    [InlineData(DiskVerdict.Warning, "ATENÇÃO", true)]
    [InlineData(DiskVerdict.Critical, "CRÍTICO", true)]
    [InlineData(DiskVerdict.Unknown, "SEM DADOS", true)]
    public void Cartao_SeloPadraoEDestaque(DiskVerdict verdict, string text, bool isAlert)
    {
        var card = new DiskHealthCard { Verdict = verdict };
        Assert.Equal(text, card.VerdictText);
        Assert.Equal(isAlert, card.IsAlert);
        var custom = new DiskHealthCard { Verdict = verdict, Label = "EM USO" };
        Assert.Equal("EM USO", custom.VerdictText);
    }
}
