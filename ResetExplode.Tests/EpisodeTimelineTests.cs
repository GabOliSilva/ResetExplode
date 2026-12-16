using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Linha do tempo do episódio: sequência única com deltas, teto,
/// tempo relativo sem instante absoluto e sem causa afirmada.
/// </summary>
public sealed class EpisodeTimelineTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 14, 6, 0, 0, TimeSpan.Zero);

    private static WindowsEventSample Boot(DateTimeOffset when) =>
        new(when, "EventLog", 6005);

    private static WindowsEventSample Cut(DateTimeOffset when) =>
        new(when, "Microsoft-Windows-Kernel-Power", 41, 0, 0);

    [Fact]
    public void Sequencia_LigouMarcadorCortouComDelta()
    {
        var events = new[]
        {
            Boot(Now.AddHours(-3)),
            Cut(Now.AddHours(-3).AddMinutes(12)),
            Boot(Now.AddHours(-2)),
            Cut(Now.AddHours(-1)),
        };
        var markers = new[]
        {
            new SessionMarker(Now.AddHours(-1).AddMinutes(-2),
                "nome secreto", SessionMarkerKind.CliqueBarulho),
        };
        var entries = EpisodeTimeline.Build(
            events, Array.Empty<PowerExperimentRun>(), markers, Now);
        Assert.Equal(5, entries.Count);
        Assert.Contains("12 min após ligar", entries[1].Text);
        Assert.Contains("clique/barulho", entries[3].Text);
        Assert.DoesNotContain("secreto", string.Join(" ", entries.Select(e => e.Text)));
        var lines = EpisodeTimeline.DescribeRelative(entries, Now);
        Assert.Contains("há 1 h: corte abrupto", lines[^1]);
        Assert.DoesNotContain("2026", string.Join(" ", lines));
    }

    [Fact]
    public void CorteComBootDoRegistro_NaoAnotaDeltaFalso()
    {
        var events = new[] { Cut(Now.AddHours(-1)), Boot(Now.AddHours(-1).AddSeconds(30)) };
        var entries = EpisodeTimeline.Build(
            events, Array.Empty<PowerExperimentRun>(),
            Array.Empty<SessionMarker>(), Now);
        var cut = entries.Single(e => e.Text.StartsWith("corte"));
        Assert.Equal("corte abrupto", cut.Text);
    }

    [Fact]
    public void TelaAzulComCodigoEPassoDoChecklistEntram()
    {
        var events = new[]
        {
            new WindowsEventSample(Now.AddDays(-1),
                "Microsoft-Windows-Kernel-Power", 41, 0x116, 0),
        };
        var runs = new[]
        {
            new PowerExperimentRun("tomada", Now.AddDays(-2), null,
                ExperimentOutcome.EmTeste, "", 3),
            new PowerExperimentRun("passo-inventado", Now.AddDays(-2), null,
                ExperimentOutcome.EmTeste, "", 3),
        };
        var entries = EpisodeTimeline.Build(
            events, runs, Array.Empty<SessionMarker>(), Now);
        Assert.Equal(2, entries.Count);
        Assert.Contains("passo do checklist", entries[0].Text);
        Assert.Equal("tela azul 0x116", entries[1].Text);
    }

    [Fact]
    public void TetoEFuturoFora()
    {
        var events = Enumerable.Range(0, 30)
            .Select(i => Boot(Now.AddHours(-30 + i)))
            .Append(Boot(Now.AddDays(2)))
            .ToArray();
        var entries = EpisodeTimeline.Build(
            events, Array.Empty<PowerExperimentRun>(),
            Array.Empty<SessionMarker>(), Now);
        Assert.Equal(EpisodeTimeline.MaxEntries, entries.Count);
        Assert.All(entries, e => Assert.True(e.When <= Now.AddMinutes(5)));
    }

    [Fact]
    public void VazioSemInventar()
    {
        Assert.Empty(EpisodeTimeline.Build(
            Array.Empty<WindowsEventSample>(), Array.Empty<PowerExperimentRun>(),
            Array.Empty<SessionMarker>(), Now));
        Assert.Equal("menos de 1 min", EpisodeTimeline.FormatSpan(TimeSpan.FromSeconds(-5)));
        // Promoção pelo exibido, sem "60 min"/"48 h".
        Assert.Equal("59 min", EpisodeTimeline.FormatSpan(TimeSpan.FromMinutes(59.4)));
        Assert.Equal("1 h", EpisodeTimeline.FormatSpan(TimeSpan.FromMinutes(59.6)));
        Assert.Equal("47.9 h", EpisodeTimeline.FormatSpan(TimeSpan.FromHours(47.94)));
        Assert.Equal("2 dias", EpisodeTimeline.FormatSpan(TimeSpan.FromHours(47.96)));
        Assert.Equal("2 h", ShutdownContext.FormatAge(TimeSpan.FromMinutes(119.6)));
        Assert.Equal("2 dias", ShutdownContext.FormatAge(TimeSpan.FromHours(47.96)));
    }

    [Fact]
    public void MuitosBoots_NaoExpulsamCorteEPasso()
    {
        var events = Enumerable.Range(0, 30)
            .Select(i => Boot(Now.AddHours(-30 + i)))
            .Append(Cut(Now.AddHours(-29)))
            .ToArray();
        var runs = new[]
        {
            new PowerExperimentRun("tomada", Now.AddHours(-28), null,
                ExperimentOutcome.EmTeste, "", 3),
        };
        var entries = EpisodeTimeline.Build(
            events, runs, Array.Empty<SessionMarker>(), Now);
        Assert.True(entries.Count <= EpisodeTimeline.MaxEntries);
        Assert.Contains(entries, e => e.Text.StartsWith("corte"));
        Assert.Contains(entries, e => e.Text.StartsWith("passo do checklist"));
    }
}
