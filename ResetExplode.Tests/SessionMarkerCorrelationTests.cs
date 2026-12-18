using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Correlação marcador × amostras: janelas de ±30 s meio-abertas,
/// deltas só com amostras suficientes e texto sem o rótulo livre.
/// </summary>
public sealed class SessionMarkerCorrelationTests
{
    private static readonly DateTimeOffset T0 =
        new(2026, 12, 14, 4, 0, 0, TimeSpan.FromHours(-3));

    private static SensorSample Sample(
        int seconds, double gpuLoad = 10, double gpuPower = 30,
        double gpuTemp = 50, double cpuTemp = 55) => new(
        T0.AddSeconds(seconds), cpuTemp, gpuTemp, 30, gpuLoad, 60, gpuPower);

    private static List<SensorSample> StepSession()
    {
        var samples = new List<SensorSample>();
        for (int i = 0; i < 60; i++) samples.Add(Sample(i));
        for (int i = 60; i < 120; i++)
            samples.Add(Sample(i, gpuLoad: 95, gpuPower: 170,
                gpuTemp: 72, cpuTemp: 68));
        return samples;
    }

    [Fact]
    public void DegrauDeCarga_DeltaAntesDepoisDoMarcador()
    {
        var marker = new SessionMarker(
            T0.AddSeconds(60), "travou aqui", SessionMarkerKind.Travamento);
        MarkerCorrelation c = Assert.Single(
            SessionMarkerCorrelation.Correlate(StepSession(), new[] { marker }));
        Assert.Equal(30, c.SamplesBefore);
        Assert.Equal(30, c.SamplesAfter);
        Assert.Equal(10, c.GpuLoadAverageBefore);
        Assert.Equal(95, c.GpuLoadAverageAfter);
        Assert.Equal(85, c.GpuLoadDelta);
        Assert.Equal(140, c.GpuPowerMaxDelta);
        Assert.Equal(72, c.GpuTemperatureMaxAfter);
        Assert.Equal(59, c.SecondsToSessionEnd);
        Assert.False(c.HasGap);
        string text = SessionMarkerCorrelation.Describe(c);
        Assert.Contains("Travamento", text);
        Assert.Contains("59 s antes do fim", text);
        Assert.DoesNotContain("travou aqui", text); // rótulo livre fora
    }

    [Fact]
    public void Fronteiras_Menos30InclusivoMais30ExclusivoInstanteDepois()
    {
        var samples = new List<SensorSample>
        {
            Sample(29),   // fora: antes de At-30
            Sample(30),   // dentro: At-30 exato
            Sample(59),
            Sample(60),   // instante do marcador: conta depois
            Sample(89),
            Sample(90),   // fora: At+30 exato
        };
        var marker = new SessionMarker(T0.AddSeconds(60), "m");
        MarkerCorrelation c = Assert.Single(
            SessionMarkerCorrelation.Correlate(samples, new[] { marker }));
        Assert.Equal(2, c.SamplesBefore);
        Assert.Equal(2, c.SamplesAfter);
    }

    [Fact]
    public void PoucasAmostras_DeltaAusenteETextoHonesto()
    {
        var samples = new List<SensorSample> { Sample(58), Sample(59), Sample(60) };
        var marker = new SessionMarker(
            T0.AddSeconds(60), "m", SessionMarkerKind.TelaApagou);
        MarkerCorrelation c = Assert.Single(
            SessionMarkerCorrelation.Correlate(samples, new[] { marker }));
        Assert.Null(c.GpuLoadDelta);
        Assert.Null(c.GpuPowerMaxDelta);
        Assert.Contains("n=2 antes", SessionMarkerCorrelation.Describe(c));
    }

    [Fact]
    public void SemMarcadores_ResumoVazio()
    {
        Assert.Equal("", SessionMarkerCorrelation.DescribeSummary(
            SessionMarkerCorrelation.Correlate(
                StepSession(), Array.Empty<SessionMarker>())));
    }

    [Fact]
    public void Resumo_ContagemPorTipoEUltimoSintoma()
    {
        var markers = new[]
        {
            new SessionMarker(T0.AddSeconds(10), "jogo",
                SessionMarkerKind.InicioCarga),
            new SessionMarker(T0.AddSeconds(60), "travou",
                SessionMarkerKind.Travamento),
            new SessionMarker(T0.AddSeconds(70), "outro",
                SessionMarkerKind.Travamento),
            new SessionMarker(T0.AddSeconds(80), "geral"),
        };
        string text = SessionMarkerCorrelation.DescribeSummary(
            SessionMarkerCorrelation.Correlate(StepSession(), markers));
        Assert.Contains("Início de carga: 1", text);
        Assert.Contains("Travamento: 2", text);
        Assert.Contains("Marcador: 1", text);
        // Último sintoma é o travamento dos 70 s, não o marcador geral.
        Assert.Contains("49 s antes do fim", text);
    }

    [Fact]
    public void ValorImplausivelELacuna_SaoDeclarados()
    {
        var samples = new List<SensorSample>();
        for (int i = 30; i < 60; i++)
            samples.Add(Sample(i, gpuLoad: double.NaN, gpuPower: 9999));
        for (int i = 70; i < 90; i++) samples.Add(Sample(i, gpuLoad: 80));
        var marker = new SessionMarker(
            T0.AddSeconds(60), "m", SessionMarkerKind.CliqueBarulho);
        MarkerCorrelation c = Assert.Single(
            SessionMarkerCorrelation.Correlate(samples, new[] { marker }));
        Assert.Null(c.GpuLoadAverageBefore);
        Assert.Null(c.GpuPowerMaxBefore);
        Assert.True(c.HasGap);
        Assert.Contains("lacuna", SessionMarkerCorrelation.Describe(c));
    }

    [Fact]
    public void DeltaExigeLeiturasValidas_NaoLinhasSemLeituraDaMetrica()
    {
        // Marcador em T0+60. De cada lado: 5 linhas, só 1 com leitura de
        // carga/potência da GPU; as outras 4 são sustentadas por outra
        // leitura (temperatura da CPU) com GpuLoad/GpuPower ausentes.
        var samples = new List<SensorSample>();
        for (int i = 55; i < 60; i++)
            samples.Add(i == 55 ? Sample(i, gpuLoad: 10, gpuPower: 100)
                : new SensorSample(T0.AddSeconds(i), 55, 50, 30, null, 60, null));
        for (int i = 60; i < 65; i++)
            samples.Add(i == 60 ? Sample(i, gpuLoad: 90, gpuPower: 200)
                : new SensorSample(T0.AddSeconds(i), 55, 50, 30, null, 60, null));
        var marker = new SessionMarker(
            T0.AddSeconds(60), "m", SessionMarkerKind.Travamento);
        MarkerCorrelation c = Assert.Single(
            SessionMarkerCorrelation.Correlate(samples, new[] { marker }));
        Assert.Equal(5, c.SamplesBefore);   // as linhas existem…
        Assert.Equal(5, c.SamplesAfter);
        Assert.Null(c.GpuLoadDelta);        // …mas 1 leitura válida por lado não basta
        Assert.Null(c.GpuPowerMaxDelta);
    }

    [Fact]
    public void MarcadorForaDoIntervalo_JanelaVaziaHonesta()
    {
        var marker = new SessionMarker(
            T0.AddSeconds(600), "m", SessionMarkerKind.Travamento);
        MarkerCorrelation c = Assert.Single(
            SessionMarkerCorrelation.Correlate(StepSession(), new[] { marker }));
        Assert.Equal(0, c.SamplesBefore);
        Assert.Equal(0, c.SamplesAfter);
        Assert.True(c.SecondsToSessionEnd < 0);
        Assert.Contains("depois do fim", SessionMarkerCorrelation.Describe(c));
    }
}
