using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Identidade do monitor (WmiMonitorID): decodificação dos vetores
/// de ushort do EDID, fabricante PNP e nome de exibição. Sem WMI.
/// </summary>
public sealed class MonitorIdTests
{
    private static ushort[] Codes(string text) =>
        text.Select(c => (ushort)c).ToArray();

    [Fact]
    public void DecodeName_NuloOuTipoErrado_ViraAusencia()
    {
        Assert.Null(MonitorId.DecodeName(null));
        Assert.Null(MonitorId.DecodeName("LG ULTRAGEAR"));
        Assert.Null(MonitorId.DecodeName(42));
    }

    [Fact]
    public void DecodeName_VazioOuSoZeros_ViraAusencia()
    {
        Assert.Null(MonitorId.DecodeName(Array.Empty<ushort>()));
        Assert.Null(MonitorId.DecodeName(new ushort[] { 0, 0, 0 }));
    }

    [Fact]
    public void DecodeName_ParaNoTerminadorZero()
    {
        var raw = new ushort[] { (ushort)'L', (ushort)'G', 0, (ushort)'X', (ushort)'Y' };
        Assert.Equal("LG", MonitorId.DecodeName(raw));
    }

    [Fact]
    public void DecodeName_NomeRealPassaIntacto()
    {
        Assert.Equal("LG ULTRAGEAR", MonitorId.DecodeName(Codes("LG ULTRAGEAR")));
        Assert.Equal("Monitor Ação 24", MonitorId.DecodeName(Codes("Monitor Ação 24")));
    }

    [Fact]
    public void DecodeName_ControlesDescartadosEEspacosColapsados()
    {
        var raw = new ushort[] { (ushort)'A', 1, 2, (ushort)'B', 0 };
        Assert.Equal("AB", MonitorId.DecodeName(raw));
        Assert.Equal("A B", MonitorId.DecodeName(Codes("A   B")));
    }

    [Fact]
    public void DecodeName_PlaceholderViraAusencia()
    {
        Assert.Null(MonitorId.DecodeName(Codes("To be filled by O.E.M.")));
        Assert.Null(MonitorId.DecodeName(Codes("XXXX")));
    }

    [Theory]
    [InlineData("GSM", "LG")]
    [InlineData("SAM", "Samsung")]
    [InlineData("DEL", "Dell")]
    [InlineData("gsm", "LG")] // caixa do EDID não muda a marca
    [InlineData("XYZ", "XYZ")] // fora da tabela: código PNP legítimo
    public void MakerName_CodigoPnp(string code, string expected) =>
        Assert.Equal(expected, MonitorId.MakerName(Codes(code)));

    [Fact]
    public void MakerName_SemCodigoDeTresLetras_ViraAusencia()
    {
        Assert.Null(MonitorId.MakerName(null));
        Assert.Null(MonitorId.MakerName(Array.Empty<ushort>()));
        Assert.Null(MonitorId.MakerName(Codes("GS")));
        Assert.Null(MonitorId.MakerName(Codes("GSMA")));
        Assert.Null(MonitorId.MakerName(Codes("123")));
    }

    [Fact]
    public void DisplayName_PrefereNomeAmigavel()
    {
        Assert.Equal("LG ULTRAGEAR", MonitorId.DisplayName(
            Codes("GSM"), Codes("24MK"), Codes("LG ULTRAGEAR")));
    }

    [Fact]
    public void DisplayName_SemNomeAmigavel_UsaMarcaECodigo()
    {
        Assert.Equal("LG 24MK", MonitorId.DisplayName(
            Codes("GSM"), Codes("24MK"), null));
        Assert.Equal("Samsung", MonitorId.DisplayName(
            Codes("SAM"), null, null));
    }

    [Fact]
    public void DisplayName_TudoAusente_ViraAusencia()
    {
        Assert.Null(MonitorId.DisplayName(null, null, null));
        Assert.Null(MonitorId.DisplayName(null, null, Array.Empty<ushort>()));
    }

    [Theory]
    [InlineData(2021, "2021")]
    [InlineData(1990, "1990")]
    [InlineData(0, null)]
    [InlineData(1989, null)]
    [InlineData(2101, null)]
    [InlineData(null, null)]
    public void YearText_AnoPlausivel(object? year, string? expected) =>
        Assert.Equal(expected, MonitorId.YearText(year));


    [Fact]
    public void Ausencia_SoQuandoNadaFoiColetado()
    {
        Assert.True(MonitorId.ShouldShowAbsence(0));
        Assert.True(MonitorId.ShouldShowAbsence(-1));
        Assert.False(MonitorId.ShouldShowAbsence(1));
        Assert.Equal("Não identificado", MonitorId.AbsenceText);
    }
}
