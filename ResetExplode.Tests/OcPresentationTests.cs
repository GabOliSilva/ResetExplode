using System.Globalization;
using System.IO;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>Apresentação pura da aba RESET OC.</summary>
public sealed class OcPresentationTests
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    [Fact]
    public void TituloPresetsEEstado()
    {
        Assert.Equal("GPU", OcPresentation.GpuTitle(null));
        Assert.Equal("GPU · RTX 4070", OcPresentation.GpuTitle("RTX 4070"));
        var presets = OcPresentation.ClockPresets(3000);
        Assert.Equal(4, presets.Count);
        Assert.Null(presets[0].Cap);
        Assert.Equal((uint)2700, presets[1].Cap);
        Assert.Equal((uint)2200, presets[3].Cap);
        // Máximo baixo não transborda para um teto gigante.
        Assert.Equal((uint)0, OcPresentation.ClockPresets(500)[3].Cap);
        Assert.Equal("250 W", OcPresentation.FormatWattsMw(250000, Inv));
        Assert.Equal("—", OcPresentation.FormatWattsMw(null, Inv));
        Assert.Equal("—", OcPresentation.FormatWattsMw(0, Inv));
        Assert.Equal("—", OcPresentation.FormatWattsMw(uint.MaxValue, Inv));
        // Máximo implausível cai no padrão, sem preset absurdo.
        Assert.Equal((uint)2700, OcPresentation.ClockPresets(uint.MaxValue)[1].Cap);
        Assert.Equal((uint)2700, OcPresentation.ClockPresets(0)[1].Cap);
        string state = OcPresentation.GpuStateText(250000, 220000, null, 2800, Inv);
        Assert.Contains("atual 250 W (padrão 220 W)", state);
        Assert.Contains("teto de clock: nenhum", state);
        Assert.Contains("clock máximo atual: 2800 MHz", state);
        Assert.Equal("250 W", OcPresentation.PowerValueText(250.4, Inv));
    }

    [Fact]
    public void ErrosRecentesEEntradas()
    {
        Assert.Contains("Não foi possível ler",
            OcPresentation.RecentErrorsText(new HardwareErrors(0, 0, null, "acesso negado")));
        Assert.Contains("Nenhum erro",
            OcPresentation.RecentErrorsText(new HardwareErrors(0, 0, null, null)));
        string text = OcPresentation.RecentErrorsText(new HardwareErrors(2, 1, "ontem", null));
        string capped = OcPresentation.RecentErrorsText(
            new HardwareErrors(1000, 1000, "ontem", null, WheaCapped: true));
        Assert.Contains("1000+ erros WHEA", capped);
        Assert.Contains("1000 reinícios", capped);
        Assert.Contains("2 erros WHEA · 1 reinício do driver", text);
        Assert.Contains("1 erro WHEA · 1 reinício",
            OcPresentation.RecentErrorsText(new HardwareErrors(1, 1, "ontem", null)));
        Assert.Contains("Último: ontem", text);
        Assert.Equal((true, false), OcPresentation.TargetSelection("cpu"));
        Assert.Equal((false, true), OcPresentation.TargetSelection("gpu"));
        Assert.Equal((true, true), OcPresentation.TargetSelection("both"));
        Assert.Equal((false, false), OcPresentation.TargetSelection(null));
        Assert.Equal(15, OcPresentation.DurationMinutes(null));
        Assert.Equal(15, OcPresentation.DurationMinutes("abc"));
        Assert.Equal(30, OcPresentation.DurationMinutes("30"));
        Assert.Equal("sem descrição", OcPresentation.NormalizeLabel("  "));
        Assert.Equal("PBO -20", OcPresentation.NormalizeLabel(" PBO -20 "));
    }

    [Fact]
    public void StatusVereditoEResultado()
    {
        string status = OcPresentation.StressStatus(true, true,
            TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(15), 85, 0, Inv);
        Assert.Contains("Stress CPU + RAM + GPU · 05:00 de 15:00", status);
        Assert.Contains("máx. CPU 85 °C · máx. GPU —", status);
        Assert.Equal(0.5, OcPresentation.ProgressRatio(
            TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(10)));
        Assert.Equal(0, OcPresentation.ProgressRatio(TimeSpan.Zero, TimeSpan.Zero));
        Assert.Equal("Concluído em 15:00.",
            OcPresentation.CompletedText(TimeSpan.FromMinutes(15), Inv));
        // Minutos totais: 65 min não volta a "05:00"; negativo não exibe.
        Assert.Equal("Concluído em 65:00.",
            OcPresentation.CompletedText(TimeSpan.FromMinutes(65), Inv));
        Assert.Equal("Concluído em 00:00.",
            OcPresentation.CompletedText(TimeSpan.FromMinutes(-59), Inv));
        Assert.Equal("ESTÁVEL", OcPresentation.VerdictTitle(true));
        Assert.Equal("INSTÁVEL", OcPresentation.VerdictTitle(false));
        Assert.Contains("Nenhum erro em 15 min",
            OcPresentation.VerdictWhy(true, TimeSpan.FromMinutes(15), null, Inv));
        Assert.Contains("Motivo: erro WHEA.",
            OcPresentation.VerdictWhy(false, TimeSpan.FromMinutes(15), "erro WHEA", Inv));
        var rows = OcPresentation.ResultRows("PBO -20", 21000, null, 85, 0,
            120, null, new HardwareErrors(0, 0, null, null), Inv);
        Assert.Equal(5, rows.Count);
        Assert.Equal("21,000 pts", rows[1].Value);
        Assert.Equal("estável · PBO -20 · CPU 21,000",
            OcPresentation.Summary(true, "PBO -20", 21000, null, Inv));
        Assert.Equal(1.0, OcPresentation.RecordScore(true));
        Assert.Equal(0.15, OcPresentation.RecordScore(false));
        Assert.Equal("aviso", OcPresentation.HistoryOutcome(false));
    }

    [Fact]
    public void ResultRows_ErroDeLeituraNaoViraZeroETetoLevaMais()
    {
        var erro = OcPresentation.ResultRows("PBO", null, null, 0, 0,
            null, null, new HardwareErrors(0, 0, null, "acesso negado"), Inv);
        Assert.Equal("não lido", erro[^1].Value);
        var teto = OcPresentation.ResultRows("PBO", null, null, 0, 0,
            null, null, new HardwareErrors(1000, 3, null, null,
                WheaCapped: true), Inv);
        Assert.Equal("1000+ / 3", teto[^1].Value);
    }

    [Fact]
    public void RunStats_MaximasEMediasPorAlvo()
    {
        var stats = new OcRunStats();
        stats.Add(cpu: true, gpu: false, 80, 70, 100, 200);
        stats.Add(cpu: true, gpu: false, 85, 75, 120, 220);
        Assert.Equal(85, stats.MaxCpu);
        Assert.Equal(75, stats.MaxGpu); // temperatura acumula mesmo sem alvo GPU
        Assert.Equal(110, stats.AvgCpuW);
        Assert.Null(stats.AvgGpuW); // potência só do alvo testado
    }

    [Fact]
    public void RunStats_AmostraNaoFinitaNaoEnvenenaMaximaNemMedia()
    {
        var stats = new OcRunStats();
        stats.Add(cpu: true, gpu: true, float.NaN, float.PositiveInfinity,
            float.NaN, float.PositiveInfinity);
        stats.Add(cpu: true, gpu: true, 80, 70, 100, 200);
        Assert.Equal(80, stats.MaxCpu);
        Assert.Equal(70, stats.MaxGpu);
        Assert.Equal(100, stats.AvgCpuW);
        Assert.Equal(200, stats.AvgGpuW);
        var rows = OcPresentation.ResultRows("PBO", double.NaN,
            double.PositiveInfinity, float.NaN, float.PositiveInfinity,
            double.NaN, double.PositiveInfinity,
            new HardwareErrors(0, 0, null, null), Inv);
        Assert.Equal(2, rows.Count); // configuração + erros
        Assert.Equal("estável · PBO",
            OcPresentation.Summary(true, "PBO", double.NaN, null, Inv));
    }

    [Fact]
    public void HistoricoCadenciaEFalha()
    {
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        var records = new[]
        {
            new BenchRecord(new DateTime(2026, 12, 13, 8, 5, 0), "oc", 1, "estável"),
            new BenchRecord(new DateTime(2026, 12, 13, 9, 0, 0), "gpu", 100, "cena"),
            new BenchRecord(new DateTime(2026, 12, 12, 7, 30, 0), "oc", 0, "falhou"),
        };
        var items = OcPresentation.HistoryItems(records, inv);
        Assert.Equal(2, items.Count);
        Assert.Equal("13/12 08:05", items[0].Label);
        Assert.Equal("estável", items[0].Value);
        Assert.Equal("12/12 07:30", items[1].Label);

        Assert.True(OcPresentation.ShouldPollHardware(TimeSpan.Zero));
        Assert.False(OcPresentation.ShouldPollHardware(TimeSpan.FromSeconds(4.9)));
        Assert.True(OcPresentation.ShouldPollHardware(TimeSpan.FromSeconds(5)));
        Assert.False(OcPresentation.ShouldPollHardware(TimeSpan.FromSeconds(7)));
        Assert.True(OcPresentation.ShouldPollHardware(TimeSpan.FromSeconds(10)));

        Assert.Equal("a cena de GPU falhou (sem DXR)",
            OcPresentation.GpuSceneFailure("sem DXR"));
        Assert.Equal("a cena de GPU falhou ()", OcPresentation.GpuSceneFailure(null));
        Assert.Equal("RTX", OcPresentation.AdapterName("RTX"));
        Assert.Equal("", OcPresentation.AdapterName(null));
    }

    [Fact]
    public void HistoricoOc_EstadoVazioExplicadoNaPagina()
    {
        string raiz = GuardasContencaoTests.RaizPublica();
        string xaml = File.ReadAllText(Path.Combine(raiz, "MainWindow.xaml"));
        Assert.Contains("OcHistoryEmpty", xaml);
        string oc = File.ReadAllText(Path.Combine(raiz, "MainWindow.Oc.cs"));
        Assert.Contains("OcHistoryEmpty.Visibility = items.Count == 0", oc);
    }
}
