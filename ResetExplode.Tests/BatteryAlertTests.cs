using Xunit;

namespace ResetExplode.Tests;

/// <summary>Alerta de bateria: carga baixa sem spam e desgaste com deduplicação semanal.</summary>
public sealed class BatteryAlertTests
{
    private static BatterySnapshot Snap(long? charge, bool onAc = false, double? wear = null) =>
        new(wear, charge, onAc);

    [Fact]
    public void CargaBaixa_AvisaUmaVezPorEpisodioERearma()
    {
        var tracker = new BatteryAlertTracker();
        Assert.Null(tracker.EvaluateLowCharge(Snap(50)));
        Assert.Contains("15%", tracker.EvaluateLowCharge(Snap(15)));
        Assert.Null(tracker.EvaluateLowCharge(Snap(10))); // mesmo episódio
        Assert.Null(tracker.EvaluateLowCharge(Snap(10, onAc: true))); // tomada rearma
        Assert.NotNull(tracker.EvaluateLowCharge(Snap(12)));
        Assert.Null(tracker.EvaluateLowCharge(Snap(30))); // recarregou: rearma
        Assert.NotNull(tracker.EvaluateLowCharge(Snap(14)));
    }

    [Fact]
    public void CargaBaixa_LeituraAusenteOuImplausivelNaoAvisa()
    {
        var tracker = new BatteryAlertTracker();
        Assert.Null(tracker.EvaluateLowCharge(Snap(null)));
        Assert.Null(tracker.EvaluateLowCharge(Snap(-1)));
        Assert.Null(tracker.EvaluateLowCharge(Snap(101)));
        Assert.Null(tracker.EvaluateLowCharge(Snap(5, onAc: true)));
    }

    [Fact]
    public void DesgasteCritico_UmaVezPorSemana()
    {
        DateTimeOffset now = new(2026, 12, 13, 12, 0, 0, TimeSpan.Zero);
        var snapshot = Snap(80, onAc: true, wear: 55);
        Assert.True(BatteryAlertTracker.ShouldRecordWear(Array.Empty<HistoryEvent>(), snapshot, now));
        var recent = new[]
        {
            new HistoryEvent("", now.AddDays(-2), "diagnostico",
                BatteryAlertTracker.WearTitle, "x", "aviso", new Dictionary<string, double>()),
        };
        Assert.False(BatteryAlertTracker.ShouldRecordWear(recent, snapshot, now));
        var old = new[]
        {
            new HistoryEvent("", now.AddDays(-8), "diagnostico",
                BatteryAlertTracker.WearTitle, "x", "aviso", new Dictionary<string, double>()),
        };
        Assert.True(BatteryAlertTracker.ShouldRecordWear(old, snapshot, now));
        Assert.False(BatteryAlertTracker.ShouldRecordWear(
            Array.Empty<HistoryEvent>(), Snap(80, onAc: true, wear: 49), now));
        // 49,6% exibe 50%/DESGASTADA na página: registra na mesma régua.
        Assert.True(BatteryAlertTracker.ShouldRecordWear(
            Array.Empty<HistoryEvent>(), Snap(80, onAc: true, wear: 49.6), now));
        Assert.False(BatteryAlertTracker.ShouldRecordWear(
            Array.Empty<HistoryEvent>(), Snap(80, onAc: true, wear: 49.4), now));
        Assert.False(BatteryAlertTracker.ShouldRecordWear(
            Array.Empty<HistoryEvent>(), Snap(80, onAc: true, wear: null), now));
    }
}
