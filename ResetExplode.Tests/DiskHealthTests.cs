using System.Globalization;
using System.IO;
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
    public void Classify_SemDadosEUsbSemDados()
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
    public void Saude_SoComLeituraQueSustentaVeredito()
    {
        // Horas ligado/temperatura sozinhas não são prova de saúde;
        // Health fora da enumeração do Windows também não.
        Assert.False(DiskHealth.HasHealthEvidence(5, null, null));
        Assert.False(DiskHealth.HasHealthEvidence(3, null, null));
        Assert.True(DiskHealth.HasHealthEvidence(0, null, null));
        Assert.True(DiskHealth.HasHealthEvidence(5, false, null));
        Assert.True(DiskHealth.HasHealthEvidence(5, null, 10));
        Assert.Equal(DiskVerdict.Unknown,
            Classify(health: 3, predictFail: null, wear: null, temp: 40,
                anyData: DiskHealth.HasHealthEvidence(3, null, null)).Verdict);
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
    [InlineData(79.6, DiskVerdict.Warning)] // exibe 80%
    [InlineData(80.0, DiskVerdict.Warning)]
    [InlineData(94.0, DiskVerdict.Warning)]
    [InlineData(94.6, DiskVerdict.Critical)] // exibe 95%
    [InlineData(95.0, DiskVerdict.Critical)]
    public void Classify_DesgasteDoSsd(double wear, DiskVerdict expected) =>
        Assert.Equal(expected, Classify(wear: wear).Verdict);

    [Theory]
    [InlineData(true, 69.0, DiskVerdict.Good)]
    [InlineData(true, 69.6, DiskVerdict.Warning)] // exibe 70 °C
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
        Assert.Null(DiskHealth.Num(double.NaN));
        Assert.Null(DiskHealth.Num(double.PositiveInfinity));
        // Sentinela de contador não suportado fora da faixa do campo.
        Assert.Null(DiskHealth.Num(255, 1, 130));
        Assert.Null(DiskHealth.Num(0, 1, 130));
        Assert.Equal(52, DiskHealth.Num(52, 1, 130));
        Assert.Null(DiskHealth.Num(255, 0, 100));
        Assert.Equal(0, DiskHealth.Num(0, 0, 100));
        Assert.Equal(100, DiskHealth.Num(100, 0, 100));
    }

    [Fact]
    public void IntOrELongOr_CampoDivergenteViraReservaSemLancar()
    {
        Assert.Equal(3, DiskHealth.IntOr(3, 5));
        Assert.Equal(5, DiskHealth.IntOr(null, 5));
        Assert.Equal(5, DiskHealth.IntOr("lixo", 5));
        Assert.Equal(5, DiskHealth.IntOr(9_999_999_999L, 5)); // overflow
        Assert.Equal(-1, DiskHealth.IntOr(-1, 5));
        Assert.Equal(500_000_000_000L, DiskHealth.LongOr(500_000_000_000L, 0));
        Assert.Equal(0, DiskHealth.LongOr(null, 0));
        Assert.Equal(0, DiskHealth.LongOr("lixo", 0));
        Assert.Equal(0, DiskHealth.LongOr(-10L, 0)); // tamanho negativo não existe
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

    [Fact]
    public void ModeloVazio_NaoCasaComSensorDeOutroDisco()
    {
        Assert.False(DiskHealth.ModelMatches("", "Kingston A400"));
        Assert.False(DiskHealth.ModelMatches("Kingston A400", ""));
        Assert.False(DiskHealth.ModelMatches("  ", "  "));
        Assert.False(DiskHealth.ModelMatches("AB", "AB SSD"));
        Assert.True(DiskHealth.ModelMatches(
            "Kingston SA400S37480G", "Kingston SA400S37480G"));
        Assert.True(DiskHealth.ModelMatches(
            "Samsung SSD 970", "Samsung SSD 970 EVO Plus"));
        Assert.Equal("Kingston A400", DiskHealth.DiskDisplayName("Kingston A400 ATA Device"));
        Assert.Equal("Samsung SSD 970 EVO", DiskHealth.DiskDisplayName("Samsung SSD 970 EVO SCSI Disk Device"));
        Assert.Equal("SanDisk Ultra", DiskHealth.DiskDisplayName("SanDisk Ultra USB Device"));
        Assert.Equal("Kingston A400", DiskHealth.DiskDisplayName("Kingston A400"));
        Assert.Equal("", DiskHealth.DiskDisplayName(null));

        Assert.Equal("Disco 2", DiskHealth.ModelOrFallback("   ", 2));
        Assert.Equal("Disco 2", DiskHealth.ModelOrFallback(null, 2));
        Assert.Equal("Kingston A400",
            DiskHealth.ModelOrFallback(" Kingston A400 ", 2));
    }

    [Theory]
    [InlineData(17, "NVMe")]
    [InlineData(11, "SATA")]
    [InlineData(7, "USB")]
    [InlineData(10, "SAS")]
    [InlineData(0, "")]
    [InlineData(99, "")]
    public void BusFromCode_Tabela(int code, string expected) =>
        Assert.Equal(expected, DiskHealth.BusFromCode(code));

    [Theory]
    // BusType manda: NVMe nao vira SCSI nem com InterfaceType SCSI.
    [InlineData(17, @"SCSI\DISK&VEN_NVME", "SCSI", "Samsung SSD 970 EVO", "NVMe")]
    [InlineData(11, @"SCSI\DISK&VEN_ATA", "IDE", "Kingston A400", "SATA")]
    [InlineData(7, @"USBSTOR\DISK", "USB", "SanDisk Ultra", "USB")]
    // Sem BusType: PNP e modelo resgatam o NVMe do "SCSI" generico.
    [InlineData(0, @"SCSI\DISK&VEN_NVME&PROD_SAMSUNG", "SCSI", "Samsung SSD 970", "NVMe")]
    [InlineData(0, "", "SCSI", "WDC WD10 NVMe", "NVMe")]
    [InlineData(0, @"USBSTOR\DISK&VEN_SANDISK", "SCSI", "SanDisk", "USB")]
    // Sem prova de NVMe/USB, o InterfaceType fica como veio.
    [InlineData(0, @"SCSI\DISK&VEN_SEAGATE", "SCSI", "ST1000DM010", "SCSI")]
    [InlineData(0, "", "IDE", "Kingston A400", "IDE")]
    [InlineData(0, "", "", "Disco", "—")]
    [InlineData(0, null, null, null, "—")]
    public void DiskInterfaceName_ProvaAntesDoRotulo(int bus, string? pnp,
        string? interfaceType, string? model, string expected) =>
        Assert.Equal(expected, DiskHealth.DiskInterfaceName(bus, pnp, interfaceType, model));

    [Fact]
    public void Lhm_DiscosGemeosNaoHerdamSensoresUmDoOutro()
    {
        // Um disco, um grupo: complemento vale.
        Assert.True(DiskHealth.LhmMatchUnambiguous("Kingston A400",
            new[] { "Kingston A400", "Samsung 970" },
            new[] { "Kingston A400", "Kingston A400", "Samsung 970" }));
        // Dois discos do mesmo modelo: ambíguo, mesmo com um grupo só.
        Assert.False(DiskHealth.LhmMatchUnambiguous("Kingston A400",
            new[] { "Kingston A400", "Kingston A400" },
            new[] { "Kingston A400" }));
        Assert.False(DiskHealth.LhmMatchUnambiguous("Kingston A400",
            new[] { "Kingston A400", "Kingston A400" },
            new[] { "Kingston A400", "Kingston A400" }));
        // Sem grupo ou modelo vazio: sem complemento.
        Assert.False(DiskHealth.LhmMatchUnambiguous("Kingston A400",
            new[] { "Kingston A400" }, new[] { "Samsung 970" }));
        Assert.False(DiskHealth.LhmMatchUnambiguous("",
            new[] { "" }, new[] { "Kingston A400" }));
    }

    [Theory]
    [InlineData(@"\\.\PHYSICALDRIVE0", true, 0)]
    [InlineData(@"\\.\physicaldrive12", true, 12)]
    [InlineData(@"\\.\PHYSICALDRIVE99999999999999999999", false, 0)]
    [InlineData(@"\\.\PHYSICALDRIVE", false, 0)]
    [InlineData("", false, 0)]
    [InlineData(null, false, 0)]
    public void IndicePhysicalDrive_ComTetoSemEstourar(string? disk, bool ok, int expected)
    {
        Assert.Equal(ok, DiskHealth.TryPhysicalDriveIndex(disk, out int idx));
        Assert.Equal(expected, idx);
    }

    [Fact]
    public void HorasLigado_DiasPeloValorExibido()
    {
        Assert.Equal("24 h (1 dia)", DiskHealth.PowerOnText(24));
        Assert.Equal("30 h (1 dia)", DiskHealth.PowerOnText(30));
        Assert.Equal("48 h (2 dias)", DiskHealth.PowerOnText(48));
        Assert.Equal("0 h (0 dias)", DiskHealth.PowerOnText(-10));
    }

    [Fact]
    public void Saude_SerialEFirmwarePassamPelosFiltrosDaPaginaSistema()
    {
        string raiz = GuardasContencaoTests.RaizPublica();
        string fonte = File.ReadAllText(Path.Combine(raiz, "DiskHealth.cs"));
        Assert.Contains("SystemInfoCollector.ModuleIdText", fonte);
        Assert.Contains("SystemInfoCollector.FirmwareText", fonte);
    }

    [Theory]
    [InlineData("USBSTOR\\DISK", "USB", "Pendrive", "USB")]
    [InlineData("SCSI\\DISKNVME", "SCSI", "SSD 980", "NVMe")]
    [InlineData("IDE\\DISK", "IDE", "Samsung SSD 870", "")]
    [InlineData("SCSI\\DISK", "SCSI", "WDC WD10", "")]
    [InlineData(null, null, null, "")]
    public void BusFallback_SemBusType_NaoExibeInterfaceCrua(
        string? pnp, string? it, string? model, string expected) =>
        Assert.Equal(expected, DiskHealth.BusFallback(pnp, it, model));

    [Theory]
    [InlineData(4294967295.0, 0.0, 1000000.0, null)]
    [InlineData(87600.0, 0.0, 1000000.0, 87600.0)]
    [InlineData(4294967295.0, 0.0, 1000000000.0, null)]
    [InlineData(0.0, 0.0, 10000000.0, 0.0)]
    public void Num_ContadoresDoDiscoSentinelaViraAusencia(
        double v, double min, double max, double? expected) =>
        Assert.Equal(expected, DiskHealth.Num(v, min, max));
}

/// <summary>G-E3 (Onda Refação, Energia): o porquê de o selo do
/// desktop ser "" e nunca null — com "" o VerdictText é vazio (e o
/// DataTrigger do CardTemplate colapsa o selo); com null, o padrão
/// de disco ("SAUDÁVEL") voltaria para um PC sem bateria.</summary>
public sealed class EnergyVerdictTextGuardTests
{
    [Fact]
    public void VerdictText_LabelVazioEhVazio_LabelNullEhPadrao()
    {
        Assert.Equal("", new DiskHealthCard { Label = "" }.VerdictText);
        Assert.Equal("SAUDÁVEL", new DiskHealthCard
        { Label = null, Verdict = DiskVerdict.Good }.VerdictText);
    }
}
