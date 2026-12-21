using System.Globalization;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Sessão de jogo persistida/exportável: agregados e CSV por segundo,
/// sem nome de processo ou núcleo textual.
/// </summary>
public sealed class SessionExportTests
{
    private static BottleneckSession Session()
    {
        var session = new BottleneckSession { Duration = TimeSpan.FromMinutes(1) };
        // Padrão repetido 4x: 12 amostras, acima do mínimo de diagnóstico.
        for (int i = 0; i < 4; i++)
        {
        session.Add(new LoadSample(
            GpuLoad: 95, CpuTotal: 40, CpuMaxCore: 60, BusiestCore: "núcleo 3",
            VramPct: 50, RamPct: 55, GpuTemp: 70, CpuTemp: 65,
            GpuThermalCap: false, Fps: 100));
        session.Add(new LoadSample(
            GpuLoad: 96, CpuTotal: 45, CpuMaxCore: 65, BusiestCore: "núcleo 4",
            VramPct: 60, RamPct: 60, GpuTemp: 74, CpuTemp: 68,
            GpuThermalCap: false, Fps: 120));
        session.Add(new LoadSample(
            GpuLoad: 50, CpuTotal: 95, CpuMaxCore: 99, BusiestCore: "núcleo 1",
            VramPct: 60, RamPct: 62, GpuTemp: 72, CpuTemp: 70,
            GpuThermalCap: false, Fps: 80));
        }
        return session;
    }

    [Fact]
    public void Build_AgregadosDistribuicaoESeveridade()
    {
        var history = SessionExport.Build(Session(), CultureInfo.InvariantCulture);

        Assert.Equal("Sessão de jogo (gargalo)", history.Title);
        Assert.Equal("sucesso", history.Severity); // GPU é o limitador principal
        Assert.Equal(1, history.Metrics["jogo:duracaoMin"]);
        Assert.Equal(12, history.Metrics["jogo:amostras"]);
        Assert.Equal(100, history.Metrics["jogo:fpsMedio"]);
        Assert.Equal(80, history.Metrics["jogo:fpsMinimo"]);
        Assert.Equal(120, history.Metrics["jogo:fpsMaximo"]);
        Assert.Equal(74, history.Metrics["jogo:tempMaxGpuC"]);
        Assert.Equal(70, history.Metrics["jogo:tempMaxCpuC"]);
        Assert.Equal(60, history.Metrics["jogo:vramMaxPct"]);
        Assert.Equal(100.0 * 2 / 3, history.Metrics["jogo:tempoGpuPct"], precision: 6);
        Assert.Equal(100.0 / 3, history.Metrics["jogo:tempoCpuPct"], precision: 6);
        Assert.Contains("GPU no limite", history.Summary);
        Assert.DoesNotContain("núcleo", history.Summary);
    }

    [Fact]
    public void Build_SemJogoNaoInventaDiagnostico()
    {
        var session = new BottleneckSession { Duration = TimeSpan.FromMinutes(1) };
        for (int i = 0; i < 10; i++)
            session.Add(new LoadSample(
                GpuLoad: 5, CpuTotal: 100, CpuMaxCore: 100, BusiestCore: null,
                VramPct: 10, RamPct: 50, GpuTemp: 40, CpuTemp: 60,
                GpuThermalCap: false, Fps: null));
        var history = SessionExport.Build(session, CultureInfo.InvariantCulture);
        Assert.Equal("aviso", history.Severity);
        Assert.Contains("sem jogo detectado", history.Summary);
        Assert.Equal(0, history.Metrics["jogo:amostrasComJogo"]);
        Assert.False(history.Metrics.ContainsKey("jogo:usoCpuMedioPct"));
        Assert.False(history.Metrics.ContainsKey("jogo:limitadorPrincipalPct"));
        Assert.False(history.Metrics.ContainsKey("jogo:tempoCpuPct"));
    }

    [Fact]
    public void Csv_PorSegundoSemProcessoOuNucleo()
    {
        string csv = SessionExport.Csv(Session());
        string[] lines = csv.TrimEnd().Split('\n');

        Assert.Equal(13, lines.Length);
        Assert.StartsWith("amostra,limitador,fps,gpu_pct", lines[0]);
        Assert.StartsWith("0,Gpu,100,95,40,60,50,55,70,65,0", lines[1].TrimEnd('\r'));
        Assert.StartsWith("2,Cpu,80,50,95,99,60,62,72,70,0", lines[3].TrimEnd('\r'));
        Assert.DoesNotContain("núcleo", csv);
        Assert.DoesNotContain(".exe", csv, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Build_CsvSessaoVaziaENulos()
    {
        var empty = new BottleneckSession();
        var history = SessionExport.Build(empty, CultureInfo.InvariantCulture);
        Assert.Equal("erro", history.Severity);
        Assert.Equal(0, history.Metrics["jogo:amostras"]);
        Assert.False(history.Metrics.ContainsKey("jogo:limitadorPrincipalPct"));
        Assert.Single(SessionExport.Csv(empty).TrimEnd().Split('\n'));

        var session = new BottleneckSession { Duration = TimeSpan.FromMinutes(3) };
        session.Add(new LoadSample(
            null, null, null, "núcleo 2", double.NaN, null, null, null, false, null));
        string csv = SessionExport.Csv(session);
        Assert.Contains("0,SemJogo,,,,,,,,,0", csv);
        var withNulls = SessionExport.Build(session, CultureInfo.InvariantCulture);
        Assert.All(withNulls.Metrics.Values, value => Assert.True(double.IsFinite(value)));
    }

    [Fact]
    public void Csv_SemFpsNaoAfirmaLimitador()
    {
        // Validação real: sessão inteira sem FPS exportava "Capped"
        // em todas as linhas, como se houvesse diagnóstico.
        var session = new BottleneckSession { Duration = TimeSpan.FromMinutes(1) };
        session.Add(new LoadSample(10, 50, null, null, 4, 47, 54, null, false, null));
        session.Add(new LoadSample(null, null, null, null, null, null, null, null, false, 60));
        string csv = SessionExport.Csv(session);
        Assert.Contains("0,SemJogo,,10,50", csv);
        Assert.Contains("1,SemSensor,60", csv);
        Assert.DoesNotContain("Capped", csv);
    }


    [Fact]
    public void Csv_CappedSemCargaGpuCpuViraLeituraParcial()
    {
        // C-22/C-23: FPS + só RAM classifica Capped por ausência, mas
        // SupportsDiagnosis exige GPU+CPU: o CSV não afirma "Capped".
        // Com carga de GPU e CPU lidas, o Capped legítimo permanece.
        var parcial = new BottleneckSession { Duration = TimeSpan.FromMinutes(1) };
        parcial.Add(new LoadSample(null, null, null, null, null, 47, null, null, false, 60));
        string csvParcial = SessionExport.Csv(parcial);
        Assert.Contains("0,LeituraParcial,60", csvParcial);
        Assert.DoesNotContain("Capped", csvParcial);

        var completo = new BottleneckSession { Duration = TimeSpan.FromMinutes(1) };
        completo.Add(new LoadSample(40, 35, null, null, 20, 47, 60, 55, false, 60));
        Assert.Contains("0,Capped,60,40,35", SessionExport.Csv(completo));
    }

    [Fact]
    public void Fonte_ConcluirGravaJogoECancelarNao()
    {
        string root = GuardasContencaoTests.RaizPublica();
        string ui = File.ReadAllText(Path.Combine(root, "MainWindow.xaml.cs"));
        Assert.Contains("History.RecordSafe(\"jogo\", history.Title", ui);
        int finish = ui.IndexOf("private void FinishBottleneckSession", StringComparison.Ordinal);
        int record = ui.IndexOf("History.RecordSafe(\"jogo\"", StringComparison.Ordinal);
        Assert.True(finish >= 0 && record > finish,
            "o evento de jogo precisa nascer só na conclusão da sessão");
        string xaml = File.ReadAllText(Path.Combine(root, "MainWindow.xaml"));
        Assert.Contains("Exportar sessão (CSV)", xaml);
    }
}

