using Xunit;

namespace ResetExplode.Tests;

/// <summary>Suspensão/despertar: pareamento, duplicatas e corte após acordar.</summary>
public sealed class SleepWakeForensicsTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 12, 14, 12, 0, 0, TimeSpan.Zero);

    private static WindowsEventSample Ev(DateTimeOffset when, string provider, int id) =>
        new(when, provider, id);
    private static WindowsEventSample Sleep(DateTimeOffset when) =>
        Ev(when, "Microsoft-Windows-Kernel-Power", 42);
    private static WindowsEventSample Wake(DateTimeOffset when) =>
        Ev(when, "Microsoft-Windows-Kernel-Power", 107);
    private static WindowsEventSample WakeReport(DateTimeOffset when) =>
        Ev(when, "Microsoft-Windows-Power-Troubleshooter", 1);
    private static WindowsEventSample Boot(DateTimeOffset when) =>
        Ev(when, "EventLog", 6005);
    private static WindowsEventSample Abrupt(DateTimeOffset when) =>
        new(when, "Microsoft-Windows-Kernel-Power", 41, 0, 0);

    [Fact]
    public void ParSuspensaoDespertarComDuracaoEDuplicataContaUmaVez()
    {
        var events = new[]
        {
            Sleep(Now.AddHours(-10)),
            Wake(Now.AddHours(-2)),
            WakeReport(Now.AddHours(-2).AddMinutes(1)), // mesmo retorno
        };
        SleepWakeResult r = SleepWakeForensics.Analyze(events, Now);
        Assert.Equal(1, r.Sleeps);
        Assert.Equal(1, r.Wakes);
        Assert.Equal(0, r.WithoutWake);
        Assert.Equal(TimeSpan.FromHours(8), r.MedianSleep);
    }

    [Fact]
    public void SuspensaoSemDespertarSeguidaDeBoot_AbertaNoFimNaoEhFalha()
    {
        var events = new[]
        {
            Sleep(Now.AddHours(-20)),
            Boot(Now.AddHours(-19)),
            Sleep(Now.AddMinutes(-30)), // pode ser o sono atual
        };
        SleepWakeResult r = SleepWakeForensics.Analyze(events, Now);
        Assert.Equal(2, r.Sleeps);
        Assert.Equal(0, r.Wakes);
        Assert.Equal(1, r.WithoutWake);
    }

    [Fact]
    public void DespertarSemSuspensaoNaJanelaContaSemDuracaoInventada()
    {
        SleepWakeResult r = SleepWakeForensics.Analyze(
            new[] { Wake(Now.AddHours(-1)) }, Now);
        Assert.Equal(1, r.Wakes);
        Assert.Null(r.MedianSleep);
        Assert.Equal(0, r.WithoutWake);
    }

    [Fact]
    public void CorteLogoAposAcordarContaSeparadoDoBoot()
    {
        var events = new[]
        {
            Sleep(Now.AddHours(-10)),
            Wake(Now.AddHours(-2)),
            Abrupt(Now.AddHours(-2).AddMinutes(12)),
            Boot(Now.AddHours(-2).AddMinutes(13)),
        };
        ShutdownPatternResult pattern = ShutdownPattern.Analyze(events, Now);
        Assert.Equal(1, pattern.SoonAfterWake);
        Assert.Equal(0, pattern.SoonAfterBoot);

        ShutdownContextResult context = ShutdownContext.Analyze(events, Now);
        Assert.Equal(1, context.Sleeps);
        Assert.Equal(1, context.Wakes);
        Assert.Contains("logo após acordar", ShutdownContext.Describe(context));
    }

    [Fact]
    public void TempestadeDeSonoNaoExpulsaCortesDoTeto()
    {
        var critical = new[] { Abrupt(Now.AddHours(-1)) };
        var sleepWake = Enumerable.Range(0, 1000)
            .Select(i => Sleep(Now.AddMinutes(-i))).ToList();
        var merged = OcCheck.MergeCapped(critical,
            Array.Empty<WindowsEventSample>(), sleepWake,
            400, OcCheck.MaxNoisyEvents, OcCheck.MaxSleepWakeEvents);
        Assert.Equal(1, merged.Count(GuidedDiagnosis.IsAbruptShutdown));
        Assert.Equal(OcCheck.MaxSleepWakeEvents,
            merged.Count(SleepWakeForensics.IsSleepStart));

        string query = OcCheck.SleepWakeQuery(Now.UtcDateTime.AddDays(-30));
        Assert.Contains("EventID=42", query);
        Assert.Contains("EventID=107", query);
        Assert.Contains("Power-Troubleshooter", query);
        Assert.DoesNotContain("EventID=41", query);
    }

    [Fact]
    public void LinhaDoTempo_SeparaLigarSuspenderEAcordar()
    {
        var events = new[]
        {
            Boot(Now.AddHours(-12)),
            Sleep(Now.AddHours(-10)),
            Wake(Now.AddHours(-2)),
            Abrupt(Now.AddHours(-1)),
        };
        var entries = EpisodeTimeline.Build(events,
            Array.Empty<PowerExperimentRun>(), Array.Empty<SessionMarker>(), Now);
        Assert.Contains(entries, e => e.Text == "PC ligou");
        Assert.Contains(entries, e => e.Text == "PC suspendeu");
        Assert.Contains(entries, e => e.Text.StartsWith("PC acordou (sono de 8"));
        Assert.DoesNotContain(entries, e => e.Text.Contains("ligou/acordou"));
    }
}
