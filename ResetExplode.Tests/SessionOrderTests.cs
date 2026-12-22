using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// MF-ORDEM-AMOSTRAS (item 12 da rodada 2 do Codex): exportar e
/// importar ordenavam as amostras por horário — e a análise de
/// episódio detecta salto de relógio justamente na ORDEM DE
/// GRAVAÇÃO. No ciclo exportar → importar, a evidência do relógio
/// que recuou sumia: a análise contava 0 saltos numa sessão que
/// tinha salto. A ordem de gravação é a prova; quem precisa de
/// ordem de tempo ordena por dentro (a própria análise faz isso
/// depois de contar os saltos).
/// </summary>
public sealed class SessionOrderTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 14, 1, 0, 0, TimeSpan.FromHours(-3));

    private static SensorSample Sample(int seconds, double? cpuTemp = 60) => new(
        T0.AddSeconds(seconds), cpuTemp, 55, 40, 70, 65, 120);

    [Fact]
    public void CicloExportarImportar_PreservaSaltoDeRelogio()
    {
        var recorder = new SensorSessionRecorder();
        recorder.Start(T0);
        recorder.Add(Sample(30, 60));
        recorder.Add(Sample(10, 61)); // relógio recuou no meio da gravação
        recorder.Add(Sample(20, 62));

        string csv = recorder.ToCsv();
        ImportedSession imported = Assert.IsType<ImportedSession>(
            SessionCsvImport.Parse(csv, T0.AddMinutes(10)));

        // A ordem importada é a de gravação, não a de horário.
        Assert.Equal(new double?[] { 60, 61, 62 },
            imported.Samples.Select(s => s.CpuTemperature).ToArray());
        EpisodeAnalysis analysis = SessionEpisodeAnalysis.Analyze(imported.Samples);
        Assert.True(analysis.ClockJumpCount >= 1,
            "a análise deveria enxergar o salto de relógio da sessão exportada");
    }

    [Fact]
    public void Exportar_AmostrasNaOrdemDeGravacao()
    {
        var recorder = new SensorSessionRecorder();
        recorder.Start(T0);
        recorder.Add(Sample(30, 60));
        recorder.Add(Sample(10, 61));

        string[] lines = recorder.ToCsv().TrimEnd('\n').Split('\n');
        Assert.Equal(3, lines.Length);
        Assert.Contains("60.0", lines[1]);
        Assert.Contains("61.0", lines[2]);
    }

    [Fact]
    public void Importar_CsvForaDeOrdem_MantemOrdemDoArquivo()
    {
        // CSV montado à mão, fora de ordem de horário: a importação
        // não "corrige" — a ordem do arquivo é a evidência.
        string csv = SessionCsvImport.HeaderV2 + "\n" +
            Row(30, 60) + "\n" + Row(10, 61) + "\n";
        ImportedSession imported = Assert.IsType<ImportedSession>(
            SessionCsvImport.Parse(csv, T0.AddMinutes(10)));
        Assert.Equal(new double?[] { 60, 61 },
            imported.Samples.Select(s => s.CpuTemperature).ToArray());
    }

    private static string Row(int seconds, double cpuTemp) =>
        FormattableString.Invariant(
            $"{T0.AddSeconds(seconds):yyyy-MM-ddTHH:mm:sszzz};{cpuTemp:0.0};55.0;40.0;70.0;65.0;120.0;;;;;;;;;");
}
