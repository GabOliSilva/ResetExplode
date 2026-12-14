using Xunit;

namespace ResetExplode.Tests;

/// <summary>Ventoinha da placa parada: header vazio não vira falso alarme sem opt-in.</summary>
public sealed class BoardFanAlertTests
{
    private static readonly DateTimeOffset T0 =
        new(2026, 12, 14, 8, 0, 0, TimeSpan.FromHours(-3));

    [Fact]
    public void NuncaGirou_SoAlertaComSentinela()
    {
        var tracker = new BoardFanAlertTracker();
        Assert.Empty(tracker.Evaluate(0, null, allowNeverSpun: false, T0));
        Assert.Empty(tracker.Evaluate(0, null, allowNeverSpun: false,
            T0.AddMinutes(5)));

        var optIn = new BoardFanAlertTracker();
        Assert.Empty(optIn.Evaluate(0, 900, allowNeverSpun: true, T0));
        Assert.Empty(optIn.Evaluate(0, 900, allowNeverSpun: true,
            T0.AddSeconds(59)));
        BoardFanAlert alert = Assert.Single(
            optIn.Evaluate(0, 900, allowNeverSpun: true, T0.AddSeconds(60)));
        Assert.Equal(1, alert.FanIndex);
        Assert.True(alert.NeverSpun);
        Assert.Contains("header vazio", BoardFanAlertTracker.Describe(alert));
        // Um por episódio.
        Assert.Empty(optIn.Evaluate(0, 900, allowNeverSpun: true,
            T0.AddMinutes(10)));
    }

    [Fact]
    public void GirouEParou_AlertaSemSentinelaERearma()
    {
        var tracker = new BoardFanAlertTracker();
        Assert.Empty(tracker.Evaluate(1200, 0, allowNeverSpun: false, T0));
        Assert.Empty(tracker.Evaluate(0, 0, allowNeverSpun: false,
            T0.AddSeconds(10)));
        BoardFanAlert alert = Assert.Single(tracker.Evaluate(
            0, 0, allowNeverSpun: false, T0.AddSeconds(70)));
        Assert.Equal(1, alert.FanIndex);
        Assert.False(alert.NeverSpun);

        // Voltou a girar: rearma, mas o cooldown segura o próximo aviso.
        Assert.Empty(tracker.Evaluate(1200, 0, allowNeverSpun: false,
            T0.AddMinutes(3)));
        Assert.Empty(tracker.Evaluate(0, 0, allowNeverSpun: false,
            T0.AddMinutes(3)));
        Assert.Empty(tracker.Evaluate(0, 0, allowNeverSpun: false,
            T0.AddMinutes(5)));
        Assert.Single(tracker.Evaluate(0, 0, allowNeverSpun: false,
            T0.AddMinutes(35)));
    }

    [Fact]
    public void SensorAusenteOuInvalido_NuncaAlerta()
    {
        var tracker = new BoardFanAlertTracker();
        Assert.Empty(tracker.Evaluate(null, double.NaN, allowNeverSpun: true, T0));
        Assert.Empty(tracker.Evaluate(null, double.NaN, allowNeverSpun: true,
            T0.AddMinutes(10)));
    }
}
