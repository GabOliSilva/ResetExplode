using Xunit;

namespace ResetExplode.Tests;

/// <summary>Integridade do relógio: salto explicado pelo sono não acusa.</summary>
public sealed class ClockIntegrityTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 12, 14, 12, 0, 0, TimeSpan.Zero);

    private static WindowsEventSample Clock(DateTimeOffset when, double deltaSeconds) =>
        new(when, "Microsoft-Windows-Kernel-General", 1,
            ClockDeltaSeconds: deltaSeconds);
    private static WindowsEventSample Wake(DateTimeOffset when) =>
        new(when, "Microsoft-Windows-Kernel-Power", 107);

    [Fact]
    public void DeltaDoEventoEhNovoMenosAntigoNaOrdemReal()
    {
        // Ordem real do Kernel-General 1: NewTime, OldTime, Reason...
        // Despertar após 8 h de sono: salto para frente, positivo.
        var nova = new DateTime(2026, 12, 14, 8, 0, 0, DateTimeKind.Utc);
        var antiga = nova.AddHours(-8);
        Assert.Equal(8 * 3600, ClockIntegrity.DeltaFromEventProperties(
            new object?[] { nova, antiga, 2, "System", 4 }));
        // Salto para trás de verdade: negativo.
        Assert.Equal(-2 * 3600, ClockIntegrity.DeltaFromEventProperties(
            new object?[] { antiga, antiga.AddHours(2) }));
        // Sem duas datas legíveis: sem delta, sem concluir.
        Assert.Null(ClockIntegrity.DeltaFromEventProperties(
            new object?[] { nova, "texto", null }));
        Assert.Null(ClockIntegrity.DeltaFromEventProperties(
            Array.Empty<object?>()));
    }

    [Fact]
    public void SincronizacaoPosDespertarNaoGeraIndicio()
    {
        var events = new[]
        {
            Wake(Now.AddHours(-2)),
            Clock(Now.AddHours(-2).AddMinutes(1), 8 * 3600), // sono de 8 h
        };
        ClockIntegrityResult r = ClockIntegrity.Analyze(events, Now);
        Assert.Equal(0, r.UnexplainedJumps);
        Assert.False(ClockIntegrity.ShouldWarn(r));
        Assert.DoesNotContain(GuidedDiagnosis.Analyze(events, Now),
            f => f.Title.Contains("Relógio"));
    }

    [Fact]
    public void SaltoParaTrasEParaFrenteAcordadoGeramIndicio()
    {
        var backwards = new[] { Clock(Now.AddHours(-3), -2 * 3600) };
        Assert.True(ClockIntegrity.ShouldWarn(
            ClockIntegrity.Analyze(backwards, Now)));
        Assert.Contains(GuidedDiagnosis.Analyze(backwards, Now),
            f => f.Title.Contains("Relógio"));

        var forwards = new[] { Clock(Now.AddHours(-3), 2 * 3600) };
        Assert.True(ClockIntegrity.ShouldWarn(
            ClockIntegrity.Analyze(forwards, Now)));
    }

    [Fact]
    public void AjustePequenoEDeltaIlegivelNaoConcluem()
    {
        var events = new[]
        {
            Clock(Now.AddHours(-3), 120), // ajuste de NTP
            new WindowsEventSample(Now.AddHours(-2),
                "Microsoft-Windows-Kernel-General", 1), // sem delta legível
        };
        ClockIntegrityResult r = ClockIntegrity.Analyze(events, Now);
        Assert.Equal(0, r.UnexplainedJumps);
        Assert.False(ClockIntegrity.ShouldWarn(r));
    }

    [Fact]
    public void EventoNoFuturoEhContadoSemVirarEpisodio()
    {
        var events = new[]
        {
            new WindowsEventSample(Now.AddDays(2),
                "Microsoft-Windows-Kernel-Power", 41, 0, 0),
        };
        ClockIntegrityResult r = ClockIntegrity.Analyze(events, Now);
        Assert.Equal(1, r.FutureDatedEvents);
        Assert.Equal(0, ShutdownPattern.Analyze(events, Now).EpisodeCount);
        var finding = Assert.Single(GuidedDiagnosis.Analyze(events, Now));
        Assert.Contains("1 registro datado no futuro", finding.Evidence);
        Assert.Contains("EventID=1",
            OcCheck.ClockQuery(Now.UtcDateTime.AddDays(-30)));
    }

    [Fact]
    public void EventoDeRelogioNoFuturoNaoViraIndicio()
    {
        // Salto para tras datado no futuro: contado como evidencia,
        // fora da conta de saltos (mesma regua dos demais modulos).
        var events = new[] { Clock(Now.AddDays(2), -2 * 3600) };
        ClockIntegrityResult r = ClockIntegrity.Analyze(events, Now);
        Assert.Equal(1, r.FutureDatedEvents);
        Assert.Equal(0, r.UnexplainedJumps);
        Assert.Null(r.LargestUnexplainedJump);
        Assert.False(ClockIntegrity.ShouldWarn(r));
    }
}
