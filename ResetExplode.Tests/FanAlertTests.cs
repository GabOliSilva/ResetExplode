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
        Assert.Equal(95, alert.GpuLoad);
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

    [Theory]
    [InlineData(null, 90, 95, 90)]   // RPM ausente nunca alerta
    [InlineData(0, null, 5, 40)]     // repouso semi-passivo
    [InlineData(0, 20, 50, 65)]      // comando e carga baixos
    [InlineData(900, 90, 95, 90)]    // girando
    [InlineData(double.NaN, 90, 95, 90)]
    public void SemCondicao_NuncaAlerta(
        double? rpm, double? cmd, double? load, double? temp)
    {
        var tracker = new FanAlertTracker();
        Assert.Null(tracker.Evaluate(rpm, cmd, load, temp, T0));
        Assert.Null(tracker.Evaluate(rpm, cmd, load, temp, T0.AddMinutes(2)));
    }
}
