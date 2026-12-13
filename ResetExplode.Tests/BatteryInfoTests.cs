using System.Globalization;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Regras puras da bateria/energia extraídas da leitura WMI: desgaste,
/// veredito por limiar, química/estado, autonomia estimada e plano de
/// energia. Cultura fixada pelos percentuais nos textos.
/// </summary>
public sealed class BatteryInfoTests : IDisposable
{
    private readonly CultureInfo _previous = CultureInfo.CurrentCulture;

    public BatteryInfoTests() => CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

    public void Dispose() => CultureInfo.CurrentCulture = _previous;

    [Theory]
    [InlineData(3, "Chumbo-ácido")]
    [InlineData(4, "NiCd")]
    [InlineData(5, "NiMH")]
    [InlineData(6, "Íon-lítio")]
    [InlineData(7, "Zinco-ar")]
    [InlineData(8, "Polímero de lítio")]
    [InlineData(1, "—")]
    [InlineData(null, "—")]
    public void ChemistryName_TabelaWmi(long? code, string expected) =>
        Assert.Equal(expected, BatteryInfo.ChemistryName(code));

    [Theory]
    [InlineData(1, "Descarregando")]
    [InlineData(2, "Na tomada")]
    [InlineData(3, "Totalmente carregada")]
    [InlineData(4, "Carga baixa")]
    [InlineData(5, "Carga crítica")]
    [InlineData(6, "Carregando")]
    [InlineData(9, "Carregando")]
    [InlineData(11, "Parcialmente carregada")]
    [InlineData(10, "—")]
    [InlineData(null, "—")]
    public void StatusName_TabelaWmi(long? code, string expected) =>
        Assert.Equal(expected, BatteryInfo.StatusName(code));

    [Fact]
    public void WearPercent_CalculaELimita()
    {
        Assert.Equal(25, BatteryInfo.WearPercent(40000, 30000));
        Assert.Equal(0, BatteryInfo.WearPercent(40000, 40000));
        Assert.Equal(0, BatteryInfo.WearPercent(40000, 45000));   // atual acima do projeto
        Assert.Null(BatteryInfo.WearPercent(null, 30000));
        Assert.Null(BatteryInfo.WearPercent(40000, null));
        Assert.Null(BatteryInfo.WearPercent(0, 30000));
        Assert.Null(BatteryInfo.WearPercent(40000, 0));
    }

    [Theory]
    [InlineData(null, DiskVerdict.Unknown, "SEM DADOS")]
    [InlineData(0.0, DiskVerdict.Good, "SAUDÁVEL")]
    [InlineData(14.9, DiskVerdict.Good, "SAUDÁVEL")]
    [InlineData(15.0, DiskVerdict.Good, "SAUDÁVEL")]
    [InlineData(29.9, DiskVerdict.Good, "SAUDÁVEL")]
    [InlineData(30.0, DiskVerdict.Warning, "ATENÇÃO")]
    [InlineData(49.9, DiskVerdict.Warning, "ATENÇÃO")]
    [InlineData(50.0, DiskVerdict.Critical, "DESGASTADA")]
    [InlineData(90.0, DiskVerdict.Critical, "DESGASTADA")]
    public void ClassifyWear_Limiares(double? wear, DiskVerdict verdict, string label)
    {
        var result = BatteryInfo.ClassifyWear(wear, cycles: null);
        Assert.Equal(verdict, result.Verdict);
        Assert.Equal(label, result.Label);
        Assert.False(string.IsNullOrWhiteSpace(result.Reason));
    }

    [Fact]
    public void ClassifyWear_CiclosAltosDerrubamSaudavelMasNaoPioramCritico()
    {
        Assert.Equal(DiskVerdict.Warning, BatteryInfo.ClassifyWear(5, 1000).Verdict);
        Assert.Equal("ATENÇÃO", BatteryInfo.ClassifyWear(5, 1500).Label);
        Assert.Equal(DiskVerdict.Good, BatteryInfo.ClassifyWear(5, 999).Verdict);
        Assert.Equal(DiskVerdict.Critical, BatteryInfo.ClassifyWear(60, 1500).Verdict);
        Assert.Contains("60%", BatteryInfo.ClassifyWear(60, null).Reason);
    }

    [Theory]
    [InlineData(125, false, "2h 05min")]
    [InlineData(60, false, "1h 00min")]
    [InlineData(45, false, "0h 45min")]
    [InlineData(125, true, null)]          // na tomada não estima autonomia
    [InlineData(71582788, false, null)]    // sentinela de desconhecido do WMI
    [InlineData(0, false, null)]
    [InlineData(null, false, null)]
    public void RuntimeText_AutonomiaESentinela(long? minutes, bool onAc, string? expected) =>
        Assert.Equal(expected, BatteryInfo.RuntimeText(minutes, onAc));

    [Theory]
    [InlineData("Alto desempenho", true)]
    [InlineData("High performance", true)]
    [InlineData("Desempenho máximo", true)]
    [InlineData("Ultimate Performance", true)]
    [InlineData("Equilibrado", false)]
    [InlineData("Economia de energia", false)]
    [InlineData(null, false)]
    public void IsHighPerformancePlan_NomesPtEEn(string? plan, bool expected) =>
        Assert.Equal(expected, BatteryInfo.IsHighPerformancePlan(plan));
}
