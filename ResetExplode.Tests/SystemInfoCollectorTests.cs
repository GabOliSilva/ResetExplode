using System.Globalization;
using System.IO;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Informações do sistema: formatadores e estimativas de RAM tolerantes a
/// valores ruins do WMI. Não consulta WMI algum.
/// </summary>
public sealed class SystemInfoCollectorTests : IDisposable
{
    // A cultura é fixada na invariante porque os formatadores exibem
    // na cultura do usuário (posição da casa: o produto está certo) e
    // os textos esperados desta classe usam o ponto decimal. O padrão
    // é o de SensoresDoZeroTests — CultureInfo.CurrentCulture com
    // restauração no Dispose; a forma anterior, via
    // Thread.CurrentThread, não segurou a cultura na rodada em
    // Windows pt-BR (MF-CULTURA: DiskCapacity devolveu "480,1 GB").
    private readonly CultureInfo _previous = CultureInfo.CurrentCulture;

    public SystemInfoCollectorTests() =>
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

    public void Dispose() => CultureInfo.CurrentCulture = _previous;

    [Theory]
    [InlineData(null, "—")]
    [InlineData(0, "—")] // capacidade 0 = WMI sem leitura
    [InlineData(1023, "1023 B")]
    [InlineData(1024, "1 KB")]
    [InlineData(1536, "1.5 KB")]
    [InlineData(1L << 40, "1 TB")]
    [InlineData(-5, "—")]
    [InlineData("abc", "—")]
    public void Bytes_FormataETolera(object? value, string expected) =>
        Assert.Equal(expected, SystemInfoCollector.Bytes(value));

    [Theory]
    [InlineData(null, "—")]
    [InlineData(0, "—")]
    [InlineData(1200, "1.20 V")]
    [InlineData(1350, "1.35 V")]
    [InlineData("abc", "—")]
    public void Volt_Milivolts(object? value, string expected) =>
        Assert.Equal(expected, SystemInfoCollector.Volt(value));

    [Theory]
    [InlineData(26, null, "DDR4")]
    [InlineData(34, null, "DDR5")]
    [InlineData(36, null, "HBM3")] // SMBIOS DSP0134: 36 = HBM3
    [InlineData(0, 26, "DDR4")]
    [InlineData(99, 24, "DDR3")]
    [InlineData(27, null, "LPDDR")]
    [InlineData(28, null, "LPDDR2")]
    [InlineData(29, null, "LPDDR3")]
    [InlineData(30, null, "LPDDR4")]
    [InlineData(32, null, "HBM")]
    [InlineData(33, null, "HBM2")]
    [InlineData(0, 30, "LPDDR4")]
    [InlineData(null, null, "—")]
    [InlineData("abc", "xyz", "—")]
    public void RamType_ComFallbackLegado(object? smbios, object? legacy, string expected) =>
        Assert.Equal(expected, SystemInfoCollector.RamType(smbios, legacy));

    [Theory]
    [InlineData("To be filled by O.E.M.", null)]
    [InlineData("Default string", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    [InlineData("None", null)]
    [InlineData("S4ELNX0T123456", "S4ELNX0T123456")]
    [InlineData("  6.01  ", "6.01")]
    public void FirmwareText_PlaceholderSomeRealFica(string? raw, string? expected) =>
        Assert.Equal(expected, SystemInfoCollector.FirmwareText(raw));

    [Theory]
    [InlineData(8, "DIMM")]
    [InlineData(12, "SO-DIMM")]
    [InlineData(13, "SRIMM")] // tabela CIM: nao e Micro-DIMM
    [InlineData(15, "SSMP")] // tabela CIM: nao e FB-DIMM
    [InlineData(11, "RIMM")]
    [InlineData(9, "TSOP")]
    [InlineData(21, "BGA (soldada)")] // memoria soldada de notebook
    [InlineData(22, "FPBGA (soldada)")]
    [InlineData(0, "—")]
    [InlineData(null, "—")]
    [InlineData(99, "Outro")]
    [InlineData("abc", "—")]
    public void RamForm_Codigos(object? value, string expected) =>
        Assert.Equal(expected, SystemInfoCollector.RamForm(value));

    [Theory]
    [InlineData("CMK32GX5M2B6000C30", 6000)]
    [InlineData("F5-6000J3038F16GX2", 6000)]
    [InlineData("M378A1K43DB2", null)]
    [InlineData("16000", null)]
    [InlineData(null, null)]
    [InlineData("", null)]
    public void SpeedFromPart_PartNumber(string? part, int? expected) =>
        Assert.Equal(expected, SystemInfoCollector.SpeedFromPart(part));

    [Theory]
    [InlineData("DIMM_A2", "A")]
    [InlineData("ChannelB-DIMM1", "B")]
    [InlineData("DIMM 0", null)]
    [InlineData(null, null)]
    [InlineData("", null)]
    public void ChannelOf_Slots(string? locator, string? expected) =>
        Assert.Equal(expected, SystemInfoCollector.ChannelOf(locator));

    [Fact]
    public void ChannelKey_ControladorasIntelSaoCanaisDiferentes()
    {
        // Validação real: relatório dizia canal único com módulos em
        // Controller0-ChannelA e Controller1-ChannelA.
        string? a = SystemInfoCollector.ChannelKey("Controller0-ChannelA-DIMM0");
        string? b = SystemInfoCollector.ChannelKey("Controller1-ChannelA-DIMM0");
        Assert.NotNull(a); Assert.NotNull(b);
        Assert.NotEqual(a, b);
        Assert.Equal("A", SystemInfoCollector.ChannelKey("DIMM_A2"));
        Assert.Null(SystemInfoCollector.ChannelKey("DIMM 0"));
    }

    [Theory]
    [InlineData("GenuineIntel", "Intel")]
    [InlineData("AuthenticAMD", "AMD")]
    [InlineData("CentaurHauls", "CentaurHauls")] // desconhecido passa como veio
    [InlineData(" Intel ", "Intel")] // texto comum so apara
    [InlineData(null, "—")]
    [InlineData("", "—")]
    [InlineData("—", "—")]
    public void CpuMakerName_SemStringCpuid(string? maker, string expected) =>
        Assert.Equal(expected, SystemInfoCollector.CpuMakerName(maker));

    [Theory]
    [InlineData("80CE", "Samsung")]
    [InlineData("0x80CE", "Samsung")]
    [InlineData("80ad", "SK hynix")]
    [InlineData("802C", "Micron")]
    [InlineData("0198", "Kingston")]
    [InlineData("Kingston", "Kingston")] // nome pronto nao muda
    [InlineData("KINGSTON", "Kingston")] // caixa alta da BIOS vira a caixa canonica
    [InlineData("SAMSUNG", "Samsung")]
    [InlineData("kingston", "Kingston")]
    [InlineData("CORSAIR", "Corsair")]
    [InlineData("Asgard", "Asgard")] // desconhecido passa intacto
    [InlineData("04CD", "Não identificado")] // hex fora da tabela nao e nome
    [InlineData("0x80DA", "Não identificado")]
    [InlineData(null, "—")]
    [InlineData("", "—")]
    public void RamMakerName_CodigoJedecViraNome(string? maker, string expected) =>
        Assert.Equal(expected, SystemInfoCollector.RamMakerName(maker));

    [Theory]
    [InlineData("00000000", "—")] // serial nao gravado sai como zeros
    [InlineData("XXXXXXXX", "—")]
    [InlineData("11111111", "—")]
    [InlineData("To be filled by O.E.M.", "—")]
    [InlineData("None", "—")]
    [InlineData("KVR32N22S8/16", "KVR32N22S8/16")] // part number real passa
    [InlineData("  987654321 ", "987654321")]
    [InlineData(null, "—")]
    [InlineData("", "—")]
    public void ModuleIdText_PlaceholderViraSemLeitura(string? value, string expected) =>
        Assert.Equal(expected, SystemInfoCollector.ModuleIdText(value));

    [Theory]
    [InlineData("AM4", "AM4")]
    [InlineData("LGA1700", "LGA1700")]
    [InlineData("U3E1", "Soldado na placa (BGA)")] // Intel movel soldado
    [InlineData("FP6", "Soldado na placa (BGA)")] // AMD movel soldado
    [InlineData("fp7", "Soldado na placa (BGA)")]
    [InlineData("None", null)]
    [InlineData("Other", null)]
    [InlineData("CPU 1", null)]
    [InlineData("SOCKET 0", null)] // placeholder generico da BIOS (relatorio Win10 2026-12-17)
    [InlineData("Socket 12", null)]
    [InlineData("SOCKET", null)]
    [InlineData("LGA1155", "LGA1155")] // soquete real da plataforma passa
    [InlineData(null, null)]
    [InlineData("", null)]
    public void SocketText_GenericoSomeSoldadoExplica(string? value, string? expected) =>
        Assert.Equal(expected, SystemInfoCollector.SocketText(value));

    [Theory]
    [InlineData("Unknown", null)]
    [InlineData("Not Applicable", null)]
    [InlineData("Not Specified", null)]
    [InlineData("System Serial Number", null)]
    [InlineData("1.0", null)]
    [InlineData("To be filled by O.E.M.", null)]
    [InlineData("AN515-57", "AN515-57")]
    [InlineData("IdeaPad Gaming 3 15IHU6", "IdeaPad Gaming 3 15IHU6")]
    [InlineData(null, null)]
    public void MachineText_PlaceholderSomeNomeRealFica(string? value, string? expected) =>
        Assert.Equal(expected, SystemInfoCollector.MachineText(value));

    [Theory]
    [InlineData("Unknown", "—")]
    [InlineData("Not Specified", "—")]
    [InlineData("System Serial Number", "—")]
    public void ModuleIdText_GenericoViraSemLeitura(string? value, string expected) =>
        Assert.Equal(expected, SystemInfoCollector.ModuleIdText(value));

    [Theory]
    [InlineData(null, "Processador não identificado")]
    [InlineData("", "Processador não identificado")]
    [InlineData("   ", "Processador não identificado")]
    public void CpuHeading_SemNomeNaoFicaVazio(string? name, string expected) =>
        Assert.Equal(expected, SystemInfoCollector.CpuHeading(name));

    [Theory]
    [InlineData(null, "Placa de vídeo não identificada")]
    [InlineData("", "Placa de vídeo não identificada")]
    [InlineData("   ", "Placa de vídeo não identificada")]
    public void GpuHeading_SemNomeNaoFicaVazio(string? name, string expected) =>
        Assert.Equal(expected, SystemInfoCollector.GpuHeading(name));

    [Theory]
    [InlineData("To be filled by O.E.M.", false)]
    [InlineData("Default string", false)]
    [InlineData("None", false)]
    [InlineData("AN515-57", true)]
    [InlineData(null, false)]
    [InlineData("—", false)]
    public void Useful_Placeholders(string? value, bool expected) =>
        Assert.Equal(expected, SystemInfoCollector.Useful(value));

    [Fact]
    public void ProfileEstimate_Casos()
    {
        Assert.Contains("DESLIGADO", SystemInfoCollector.ProfileEstimate(4800, 6000, 4800));
        Assert.Contains("ATIVO", SystemInfoCollector.ProfileEstimate(6000, 6000, 6000));
        Assert.Contains("Não foi possível", SystemInfoCollector.ProfileEstimate(0, 6000, 6000));
        Assert.Contains("abaixo", SystemInfoCollector.ProfileEstimate(5200, 0, 5600));
        Assert.Contains("Sem como estimar", SystemInfoCollector.ProfileEstimate(5600, 0, 5600));
    }

    [Fact]
    public void UsedFraction_Limitada()
    {
        Assert.Equal(0.75, SystemInfoCollector.UsedFraction(100, 25));
        Assert.Equal(0, SystemInfoCollector.UsedFraction(0, 0));
        Assert.Equal(0, SystemInfoCollector.UsedFraction(100, 150));
        Assert.Equal(1, SystemInfoCollector.UsedFraction(100, -10));
        Assert.Equal("—", SystemInfoCollector.WmiDate(null));
        Assert.Equal("—", SystemInfoCollector.WmiDate("lixo"));
    }

    [Fact]
    public void BoolText_TraduzBoolDoWmi()
    {
        Assert.Equal("Sim", SystemInfoCollector.BoolText(true));
        Assert.Equal("Não", SystemInfoCollector.BoolText(false));
        Assert.Equal("—", SystemInfoCollector.BoolText(null));
        Assert.Equal("Ryzen 5 3600", SystemInfoCollector.BoolText(" Ryzen 5 3600 "));
    }

    [Fact]
    public void SafeULongESaturatingAdd_CapacidadeDivergenteNaoDerrubaNemTransborda()
    {
        Assert.Equal(16UL << 30, SystemInfoCollector.SafeULong(16UL << 30));
        Assert.Equal(0UL, SystemInfoCollector.SafeULong(null));
        Assert.Equal(0UL, SystemInfoCollector.SafeULong("lixo"));
        Assert.Equal(0UL, SystemInfoCollector.SafeULong(-1L));
        Assert.Equal(30UL, SystemInfoCollector.SaturatingAdd(10, 20));
        Assert.Equal(ulong.MaxValue, SystemInfoCollector.SaturatingAdd(ulong.MaxValue - 1, 10));
        Assert.Equal(ulong.MaxValue, SystemInfoCollector.SaturatingAdd(ulong.MaxValue, ulong.MaxValue));
    }

    [Fact]
    public void PositiveTextEResolutionText_ZeroViraSemLeitura()
    {
        Assert.Equal("3600 MHz", SystemInfoCollector.PositiveText(3600, "MHz"));
        Assert.Equal("—", SystemInfoCollector.PositiveText(0, "MHz"));
        Assert.Equal("—", SystemInfoCollector.PositiveText(null, "KB"));
        Assert.Equal("—", SystemInfoCollector.PositiveText("lixo", "KB"));
        Assert.Equal("1920x1080 @ 60 Hz",
            SystemInfoCollector.ResolutionText(1920, 1080, 60));
        Assert.Equal("—", SystemInfoCollector.ResolutionText(0, 0, 0));
        Assert.Equal("—", SystemInfoCollector.ResolutionText(1920, null, 60));
    }
}

public sealed class SystemInfoEccTests
{
    [Fact]
    public void Ecc_TresEstados()
    {
        Assert.Equal("O Windows não informou",
            SystemInfoCollector.EccText(new[] { (0, 0), (0, 0) }));
        Assert.Equal("Não",
            SystemInfoCollector.EccText(new[] { (64, 64) }));
        Assert.Equal("Sim (correção de erros)",
            SystemInfoCollector.EccText(new[] { (64, 64), (64, 72) }));
        Assert.Equal("O Windows não informou",
            SystemInfoCollector.EccText(Array.Empty<(int, int)>()));
    }

    [Fact]
    public void PaginaSistema_EstadoDeLeituraEFalhaNoCorpo()
    {
        string raiz = GuardasContencaoTests.RaizPublica();
        string xaml = File.ReadAllText(Path.Combine(raiz, "MainWindow.xaml"));
        Assert.Contains("Detectando o hardware e o software", xaml);
        Assert.Contains("InfoEmpty", xaml);
        string cs = File.ReadAllText(Path.Combine(raiz, "MainWindow.xaml.cs"));
        Assert.Contains("InfoEmpty.Visibility = Visibility.Collapsed", cs);
        Assert.Contains("Feche e abra o programa de novo", cs);
    }

    [Theory]
    [InlineData(6, "6")]
    [InlineData(12, "12")]
    [InlineData(0, "—")]
    [InlineData(-1, "—")]
    [InlineData(null, "—")]
    [InlineData("abc", "—")]
    public void CountText_ZeroOuAusenteEhSemLeitura(object? v, string expected) =>
        Assert.Equal(expected, SystemInfoCollector.CountText(v));

    [Theory]
    [InlineData("F.12", "F.12")]
    [InlineData("ALASKA - 1072009", "ALASKA - 1072009")]
    [InlineData("Default string", null)]
    [InlineData("To be filled by O.E.M.", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void FirmwareText_PlaceholderDeBiosSome(string? v, string? expected) =>
        Assert.Equal(expected, SystemInfoCollector.FirmwareText(v));

    [Theory]
    [InlineData(1, "1920x1080")]
    [InlineData(0, "1920x1080")]
    [InlineData(23, "1920x1080")]
    [InlineData(1001, "1920x1080")]
    [InlineData(24, "1920x1080 @ 24 Hz")]
    [InlineData(60, "1920x1080 @ 60 Hz")]
    public void ResolutionText_TaxaSentinelaNaoViraMedicao(int hz, string expected) =>
        Assert.Equal(expected, SystemInfoCollector.ResolutionText(1920, 1080, hz));


    [Fact]
    public void SecaoMonitor_FalhaDoEdidDegradaParaAusenciaSemErro()
    {
        string raiz = GuardasContencaoTests.RaizPublica();
        string cs = File.ReadAllText(Path.Combine(raiz, "SystemInfoCollector.cs"));
        Assert.Contains("Falha ao ler os monitores (EDID)", cs);
        Assert.Contains("MonitorId.ShouldShowAbsence(collected)", cs);
        Assert.Contains("n.Add(MonitorId.AbsenceText)", cs);
    }

    [Fact]
    public void ModosDoMonitor_TaxaUsaReguaUnicaDoNotebookParsing()
    {
        // A taxa dos modos do EDID (QueryMonitorModes) era calculada
        // inline, sem a faixa plausível de 1–1000 Hz do
        // NotebookParsing.RefreshHz: um racional malformado (ex.:
        // 5000/1) virava 5000 Hz no SourceMode, vencia o desempate
        // de área do NativeModeText contra o modo real e a taxa
        // verdadeira do modo nativo sumia do texto (ScreenText só
        // exibe 24–1000 Hz). Régua única: quem lê o racional do
        // EDID é o RefreshHz, cuja faixa já tem teste próprio.
        string raiz = GuardasContencaoTests.RaizPublica();
        string cs = File.ReadAllText(Path.Combine(raiz, "SystemInfoCollector.cs"));
        Assert.Contains("NotebookParsing.RefreshHz(r[\"Numerator\"], r[\"Denominator\"])", cs);
        Assert.DoesNotContain("(int)Math.Round((double)num / den)", cs);
    }

    [Theory]
    [InlineData(null, "—")]
    [InlineData(0, "—")]
    [InlineData(-5, "—")]
    [InlineData("abc", "—")]
    [InlineData(480103981056L, "480.1 GB")] // SSD nominal de 480 GB (PC de referência)
    [InlineData(256060514304L, "256.1 GB")]
    [InlineData(1000204886016L, "1 TB")]
    public void DiskCapacity_EscalaDecimalDaCapacidadeNominal(object? value, string expected) =>
        Assert.Equal(expected, SystemInfoCollector.DiskCapacity(value));

    [Fact]
    public void DiskCapacity_IgualAoFmtSizeDaSaude()
    {
        // O mesmo disco, o mesmo texto nas duas páginas.
        Assert.Equal(DiskHealth.FmtSize(480103981056L),
            SystemInfoCollector.DiskCapacity(480103981056L));
        Assert.Equal(DiskHealth.FmtSize(256060514304L),
            SystemInfoCollector.DiskCapacity(256060514304L));
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(-1, true)]
    [InlineData(1, false)]
    [InlineData(3, false)]
    public void ShouldShowSectionAbsence_SoComZeroOuMenos(int collected, bool expected) =>
        Assert.Equal(expected, SystemInfoCollector.ShouldShowSectionAbsence(collected));

    [Fact]
    public void SecoesDoSistema_VaziasExplicamAusencia()
    {
        // C-7: CollectOs/CollectCpu/CollectGpu/CollectDisks nao
        // adicionavam linha de ausencia quando a consulta voltava
        // vazia (ou so com adaptador virtual, na GPU): a categoria
        // abria com titulo e cartao vazio.
        string raiz = GuardasContencaoTests.RaizPublica();
        string cs = File.ReadAllText(Path.Combine(raiz, "SystemInfoCollector.cs"));
        Assert.Contains("Sistema operacional não identificado pelo Windows", cs);
        Assert.Contains("Processador não identificado", cs);
        Assert.Contains("Nenhuma placa de vídeo identificada", cs);
        Assert.Contains("Nenhum disco identificado", cs);
    }
}

