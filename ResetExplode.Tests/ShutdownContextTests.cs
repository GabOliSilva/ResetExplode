using Xunit;

namespace ResetExplode.Tests;

/// <summary>Contexto do corte: registro ao religar não vira instante do corte.</summary>
public sealed class ShutdownContextTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 12, 14, 12, 0, 0, TimeSpan.FromHours(-3));

    private static WindowsEventSample Abrupt(DateTimeOffset at) =>
        new(at, "Microsoft-Windows-Kernel-Power", 41, BugcheckCode: 0,
            SleepInProgress: 0);

    private static WindowsEventSample Boot(DateTimeOffset at) =>
        new(at, "EventLog", 6005);

    [Fact]
    public void Contexto_IdadeMinimoBootAnteriorESuspensao()
    {
        var events = new List<WindowsEventSample>
        {
            Boot(Now.AddDays(-3)),
            Abrupt(Now.AddDays(-2)),
            Boot(Now.AddDays(-2).AddMinutes(1)),
            Abrupt(Now.AddHours(-26)),
            Boot(Now.AddHours(-26).AddMinutes(1)),
            // Suspensão interrompida: não é episódio, mas aparece.
            new(Now.AddHours(-10), "Microsoft-Windows-Kernel-Power", 41,
                BugcheckCode: 0, SleepInProgress: 6),
            // WHEA 10 min antes do registro do último episódio.
            new(Now.AddHours(-26).AddMinutes(-10),
                "Microsoft-Windows-WHEA-Logger", 18),
            // Driver de vídeo longe: não conta como vizinho.
            new(Now.AddDays(-5), "Display", 4101),
        };
        ShutdownContextResult context = ShutdownContext.Analyze(events, Now);
        Assert.Equal(TimeSpan.FromHours(26), context.LastEpisodeAge);
        Assert.Equal(TimeSpan.FromHours(22), context.MinInterval);
        Assert.Equal(1, context.InterruptedSleeps);
        Assert.Equal(1, context.WheaNearEpisodes);
        Assert.Equal(0, context.DisplayNearEpisodes);
        // Boot anterior ao último registro é o de -2 dias (+1 min), não o
        // que registrou o próprio corte (-26 h +1 min, dentro da janela).
        Assert.Equal(TimeSpan.FromHours(22).Add(TimeSpan.FromMinutes(-1)),
            context.LastBootGap);
        string text = ShutdownContext.Describe(context);
        Assert.Contains("registrado há 26 h", text);
        Assert.Contains("suspensão(ões) interrompida(s)", text);
        Assert.Contains("não no instante do corte", text);
    }

    [Fact]
    public void Contexto_SemEpisodioNaoInventa()
    {
        ShutdownContextResult context = ShutdownContext.Analyze(
            new List<WindowsEventSample> { Boot(Now.AddHours(-1)) }, Now);
        Assert.Null(context.LastEpisodeAge);
        Assert.Null(context.LastBootGap);
        Assert.Equal("", ShutdownContext.Describe(context));
    }

    [Fact]
    public void Contexto_FuturoIgnoradoEVizinhancaNaFronteira()
    {
        var events = new List<WindowsEventSample>
        {
            Abrupt(Now.AddHours(-1)),
            // Exatamente 15 min antes: conta. Depois do registro: não.
            new(Now.AddHours(-1).AddMinutes(-15), "Display", 4101),
            new(Now.AddHours(-1).AddMinutes(5),
                "Microsoft-Windows-WHEA-Logger", 18),
            Abrupt(Now.AddDays(2)),
        };
        ShutdownContextResult context = ShutdownContext.Analyze(events, Now);
        Assert.Equal(1, context.DisplayNearEpisodes);
        Assert.Equal(0, context.WheaNearEpisodes);
        Assert.Equal(TimeSpan.FromHours(1), context.LastEpisodeAge);
    }
}
