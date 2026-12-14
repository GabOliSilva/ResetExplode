using Xunit;

namespace ResetExplode.Tests;

/// <summary>Sessão v2: clocks, ventoinhas e RAM sem quebrar arquivos v1.</summary>
public sealed class SessionV2Tests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 14, 7, 0, 0, TimeSpan.FromHours(-3));

    private static SensorSample Full() => new(T0, 60, 55, 40, 70, 65, 120,
        CpuClockMhz: 4192, GpuClockMhz: 1350, GpuFanRpm: 0, GpuFanCommandPct: 45,
        BoardFan1Rpm: 2158, BoardFan2Rpm: 0, RamLoadPct: 62.5, RamUsedGb: 10.2);

    [Fact]
    public void CsvV2_IdaEVoltaPreservaNovosCamposEZeroRpm()
    {
        var recorder = new SensorSessionRecorder();
        recorder.Start(T0);
        recorder.Add(Full());
        recorder.Mark("clique", T0.AddSeconds(1), SessionMarkerKind.CliqueBarulho);
        string csv = recorder.ToCsv();
        Assert.StartsWith(SessionCsvImport.HeaderV2, csv);
        ImportedSession? imported = SessionCsvImport.Parse(csv);
        Assert.NotNull(imported);
        SensorSample s = Assert.Single(imported!.Samples);
        Assert.Equal(4192, s.CpuClockMhz);
        Assert.Equal(0, s.GpuFanRpm);
        Assert.Equal(0, s.BoardFan2Rpm);
        Assert.Equal(2158, s.BoardFan1Rpm);
        Assert.Equal(62.5, s.RamLoadPct);
        Assert.Single(imported.Markers);
    }

    [Fact]
    public void CsvV1_ContinuaLegivelComNovosCamposAusentes()
    {
        string csv = SessionCsvImport.Header + "\n" +
            "2026-12-14T07:00:00-03:00;60.0;55.0;40.0;70.0;65.0;120.0;\n";
        ImportedSession? imported = SessionCsvImport.Parse(csv);
        Assert.NotNull(imported);
        SensorSample s = Assert.Single(imported!.Samples);
        Assert.Equal(60, s.CpuTemperature);
        Assert.Null(s.CpuClockMhz);
        Assert.Null(s.GpuFanRpm);
        Assert.Null(s.RamLoadPct);
    }

    [Fact]
    public void DiarioV2_IdaEVoltaEDiarioV1Legivel()
    {
        var lines = new[]
        {
            SessionJournal.StartLine("abc", T0),
            SessionJournal.SampleLine(0, Full()),
            SessionJournal.StopLine(T0.AddSeconds(2)),
        };
        RecoveredSession? recovered = SessionJournal.Recover(lines);
        Assert.NotNull(recovered);
        Assert.False(recovered!.Interrupted);
        Assert.Equal(4192, recovered.Samples[0].CpuClockMhz);
        Assert.Equal(0, recovered.Samples[0].BoardFan2Rpm);

        string v1 = "amostra;0;2026-12-14T07:00:00.000-03:00;60.0;55.0;40.0;70.0;65.0;120.0";
        RecoveredSession? old = SessionJournal.Recover(
            new[] { SessionJournal.StartLine("abc", T0), v1 });
        Assert.NotNull(old);
        Assert.True(old!.Interrupted);
        Assert.Null(old.Samples[0].CpuClockMhz);
    }

    [Fact]
    public void NovosCamposImplausiveis_ViramAusenciaSemApagarZeroValido()
    {
        var recorder = new SensorSessionRecorder();
        recorder.Start(T0);
        recorder.Add(new SensorSample(T0, 60, 55, 40, 70, 65, 120,
            CpuClockMhz: 99999, GpuClockMhz: double.NaN, GpuFanRpm: -1,
            GpuFanCommandPct: 150, BoardFan1Rpm: 0, BoardFan2Rpm: 99999,
            RamLoadPct: -5, RamUsedGb: 99999));
        SessionSummary summary = recorder.Stop(T0);
        Assert.Null(summary.CpuClockMhz);
        Assert.Null(summary.GpuClockMhz);
        Assert.Null(summary.GpuFanRpm);
        Assert.Null(summary.GpuFanCommandPct);
        Assert.NotNull(summary.BoardFan1Rpm);
        Assert.Equal(0, summary.BoardFan1Rpm!.Max);
        Assert.Null(summary.BoardFan2Rpm);
        Assert.Null(summary.RamLoadPct);
        Assert.Null(summary.RamUsedGb);
    }
}
