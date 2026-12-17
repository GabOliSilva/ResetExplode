using Xunit;

namespace ResetExplode.Tests;

public sealed class FanAlertTests
{
    private static readonly DateTimeOffset T0 =
        new(2026, 12, 14, 2, 0, 0, TimeSpan.Zero);

    [Fact]
    public void ParadaSobCarga_SustentadaAlertaUmaVezPorEpisodio()
    {
        var tracker = new FanAlertTracker();
        Assert.Null(tracker.Evaluate(0, null, 95, 78, T0));
        Assert.Null(tracker.Evaluate(0, null, 95, 78, T0.AddSeconds(29)));
        FanAlert alert = Assert.IsType<FanAlert>(
            tracker.Evaluate(0, null, 95, 78, T0.AddSeconds(30)));
        Assert.Equal<double?>(95, alert.GpuLoad);
        Assert.Null(tracker.Evaluate(0, null, 95, 80, T0.AddMinutes(5)));
        // Voltou a girar: rearma, mas o cooldown segura o próximo aviso.
        Assert.Null(tracker.Evaluate(1200, 50, 95, 78, T0.AddMinutes(6)));
        Assert.Null(tracker.Evaluate(0, null, 95, 78, T0.AddMinutes(7)));
        Assert.Null(tracker.Evaluate(0, null, 95, 78, T0.AddMinutes(8)));
        Assert.NotNull(tracker.Evaluate(0, null, 95, 78, T0.AddMinutes(38)));
    }

    [Fact]
    public void ComandoAltoComZeroRpm_AlertaMesmoSemCarga()
    {
        var tracker = new FanAlertTracker();
        Assert.Null(tracker.Evaluate(0, 45, 10, 50, T0));
        FanAlert alert = Assert.IsType<FanAlert>(
            tracker.Evaluate(0, 45, 10, 50, T0.AddSeconds(31)));
        Assert.Equal(45, alert.CommandPercent);
        Assert.Contains("comando de 45%", FanAlertTracker.Describe(alert));
    }

    [Fact]
    public void ComandoSemLeituraDeCarga_NaoInventaZero()
    {
        var tracker = new FanAlertTracker();
        Assert.Null(tracker.Evaluate(0, 45, null, null, T0));
        FanAlert alert = Assert.IsType<FanAlert>(
            tracker.Evaluate(0, 45, 150, double.NaN, T0.AddSeconds(31)));
        Assert.Null(alert.GpuLoad);
        Assert.Null(alert.GpuTemperature);
        string text = FanAlertTracker.Describe(alert);
        Assert.Contains("comando de 45%", text);
        Assert.DoesNotContain("0%", text);
        Assert.DoesNotContain("0 °C", text);
    }

    [Theory]
    [InlineData(null, 90.0, 95.0, 90.0)]   // RPM ausente nunca alerta
    [InlineData(0.0, null, 5.0, 40.0)]     // repouso semi-passivo
    [InlineData(0.0, 20.0, 50.0, 65.0)]      // comando e carga baixos
    [InlineData(900.0, 90.0, 95.0, 90.0)]    // girando
    [InlineData(double.NaN, 90.0, 95.0, 90.0)]
    public void SemCondicao_NuncaAlerta(
        double? rpm, double? cmd, double? load, double? temp)
    {
        var tracker = new FanAlertTracker();
        Assert.Null(tracker.Evaluate(rpm, cmd, load, temp, T0));
        Assert.Null(tracker.Evaluate(rpm, cmd, load, temp, T0.AddMinutes(2)));
    }
}
