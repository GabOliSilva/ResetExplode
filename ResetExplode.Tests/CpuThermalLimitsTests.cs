using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// MF-ANCORA-TABELA-TJMAX (E1-03): tabela de TjMax por modelo de CPU.
/// Cada valor esperado aqui foi conferido na página oficial do
/// fabricante (AMD: "Max. Operating Temperature (Tjmax)"; Intel:
/// "TJUNCTION" no ARK) em 2026-12-23 — a URL vive na própria linha da
/// tabela. Modelo fora da tabela cai no rótulo genérico, nunca num
/// limite inventado.
/// </summary>
public sealed class CpuThermalLimitsTests
{
    [Theory]
    [InlineData("AMD Ryzen 5 3600 6-Core Processor", 95)]
    [InlineData("AMD Ryzen 5 3600X 6-Core Processor", 95)]
    [InlineData("AMD Ryzen 5 5600 6-Core Processor", 90)]
    [InlineData("AMD Ryzen 5 5600X 6-Core Processor", 95)]
    [InlineData("AMD Ryzen 5 5600G with Radeon Graphics", 95)]
    [InlineData("AMD Ryzen 7 5800X 8-Core Processor", 90)]
    [InlineData("AMD Ryzen 7 5800X3D 8-Core Processor", 90)]
    [InlineData("AMD Ryzen 7 7700X 8-Core Processor", 95)]
    [InlineData("AMD Ryzen 7 7800X3D 8-Core Processor", 89)]
    [InlineData("Intel(R) Core(TM) i5-11300H @ 3.10GHz", 100)]
    [InlineData("Intel(R) Core(TM) i5-12400F @ 2.50GHz", 100)]
    [InlineData("Intel(R) Core(TM) i5-12600K @ 3.70GHz", 100)]
    [InlineData("Intel(R) Core(TM) i7-12700K @ 3.60GHz", 100)]
    [InlineData("Intel(R) Core(TM) i9-12900K @ 3.20GHz", 100)]
    public void Find_ModeloDaTabela_DevolveLimiteOficial(string cpuName, int expected)
    {
        CpuThermalLimit limit = Assert.IsType<CpuThermalLimit>(CpuThermalLimits.Find(cpuName));
        Assert.Equal(expected, limit.TjMaxC);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("AMD Ryzen 5 4500 6-Core Processor")]
    [InlineData("AMD Ryzen 9 5950X 16-Core Processor")]
    [InlineData("Intel(R) Core(TM) i7-10700K @ 3.80GHz")]
    [InlineData("Processador desconhecido")]
    public void Find_ModeloForaDaTabela_DevolveNulo(string? cpuName)
    {
        Assert.Null(CpuThermalLimits.Find(cpuName));
    }

    [Fact]
    public void Find_TokensInteiros_NaoConfundeModelosVizinhos()
    {
        // 5600 (90) não pode casar a linha do 5600X (95) e vice-versa;
        // 5800X3D é token próprio, não o 5800X com sufixo.
        Assert.Equal(90, CpuThermalLimits.Find("AMD Ryzen 5 5600")!.TjMaxC);
        Assert.Equal(95, CpuThermalLimits.Find("AMD Ryzen 5 5600X")!.TjMaxC);
        Assert.Equal("Ryzen 7 5800X3D",
            CpuThermalLimits.Find("AMD Ryzen 7 5800X3D 8-Core Processor")!.Model);
    }

    [Fact]
    public void Tabela_TodaLinhaTemFonteOficialDoFabricante()
    {
        Assert.NotEmpty(CpuThermalLimits.All);
        foreach (CpuThermalLimit limit in CpuThermalLimits.All)
        {
            Assert.False(string.IsNullOrWhiteSpace(limit.Model));
            Assert.False(string.IsNullOrWhiteSpace(limit.Maker));
            Assert.InRange(limit.TjMaxC, 80, 110);
            Assert.StartsWith("https://www.", limit.SourceUrl);
            Assert.Contains(limit.Maker == "AMD" ? "amd.com" : "intel.com", limit.SourceUrl);
        }
        // Sem modelo repetido: duas linhas com o mesmo nome seriam
        // ambiguidade de curadoria.
        Assert.Equal(CpuThermalLimits.All.Count,
            CpuThermalLimits.All.Select(l => l.Model).Distinct().Count());
    }

    [Theory]
    [InlineData(82.0, 95, "faltam 13 °C para o limite oficial do fabricante (95 °C)")]
    [InlineData(94.2, 95, "faltam 1 °C para o limite oficial do fabricante (95 °C)")]
    [InlineData(95.0, 95, "a leitura está no limite oficial do fabricante (95 °C)")]
    [InlineData(97.0, 95, "a leitura está 2 °C acima do limite oficial do fabricante (95 °C)")]
    [InlineData(96.1, 95, "a leitura está 2 °C acima do limite oficial do fabricante (95 °C)")]
    public void MarginText_MargemPeloLimiteOficial(double temp, int limit, string expected)
    {
        Assert.Equal(expected, CpuThermalLimits.MarginText(temp, limit));
    }

    [Theory]
    [InlineData(null, 95)]
    [InlineData(double.NaN, 95)]
    [InlineData(0.0, 95)]
    [InlineData(-5.0, 95)]
    [InlineData(131.0, 95)]
    [InlineData(82.0, null)]
    public void MarginText_SemLeituraOuSemLimite_DevolveNulo(double? temp, int? limit)
    {
        Assert.Null(CpuThermalLimits.MarginText(temp, limit));
    }

    [Fact]
    public void LimitText_NomeiaLimiteEFabricante()
    {
        CpuThermalLimit limit = CpuThermalLimits.Find("AMD Ryzen 5 3600")!;
        Assert.Equal("limite oficial do fabricante para este modelo: 95 °C (AMD)",
            CpuThermalLimits.LimitText(limit));
    }

    [Fact]
    public void Tracker_ComModeloDaTabela_AlertaCarregaAncoraOficial()
    {
        var tracker = new ThermalAlertTracker
        {
            CpuOfficialLimit = CpuThermalLimits.Find("AMD Ryzen 5 3600 6-Core Processor"),
        };
        var t0 = new DateTimeOffset(2026, 12, 23, 12, 0, 0, TimeSpan.Zero);
        Assert.Empty(tracker.Evaluate(97, null, t0));
        ThermalAlert alert = Assert.Single(tracker.Evaluate(97, null, t0.AddSeconds(30)));
        Assert.Equal(95, alert.OfficialLimitC);
        Assert.Equal("AMD", alert.OfficialMaker);
        string text = ThermalAlertTracker.Describe(alert);
        Assert.Contains("limite oficial do fabricante para este modelo é 95 °C (AMD)", text);
        Assert.Contains("acima do limite oficial do fabricante (95 °C)", text);
        Assert.DoesNotContain("não o limite oficial do seu modelo", text);
    }

    [Fact]
    public void Tracker_SemModelo_AlertaSegueNaFaixaGenerica()
    {
        var tracker = new ThermalAlertTracker();
        var t0 = new DateTimeOffset(2026, 12, 23, 12, 0, 0, TimeSpan.Zero);
        tracker.Evaluate(97, null, t0);
        ThermalAlert alert = Assert.Single(tracker.Evaluate(97, null, t0.AddSeconds(30)));
        Assert.Null(alert.OfficialLimitC);
        Assert.Contains("faixa de referência geral", ThermalAlertTracker.Describe(alert));
    }

    [Fact]
    public void Tracker_AncoraDaCpu_NaoVazaParaAlertaDaGpu()
    {
        var tracker = new ThermalAlertTracker
        {
            CpuOfficialLimit = CpuThermalLimits.Find("AMD Ryzen 5 3600"),
        };
        var t0 = new DateTimeOffset(2026, 12, 23, 12, 0, 0, TimeSpan.Zero);
        tracker.Evaluate(60, 91, t0);
        ThermalAlert alert = Assert.Single(tracker.Evaluate(60, 91, t0.AddSeconds(30)));
        Assert.Equal("GPU", alert.Component);
        Assert.Null(alert.OfficialLimitC);
    }
}
