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
    [InlineData(3L, "Chumbo-ácido")]
    [InlineData(4L, "NiCd")]
    [InlineData(5L, "NiMH")]
    [InlineData(6L, "Íon-lítio")]
    [InlineData(7L, "Zinco-ar")]
    [InlineData(8L, "Polímero de lítio")]
    [InlineData(1L, "—")]
    [InlineData(null, "—")]
    public void ChemistryName_TabelaWmi(long? code, string expected) =>
        Assert.Equal(expected, BatteryInfo.ChemistryName(code));

    [Theory]
    [InlineData("To be filled by O.E.M.", null)]
    [InlineData("Default string", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    [InlineData("LG Chem", "LG Chem")]
    [InlineData("  LGC  ", "LGC")]
    public void BatteryText_PlaceholderSomeRealFica(string? raw, string? expected) =>
        Assert.Equal(expected, BatteryInfo.BatteryText(raw));

    [Theory]
    [InlineData(1L, "Descarregando")]
    [InlineData(2L, "Na tomada")]
    [InlineData(3L, "Totalmente carregada")]
    [InlineData(4L, "Carga baixa")]
    [InlineData(5L, "Carga crítica")]
    [InlineData(6L, "Carregando")]
    [InlineData(9L, "Carregando")]
    [InlineData(11L, "Parcialmente carregada")]
    [InlineData(10L, "—")]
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
    [InlineData(14.4, DiskVerdict.Good, "SAUDÁVEL")]
    [InlineData(15.0, DiskVerdict.Good, "SAUDÁVEL")]
    [InlineData(29.4, DiskVerdict.Good, "SAUDÁVEL")]
    [InlineData(29.6, DiskVerdict.Warning, "ATENÇÃO")] // exibe 30%
    [InlineData(30.0, DiskVerdict.Warning, "ATENÇÃO")]
    [InlineData(49.4, DiskVerdict.Warning, "ATENÇÃO")]
    [InlineData(49.6, DiskVerdict.Critical, "DESGASTADA")] // exibe 50%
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
    [InlineData(125L, false, "2h 05min")]
    [InlineData(60L, false, "1h 00min")]
    [InlineData(45L, false, "0h 45min")]
    [InlineData(125L, true, null)]          // na tomada não estima autonomia
    [InlineData(71582788L, false, null)]    // sentinela de desconhecido do WMI
    [InlineData(0L, false, null)]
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

    [Fact]
    public void DesgasteImplausivel_NaoViraVeredito()
    {
        Assert.Equal(DiskVerdict.Unknown, BatteryInfo.ClassifyWear(double.NaN, null).Verdict);
        Assert.Equal(DiskVerdict.Unknown, BatteryInfo.ClassifyWear(150, null).Verdict);
        Assert.Equal(DiskVerdict.Unknown, BatteryInfo.ClassifyWear(-5, null).Verdict);
        Assert.Contains("quase não segura", BatteryInfo.ClassifyWear(99, null).Reason);
        Assert.Equal(0, BatteryInfo.WearPercent(100, 50000));
        Assert.Equal(50, BatteryInfo.WearPercent(100, 50));
    }

    [Theory]
    [InlineData(0L, 0L)]
    [InlineData(55L, 55L)]
    [InlineData(100L, 100L)]
    [InlineData(101L, null)]
    [InlineData(255L, null)] // sentinela de driver
    [InlineData(-1L, null)]
    [InlineData(null, null)]
    public void ChargePercent_SoFaixaPlausivel(long? pct, long? expected) =>
        Assert.Equal(expected, BatteryInfo.ChargePercent(pct));

    [Theory]
    [InlineData(50000L, 50000L)]
    [InlineData(0L, null)]
    [InlineData(-1L, null)]
    [InlineData(null, null)]
    public void PositiveOrNull_CapacidadeECiclos(long? value, long? expected) =>
        Assert.Equal(expected, BatteryInfo.PositiveOrNull(value));

    [Theory]
    [InlineData(50000L, 1000000L, 50000L)]
    [InlineData(800L, 100000L, 800L)]
    [InlineData(4294967295L, 1000000L, null)] // sentinela 0xFFFFFFFF
    [InlineData(4294967295L, 100000L, null)]
    [InlineData(0L, 100000L, null)]
    [InlineData(-1L, 100000L, null)]
    [InlineData(null, 100000L, null)]
    public void BoundedOrNull_SentinelaNaoViraLeitura(long? value, long max, long? expected) =>
        Assert.Equal(expected, BatteryInfo.BoundedOrNull(value, max));

    [Fact]
    public void SnapshotFrom_AplicaAsMesmasReguasDoRead()
    {
        // Sentinelas de driver viram ausência nos dois caminhos.
        var s = BatteryInfo.SnapshotFrom(4294967295L, 50000L, 255L, false);
        Assert.Null(s.WearPercent);
        Assert.Null(s.ChargePercent);
        Assert.False(s.OnAc);
        var s2 = BatteryInfo.SnapshotFrom(50000L, 4294967295L, -1L, true);
        Assert.Null(s2.WearPercent);
        Assert.Null(s2.ChargePercent);
        Assert.True(s2.OnAc);
        // Leitura plausível passa intacta: 50.000 -> 25.000 = 50% de desgaste.
        var ok = BatteryInfo.SnapshotFrom(50000L, 25000L, 80L, false);
        Assert.Equal(50, ok.WearPercent);
        Assert.Equal(80L, ok.ChargePercent);
        // Capacidade acima do projeto (bateria nova) é 0 de desgaste.
        Assert.Equal(0, BatteryInfo.SnapshotFrom(50000L, 52000L, 100L, true).WearPercent);
        // Sem dado nenhum: tudo ausente, sem inventar número.
        var none = BatteryInfo.SnapshotFrom(null, null, null, false);
        Assert.Null(none.WearPercent);
        Assert.Null(none.ChargePercent);
    }

    // ---- Guardas da refação de Energia (Onda Refação, spec §2.5) ----

    // G-E2: a decisão do selo/corpo do cartão "Energia" é pura.
    // Desktop provado (0 baterias, sem falha): selo "" e o texto de
    // estado vazio abrindo o corpo. Falha das duas fontes: "SEM
    // LEITURA" e NENHUM texto de desktop. Com bateria: "EM USO".
    [Fact]
    public void EnergyCardLabel_DesktopVazioNotebookEFalha()
    {
        Assert.Equal("", BatteryInfo.EnergyCardLabel(0, batteryUnknown: false));
        Assert.Equal("SEM LEITURA", BatteryInfo.EnergyCardLabel(0, batteryUnknown: true));
        Assert.Equal("EM USO", BatteryInfo.EnergyCardLabel(1, batteryUnknown: false));
        Assert.Equal("EM USO", BatteryInfo.EnergyCardLabel(2, batteryUnknown: false));
    }

    [Fact]
    public void EnergyCardReasons_DesktopComecaComEstadoVazio()
    {
        string r = BatteryInfo.EnergyCardReasons(0, batteryUnknown: false, "Equilibrado");
        Assert.StartsWith(BatteryInfo.DesktopEmptyText, r);
        Assert.Contains("Plano de energia ativo: Equilibrado.", r);
        Assert.Contains("O consumo da fonte (PSU)", r);
    }

    [Fact]
    public void EnergyCardReasons_FalhaNaoViraDesktop()
    {
        string r = BatteryInfo.EnergyCardReasons(0, batteryUnknown: true, plan: null);
        Assert.DoesNotContain(BatteryInfo.DesktopEmptyText, r);
        Assert.Contains("A leitura de bateria do Windows falhou", r);
        Assert.Contains("Plano de energia não identificado.", r);
    }

    [Fact]
    public void EnergyCardReasons_NotebookSemTextoDeDesktop()
    {
        string r = BatteryInfo.EnergyCardReasons(1, batteryUnknown: false, "Alto desempenho");
        Assert.DoesNotContain(BatteryInfo.DesktopEmptyText, r);
        Assert.DoesNotContain("RESET OTIMIZA", r); // plano já é alto desempenho
    }

    // G-E4 (parte já fixada; a ordem fina de "Fonte de energia" e dos
    // sensores aguarda P-E1): no desktop com plano conhecido há UM
    // cartão "Energia" e a métrica do plano está DENTRO dele.
    [Fact]
    public void BuildEnergyCard_CartaoUnicoComPlanoDentro()
    {
        var metrics = new List<KeyValuePair<string, string>>
        {
            new("Fonte de energia", "Tomada (PC de mesa)"),
            new("Plano de energia", "Equilibrado"),
        };
        var card = BatteryInfo.BuildEnergyCard(0, batteryUnknown: false,
            "Equilibrado", metrics);
        Assert.Equal("Energia", card.Title);
        Assert.Equal("", card.Label);
        Assert.Equal("", card.VerdictText);
        Assert.Contains(card.Metrics,
            m => m.Key == "Plano de energia" && m.Value == "Equilibrado");
    }
}

/// <summary>
/// MF-BATERIA-HIGIENE (estudo de código, frente 28): guardas de fiação
/// dos dois trechos corrigidos em BatteryInfo — a conversão de campo
/// ilegível registra WarnOnce (não some em silêncio) e a enumeração
/// WMI não descarta o objeto de novo (o WmiQuery.Objects já descarta
/// exatamente uma vez via WmiEnumeration.WithDisposal).
/// </summary>
public sealed class BatteryInfoHigieneGuardTests
{
    private static string FonteBatteryInfo() =>
        File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "BatteryInfo.cs"))
            .Replace("\r\n", "\n");

    [Fact]
    public void ConversaoDeCampoIlegivelRegistraWarnOnce()
    {
        string fonte = FonteBatteryInfo();
        Assert.Contains("AppLog.WarnOnce(\"bateria-campo\"", fonte);
        Assert.Contains("Campo de bateria ilegível virou ausente", fonte);
    }

    [Fact]
    public void EnumeracaoWmiNaoDescartaObjetoDeNovo()
    {
        string fonte = FonteBatteryInfo();
        Assert.DoesNotContain("o.Dispose()", fonte);
        Assert.Contains("WmiQuery.Objects(s)", fonte);
    }
}
