using System.Globalization;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>Blocos de nota e de saúde do painel.</summary>
public sealed class DashSummaryPresentationTests
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    private static readonly DateTime Day = new(2026, 12, 13, 14, 5, 0);

    [Fact]
    public void BuildScores_ComHistorico()
    {
        var runs = new List<BenchRun>
        {
            new(Day, 21000, 2100, false, "CPU"),
            new(Day.AddDays(-1), 20000, 2000, false, "CPU"),
        };
        var records = new List<BenchRecord>
        {
            new(Day, "gpu", 500, "500 pts · 120 FPS"),
            new(Day, "sim", 300, "300 pts"),
        };
        var scores = DashSummaryPresentation.BuildScores(runs, records, Inv);
        Assert.Equal("21,000", scores.Score);
        Assert.Equal("pts · render com vários núcleos · 13/12 14:05", scores.Subtitle);
        Assert.Equal("▲ 1,000", scores.Delta);
        Assert.Equal("2,100 pts", scores.Rows[0].Value);
        Assert.Equal("21,000 pts", scores.Rows[1].Value);
        Assert.Equal("300 pts", scores.Rows[2].Value);
    }

    [Fact]
    public void BuildScores_QuedaESemHistorico()
    {
        var runs = new List<BenchRun>
        {
            new(Day, 19000, null, false, "CPU"),
            new(Day.AddDays(-1), 20000, null, false, "CPU"),
        };
        Assert.Equal("▼ 1,000",
                     DashSummaryPresentation.BuildScores(runs, new List<BenchRecord>(), Inv).Delta);

        var empty = DashSummaryPresentation.BuildScores(
            new List<BenchRun>(), new List<BenchRecord>(), Inv);
        Assert.Equal("—", empty.Score);
        Assert.Equal("", empty.Delta);
        Assert.Equal("rode o RESET BENCH para ter uma nota", empty.Subtitle);
        Assert.All(empty.Rows, r => Assert.Equal("—", r.Value));
    }

    [Fact]
    public void BuildScores_DeltaQueArredondaParaZeroSemSeta()
    {
        // Nota fracionária: diferença menor que meio ponto exibe zero
        // e não pode ganhar seta de melhora/queda.
        foreach (double anterior in new[] { 21000.4, 20999.6, 21000.0 })
        {
            var runs = new List<BenchRun>
            {
                new(Day, 21000, null, false, "CPU"),
                new(Day.AddDays(-1), anterior, null, false, "CPU"),
            };
            Assert.Equal("= 0",
                DashSummaryPresentation.BuildScores(
                    runs, new List<BenchRecord>(), Inv).Delta);
        }
        var subiu = new List<BenchRun>
        {
            new(Day, 21000.6, null, false, "CPU"),
            new(Day.AddDays(-1), 21000, null, false, "CPU"),
        };
        Assert.Equal("▲ 1",
            DashSummaryPresentation.BuildScores(
                subiu, new List<BenchRecord>(), Inv).Delta);
    }

    [Fact]
    public void BuildHealth_TudoCerto()
    {
        var list = DashSummaryPresentation.BuildHealth(
            SensorMonitor.CpuSensorProblem.None, "",
            new HardwareErrors(0, 0, null, null), true, true, 0);
        Assert.Equal(5, list.Count);
        Assert.All(list, item => Assert.True(item.Ok));
        Assert.Equal("Sem erros de hardware", list[1].Title);
    }

    [Fact]
    public void BuildHealth_ProblemasESemColeta()
    {
        var list = DashSummaryPresentation.BuildHealth(
            SensorMonitor.CpuSensorProblem.NotElevated,
            "Falta permissão de administrador. Abra como administrador.",
            new HardwareErrors(2, 1, null, null), false, false, 3);
        Assert.Equal(5, list.Count);
        Assert.All(list, item => Assert.False(item.Ok));
        Assert.Equal("Falta permissão de administrador.", list[0].Detail);
        Assert.Equal("2 WHEA · 1 reinício do driver em 7 dias.", list[1].Detail);
        Assert.Equal("3 números presos por dispositivos antigos.", list[4].Detail);
        var umPreso = DashSummaryPresentation.BuildHealth(
            null, null, new HardwareErrors(0, 0, null, null), null, null, 1);
        Assert.Contains(umPreso,
            i => i.Detail == "1 número preso por dispositivos antigos.");

        // Sem coleta de sensores/ajustes/COM, só o item de erros aparece.
        var partial = DashSummaryPresentation.BuildHealth(
            null, null, new HardwareErrors(0, 0, null, "falhou"), null, null, null);
        var only = Assert.Single(partial);
        Assert.False(only.Ok);
        Assert.Equal("Não foi possível ler o registro do Windows.", only.Detail);
    }

    [Fact]
    public void BuildHealth_ErroDeLeituraNaoAfirmaSemErrosNoTitulo()
    {
        // F03: com a leitura do registro falhando, o detalhe já dizia
        // que não foi possível ler, mas o título afirmava "Sem erros
        // de hardware" — título e detalhe se contradiziam.
        var list = DashSummaryPresentation.BuildHealth(
            null, null, new HardwareErrors(0, 0, null, "falhou"), null, null, null);
        var only = Assert.Single(list);
        Assert.False(only.Ok);
        Assert.Equal("Erros de hardware (7 dias)", only.Title);
        Assert.Equal("Não foi possível ler o registro do Windows.", only.Detail);
    }

    [Fact]
    public void BuildHealth_ErrosNoTetoMostramMais()
    {
        // C-24: contagem que bateu no teto de leitura (1000) é piso,
        // não número exato: o checklist usa CountText ("1000+").
        var list = DashSummaryPresentation.BuildHealth(
            null, null,
            new HardwareErrors(1000, 1000, null, null,
                WheaCapped: true, GpuCapped: true),
            null, null, null);
        var only = Assert.Single(list);
        Assert.False(only.Ok);
        Assert.Equal(
            "1000+ WHEA · 1000+ reinícios do driver em 7 dias.",
            only.Detail);
    }

    [Fact]
    public void StatusText_SemLeituraEhTerceiroEstado()
    {
        // Passo 3 da ordem de 2026-12-19 16:29: item ilegível não é
        // ATENÇÃO (problema lido) — é leitura que faltou, na forma
        // única SEM LEITURA, mesmo se Ok viesse marcado por engano.
        Assert.Equal("SEM LEITURA", new DashCheck("t", "d", false,
            Unreadable: true).StatusText);
        Assert.Equal("SEM LEITURA", new DashCheck("t", "d", true,
            Unreadable: true).StatusText);
        Assert.Equal(DashCheck.NoReadingText, new DashCheck("t", "d", false,
            Unreadable: true).StatusText);
        // O item real de erros com registro ilegível usa o terceiro estado.
        var list = DashSummaryPresentation.BuildHealth(
            null, null, new HardwareErrors(0, 0, null, "falhou"), null, null, null);
        Assert.Equal("SEM LEITURA", Assert.Single(list).StatusText);
    }

    [Fact]
    public void StatusText_PalavraDeEstado()
    {
        Assert.Equal("OK", new DashCheck("t", "d", true).StatusText);
        Assert.Equal("ATENÇÃO", new DashCheck("t", "d", false).StatusText);
        string xaml = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "MainWindow.xaml"));
        Assert.Contains("{Binding StatusText}", xaml);
        Assert.Contains("Lista de verificação da saúde do PC", xaml);
    }

    [Fact]
    public void VerdictPillText_PalavraDeEstadoDoVeredito()
    {
        Assert.Equal("Tudo certo",
            DashSummaryPresentation.VerdictPillText(HomeVerdictKind.AllOk));
        Assert.Equal("Atenção",
            DashSummaryPresentation.VerdictPillText(HomeVerdictKind.Attention));
        Assert.Equal("Problema",
            DashSummaryPresentation.VerdictPillText(HomeVerdictKind.Problem));
        Assert.Equal("Leitura incompleta",
            DashSummaryPresentation.VerdictPillText(HomeVerdictKind.Incomplete));
        Assert.Equal("Sem leitura",
            DashSummaryPresentation.VerdictPillText(HomeVerdictKind.Unknown));
    }
}
