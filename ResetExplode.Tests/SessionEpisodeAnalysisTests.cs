using Xunit;

namespace ResetExplode.Tests;

public sealed class SessionEpisodeAnalysisTests
{
    private static readonly DateTimeOffset T0 =
        new(2026, 12, 14, 2, 0, 0, TimeSpan.Zero);

    private static List<SensorSample> Series(
        int seconds, Func<int, (double GpuTemp, double GpuLoad, double GpuPower)> shape)
    {
        var samples = new List<SensorSample>();
        for (int i = 0; i < seconds; i++)
        {
            var (temp, load, power) = shape(i);
            samples.Add(new SensorSample(
                T0.AddSeconds(i), 55, temp, 30, load, 40, power));
        }
        return samples;
    }

    [Fact]
    public void SaltoDeCargaSemAquecimento_IndicioDeEnergia()
    {
        // Repouso por 4 min, salto para carga cheia nos últimos 20 s, fria.
        var samples = Series(300, i => i < 280 ? (45, 10, 30) : (58, 99, 150));
        EpisodeAnalysis analysis = SessionEpisodeAnalysis.Analyze(samples);
        Assert.True(analysis.GpuLoadP95LastMinute >= 90);
        Assert.True(analysis.LargestGpuPowerJumpInTenSeconds >= 40);
        Assert.Contains(analysis.Hints, h => h.Contains("entrega de energia"));
        Assert.Contains("Assinatura do episódio",
            SessionEpisodeAnalysis.Describe(analysis));
    }

    [Fact]
    public void AquecimentoProlongado_IndicioTermico()
    {
        var samples = Series(300, i => (60 + i * 0.1, 95, 140));
        EpisodeAnalysis analysis = SessionEpisodeAnalysis.Analyze(samples);
        Assert.True(analysis.GpuTemperatureMaxLastFiveMinutes >= 83);
        Assert.True(analysis.GpuTemperatureSlopePerMinute >= 2);
        Assert.Contains(analysis.Hints, h => h.Contains("limite térmico"));
    }

    [Fact]
    public void SessaoCurtaEVazia_NaoAfirmaAssinatura()
    {
        EpisodeAnalysis empty = SessionEpisodeAnalysis.Analyze(
            Array.Empty<SensorSample>());
        Assert.Equal(0, empty.SampleCount);
        var shortSamples = Series(10, _ => (50, 50, 80));
        EpisodeAnalysis analysis = SessionEpisodeAnalysis.Analyze(shortSamples);
        Assert.Contains(analysis.Hints, h => h.Contains("curta demais"));
    }

    [Fact]
    public void NulosENaoFinitosViramAusenciaELacunaEContada()
    {
        var samples = Series(120, _ => (50, 50, 80));
        samples[10] = samples[10] with { GpuTemperature = double.NaN, GpuLoad = null };
        samples.RemoveRange(50, 20); // lacuna de 21 s
        EpisodeAnalysis analysis = SessionEpisodeAnalysis.Analyze(samples);
        Assert.Equal(1, analysis.GapCount);
        Assert.Contains(analysis.Hints, h => h.Contains("lacuna"));
        Assert.DoesNotContain("NaN", SessionEpisodeAnalysis.Describe(analysis));
    }

    [Fact]
    public void VentoinhasERamSustentadas_ViramIndicioSemCausa()
    {
        var samples = new List<SensorSample>();
        for (int i = 0; i < 300; i++)
            samples.Add(new SensorSample(T0.AddSeconds(i), 55, 75, 30, 80, 40, 120,
                GpuFanRpm: 0, GpuFanCommandPct: 60,
                BoardFan1Rpm: 2000, BoardFan2Rpm: 0, RamLoadPct: 97));
        EpisodeAnalysis analysis = SessionEpisodeAnalysis.Analyze(samples);
        Assert.Contains(analysis.Hints, h => h.Contains("ventoinha da GPU a 0 rpm"));
        Assert.Contains(analysis.Hints, h => h.Contains("ventoinha da placa-mãe"));
        Assert.Contains(analysis.Hints, h => h.Contains("RAM acima de 95%"));
    }

    [Fact]
    public void VentoinhaGpuParadaEmRepouso_NaoViraIndicio()
    {
        var samples = new List<SensorSample>();
        for (int i = 0; i < 300; i++)
            samples.Add(new SensorSample(T0.AddSeconds(i), 40, 35, 5, 5, 10, 15,
                GpuFanRpm: 0, GpuFanCommandPct: 0, RamLoadPct: 40));
        EpisodeAnalysis analysis = SessionEpisodeAnalysis.Analyze(samples);
        Assert.DoesNotContain(analysis.Hints, h => h.Contains("ventoinha da GPU"));
        Assert.DoesNotContain(analysis.Hints, h => h.Contains("RAM acima"));
    }

    [Fact]
    public void SaltoAntigoSemSaltoNoFim_NaoViraIndicioDeEnergia()
    {
        // Salto de potência no início, carga alta estável no fim.
        var samples = Series(600, i => i < 60 ? (45, 10, 30) : (58, 99, 150));
        EpisodeAnalysis analysis = SessionEpisodeAnalysis.Analyze(samples);
        Assert.DoesNotContain(analysis.Hints, h => h.Contains("entrega de energia"));
    }

    [Fact]
    public void VentoinhaDaPlacaQueGiravaEParou_ViraIndicio()
    {
        var samples = new List<SensorSample>();
        for (int i = 0; i < 600; i++)
            samples.Add(new SensorSample(T0.AddSeconds(i), 55, 60, 30, 50, 40, 100,
                BoardFan1Rpm: i < 300 ? 1800 : 0, RamLoadPct: 50));
        EpisodeAnalysis analysis = SessionEpisodeAnalysis.Analyze(samples);
        Assert.Contains(analysis.Hints, h => h.Contains("que girava ficou a 0 rpm"));
    }

    [Fact]
    public void HeaderVazio_NaoViraVentoinhaMorta()
    {
        var samples = new List<SensorSample>();
        for (int i = 0; i < 300; i++)
            samples.Add(new SensorSample(T0.AddSeconds(i), 55, 60, 30, 50, 40, 100,
                BoardFan1Rpm: 2000, BoardFan2Rpm: 0, RamLoadPct: 50));
        EpisodeAnalysis analysis = SessionEpisodeAnalysis.Analyze(samples);
        Assert.DoesNotContain(analysis.Hints, h => h.Contains("que girava ficou"));
        Assert.Contains(analysis.Hints, h => h.Contains("header vazio"));
    }

    [Fact]
    public void SaltoDeRelogio_NaoViraLacunaNemAssinaturaComparavel()
    {
        // Suspensão de 2 h no meio da gravação.
        var samples = Series(120, _ => (50, 50, 80));
        for (int i = 60; i < samples.Count; i++)
            samples[i] = samples[i] with { At = samples[i].At.AddHours(2) };
        EpisodeAnalysis analysis = SessionEpisodeAnalysis.Analyze(samples);
        Assert.Equal(1, analysis.ClockJumpCount);
        Assert.True(analysis.LargestClockJumpSeconds > 7000);
        Assert.Equal(0, analysis.GapCount);
        Assert.Contains(analysis.Hints, h => h.Contains("relógio saltou"));

        // Salto para trás na ordem de gravação também é detectado.
        var backwards = Series(120, _ => (50, 50, 80));
        for (int i = 60; i < backwards.Count; i++)
            backwards[i] = backwards[i] with { At = backwards[i].At.AddHours(-1) };
        EpisodeAnalysis back = SessionEpisodeAnalysis.Analyze(backwards);
        Assert.Equal(1, back.ClockJumpCount);
        Assert.True(back.LargestClockJumpSeconds < -3000);

        // Sessão normal e lacuna curta não viram salto.
        EpisodeAnalysis normal = SessionEpisodeAnalysis.Analyze(
            Series(120, _ => (50, 50, 80)));
        Assert.Equal(0, normal.ClockJumpCount);
        Assert.DoesNotContain(normal.Hints, h => h.Contains("relógio saltou"));
    }
}

public sealed class SessionEpisodeSemTemperaturaTests
{
    [Fact]
    public void SaltoSemLeituraDeTemperatura_NaoAfirmaSemAquecimento()
    {
        var t0 = new DateTimeOffset(2026, 12, 14, 2, 0, 0, TimeSpan.Zero);
        var samples = new List<SensorSample>();
        for (int i = 0; i < 300; i++)
            samples.Add(new SensorSample(t0.AddSeconds(i),
                null, null, 30, i < 280 ? 10 : 99, 40, i < 280 ? 30 : 150));
        EpisodeAnalysis analysis = SessionEpisodeAnalysis.Analyze(samples);
        Assert.Contains(analysis.Hints, h => h.Contains("sem leitura completa"));
        Assert.DoesNotContain(analysis.Hints, h => h.Contains("sem aquecimento prévio"));
    }
}

public sealed class SessionEpisodeJumpSignTests
{
    [Fact]
    public void Describe_SaltoDePotenciaNegativo_NaoPublica()
    {
        var analysis = new EpisodeAnalysis(
            SampleCount: 10, GpuLoadP95LastMinute: null,
            GpuPowerMaxLastMinute: null, GpuTemperatureMaxLastFiveMinutes: null,
            CpuTemperatureMaxLastFiveMinutes: null, SecondsGpuLoadAtLeast90LastFiveMinutes: 0,
            GpuTemperatureSlopePerMinute: null,
            LargestGpuPowerJumpInTenSeconds: -50, GapCount: 0,
            Hints: Array.Empty<string>());
        string text = SessionEpisodeAnalysis.Describe(analysis);
        Assert.DoesNotContain("salto de potência", text);
        Assert.DoesNotContain("-50", text);
    }
}
