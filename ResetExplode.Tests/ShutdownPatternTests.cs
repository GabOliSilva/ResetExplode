using Xunit;

namespace ResetExplode.Tests;

public sealed class ShutdownPatternTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 12, 14, 12, 0, 0, TimeSpan.Zero);

    private static WindowsEventSample Abrupt(DateTimeOffset when) =>
        new(when, "Microsoft-Windows-Kernel-Power", 41, 0, 0);
    private static WindowsEventSample Unexpected(DateTimeOffset when) =>
        new(when, "EventLog", 6008);
    private static WindowsEventSample Boot(DateTimeOffset when) =>
        new(when, "EventLog", 6005);

    [Fact]
    public void Par41E6008ContaUmaVez_RajadaVisivel()
    {
        var events = new[]
        {
            Abrupt(Now.AddHours(-3)), Unexpected(Now.AddHours(-3).AddMinutes(1)),
            Abrupt(Now.AddHours(-2)), Unexpected(Now.AddHours(-2)),
            Abrupt(Now.AddMinutes(-30)),
        };
        ShutdownPatternResult pattern = ShutdownPattern.Analyze(events, Now);
        Assert.Equal(3, pattern.EpisodeCount);
        Assert.Equal(3, pattern.MaxIn24Hours);
        // EMENDA JUSTIFICADA (MF-MEDIANA-PAR, revisão do Codex
        // rodada 2, item 11): este teste esperava 90 min — o
        // elemento central SUPERIOR. Com 2 intervalos (60 e 90), a
        // mediana é a média dos dois centrais: 75 min. O teste
        // fixava o defeito; a expectativa foi corrigida junto com
        // o cálculo.
        Assert.Equal(TimeSpan.FromMinutes(75), pattern.MedianInterval);
        Assert.Equal(TimeSpan.FromHours(1), pattern.MinInterval);
    }

    [Fact]
    public void Mediana_QuantidadeImparEhOCentral()
    {
        var events = new[]
        {
            Abrupt(Now.AddHours(-10)), Abrupt(Now.AddHours(-9)),
            Abrupt(Now.AddHours(-5)), Abrupt(Now.AddHours(-4)),
        };
        // Intervalos: 60, 240 e 60 min → ordenados 60, 60, 240 → 60.
        ShutdownPatternResult pattern = ShutdownPattern.Analyze(events, Now);
        Assert.Equal(TimeSpan.FromMinutes(60), pattern.MedianInterval);
    }

    [Fact]
    public void Mediana_QuantidadeParEhMediaDosCentrais()
    {
        var events = new[]
        {
            Abrupt(Now.AddHours(-10)), Abrupt(Now.AddHours(-9)),
            Abrupt(Now.AddHours(-7)), Abrupt(Now.AddHours(-3)),
            Abrupt(Now.AddHours(-2)),
        };
        // Intervalos: 60, 120, 240 e 60 → ordenados 60, 60, 120, 240
        // → mediana (60 + 120) / 2 = 90.
        ShutdownPatternResult pattern = ShutdownPattern.Analyze(events, Now);
        Assert.Equal(TimeSpan.FromMinutes(90), pattern.MedianInterval);
    }

    [Fact]
    public void Mediana_SemIntervaloEhNula()
    {
        var events = new[] { Abrupt(Now.AddHours(-1)) };
        Assert.Null(ShutdownPattern.Analyze(events, Now).MedianInterval);
    }

    [Fact]
    public void Evento6008SozinhoEhEpisodio_6005Nao()
    {
        var events = new[] { Unexpected(Now.AddDays(-1)), Boot(Now.AddDays(-1)) };
        ShutdownPatternResult pattern = ShutdownPattern.Analyze(events, Now);
        Assert.Equal(1, pattern.EpisodeCount);
    }

    [Fact]
    public void AceleracaoExigeBaseAnterior()
    {
        var semBase = new[]
        {
            Abrupt(Now.AddDays(-1)), Abrupt(Now.AddDays(-2)), Abrupt(Now.AddDays(-3)),
        };
        Assert.False(ShutdownPattern.Analyze(semBase, Now).Accelerating);
        var comBase = semBase.Concat(new[] { Abrupt(Now.AddDays(-20)) }).ToArray();
        ShutdownPatternResult pattern = ShutdownPattern.Analyze(comBase, Now);
        Assert.Equal(3, pattern.Last7Days);
        Assert.Equal(1, pattern.Previous23Days);
        Assert.True(pattern.Accelerating);
    }

    [Fact]
    public void CorteLogoAposLigarConta_RegistroDoProprioCorteNao()
    {
        var events = new[]
        {
            Boot(Now.AddHours(-2)),
            Abrupt(Now.AddHours(-2).AddMinutes(12)), // 12 min após ligar
            Boot(Now.AddHours(-2).AddMinutes(13)),   // boot que registrou o corte
            Abrupt(Now.AddDays(-3)),
        };
        ShutdownPatternResult pattern = ShutdownPattern.Analyze(events, Now);
        Assert.Equal(1, pattern.SoonAfterBoot);
    }

    [Fact]
    public void Diagnostico_RajadaViraPrimeiroIndicio()
    {
        var events = new[]
        {
            Abrupt(Now.AddHours(-5)), Abrupt(Now.AddHours(-3)),
            Abrupt(Now.AddHours(-1)),
        };
        var findings = GuidedDiagnosis.Analyze(events, Now);
        Assert.Equal(0, findings[0].Priority);
        Assert.Contains("rajada", findings[0].Title,
            StringComparison.OrdinalIgnoreCase);
        Assert.Contains("backup", findings[0].NextStep);
    }
}
