using Xunit;

namespace ResetExplode.Tests;

public sealed class SessionJournalTests
{
    private static readonly DateTimeOffset T0 =
        new(2026, 12, 14, 2, 0, 0, TimeSpan.FromHours(-3));

    private static SensorSample Sample(int second, double gpuLoad = 90) =>
        new(T0.AddSeconds(second), 55, 65, 30, gpuLoad, 40, 120);

    [Fact]
    public void IdaEVolta_ParadaLimpaNaoEInterrompida()
    {
        var lines = new[]
        {
            SessionJournal.StartLine("abc-123", T0),
            SessionJournal.SampleLine(0, Sample(0)),
            SessionJournal.SampleLine(1, Sample(1)),
            SessionJournal.MarkerLine(new SessionMarker(T0.AddSeconds(1), "travou; aqui")),
            SessionJournal.StopLine(T0.AddSeconds(2)),
        };
        RecoveredSession recovered = Assert.IsType<RecoveredSession>(
            SessionJournal.Recover(lines));
        Assert.Equal("abc-123", recovered.Id);
        Assert.False(recovered.Interrupted);
        Assert.Equal(2, recovered.Samples.Count);
        Assert.Equal(90, recovered.Samples[0].GpuLoad);
        Assert.Single(recovered.Markers);
    }

    [Fact]
    public void SemParada_CaudaTruncadaELixo_RecuperaInterrompida()
    {
        var lines = new[]
        {
            SessionJournal.StartLine("xyz", T0),
            SessionJournal.SampleLine(1, Sample(1)),
            SessionJournal.SampleLine(0, Sample(0)),
            SessionJournal.SampleLine(1, Sample(1, gpuLoad: 10)), // repetida: primeira vence
            "lixo qualquer",
            "amostra;2;2026-12-14T02:00:0", // corte no meio da escrita
            "",
        };
        RecoveredSession recovered = Assert.IsType<RecoveredSession>(
            SessionJournal.Recover(lines));
        Assert.True(recovered.Interrupted);
        Assert.Equal(2, recovered.Samples.Count);
        Assert.Equal(T0, recovered.Samples[0].At); // ordenado por sequência
        Assert.Equal(90, recovered.Samples[1].GpuLoad);
    }

    [Fact]
    public void SemInicioValido_NadaParaRecuperar()
    {
        Assert.Null(SessionJournal.Recover(Array.Empty<string>()));
        Assert.Null(SessionJournal.Recover(new[] { "amostra;0;x;;;;;;" }));
    }

    [Fact]
    public void ValorImplausivelViraAusencia()
    {
        var lines = new[]
        {
            SessionJournal.StartLine("a", T0),
            SessionJournal.SampleLine(0,
                new SensorSample(T0, 9999, double.NaN, -5, 90, 40, 120)),
        };
        RecoveredSession recovered = Assert.IsType<RecoveredSession>(
            SessionJournal.Recover(lines));
        Assert.Null(recovered.Samples[0].CpuTemperature);
        Assert.Null(recovered.Samples[0].GpuTemperature);
        Assert.Null(recovered.Samples[0].CpuLoad);
        Assert.Equal(90, recovered.Samples[0].GpuLoad);
    }

    [Fact]
    public void ToleranciaDeFuturo_UsaInstanteInjetado()
    {
        // Âncora fixa em 2030: com o relógio real (2026), início,
        // amostra e marcador seriam todos futuros e descartados; com
        // o instante injetado, a amostra de +4 min é recuperada e o
        // marcador de +6 min (além da tolerância de +5) é descartado.
        var agoraFixo = new DateTimeOffset(2030, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var lines = new[]
        {
            SessionJournal.StartLine("futuro", agoraFixo),
            SessionJournal.SampleLine(0, new SensorSample(
                agoraFixo.AddMinutes(4), 55, 65, 30, 90, 40, 120)),
            SessionJournal.MarkerLine(new SessionMarker(
                agoraFixo.AddMinutes(6), "tarde demais")),
        };
        RecoveredSession recovered = Assert.IsType<RecoveredSession>(
            SessionJournal.Recover(lines, agoraFixo));
        Assert.Equal(agoraFixo, recovered.StartedAt);
        Assert.Single(recovered.Samples);
        Assert.Empty(recovered.Markers);
    }

    [Fact]
    public void InstanteExtremo_LinhaIgnoradaSemDerrubarRecuperacao()
    {
        // Amostra em 0001 e marcador em 9999 derrubavam a análise com
        // AddSeconds além do limite; a recuperação descarta as linhas
        // fora da faixa e mantém as válidas.
        var lines = new[]
        {
            SessionJournal.StartLine("extremo", T0),
            "amostra;0;0001-01-01T00:00:00.000+00:00;55;65;30;90;40;120",
            SessionJournal.SampleLine(1, Sample(1)),
            "marcador;9999-12-31T23:59:59.000+00:00;travou",
            SessionJournal.MarkerLine(new SessionMarker(T0.AddSeconds(1), "ok")),
        };
        RecoveredSession recovered = Assert.IsType<RecoveredSession>(
            SessionJournal.Recover(lines));
        Assert.Single(recovered.Samples);
        Assert.Single(recovered.Markers);
        Assert.Equal("ok", recovered.Markers[0].Label);
    }
}

public sealed class SessionJournalDurableTests
{
    [Fact]
    public void WriteLineDurable_EscreveERecomeca()
    {
        string path = Path.Combine(Path.GetTempPath(),
            "reset-explode-journal-" + Guid.NewGuid().ToString("N") + ".log");
        try
        {
            SessionJournal.WriteLineDurable(path, "inicio;x", append: false);
            SessionJournal.WriteLineDurable(path, "amostra;1", append: true);
            Assert.Equal("inicio;x\namostra;1\n", File.ReadAllText(path));
            SessionJournal.WriteLineDurable(path, "inicio;y", append: false);
            Assert.Equal("inicio;y\n", File.ReadAllText(path));
        }
        finally { try { File.Delete(path); } catch { } }
    }

    [Fact]
    public void Diario_SemAppendAllTextDireto()
    {
        string source = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "MainWindow.History.cs"));
        Assert.DoesNotContain("AppendAllText(JournalPath", source);
        Assert.DoesNotContain("WriteAllText(JournalPath", source);
    }
}
