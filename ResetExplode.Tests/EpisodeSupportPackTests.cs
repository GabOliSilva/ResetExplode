using Xunit;

namespace ResetExplode.Tests;

public sealed class EpisodeSupportPackTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 12, 14, 4, 0, 0, TimeSpan.FromHours(-3));

    private static ShutdownPatternResult Pattern() =>
        new(9, 4, TimeSpan.FromHours(6), TimeSpan.FromMinutes(20), 5, 4, true, 2,
            Array.Empty<DateTimeOffset>());

    [Fact]
    public void Build_JuntaSecoesSemVazarNotaSensivel()
    {
        var findings = new[]
        {
            new DiagnosisFinding("Rajada de desligamentos abruptos",
                "9 episódios em 30 dias.", "Faça backup já.", 0),
        };
        var runs = new[]
        {
            new PowerExperimentRun("tomada", Now.AddDays(-1), Now.AddDays(-1),
                ExperimentOutcome.Cortou, @"cortou; salvo em C:\Users\gabriel\x", 9),
        };
        string pack = EpisodeSupportPack.Build(
            findings, Pattern(), runs, null, Now);
        Assert.Contains("Rajada de desligamentos abruptos", pack);
        Assert.Contains("9 episódio(s)", pack);
        Assert.Contains("Outra tomada", pack);
        Assert.Contains("cortou durante/depois do teste", pack);
        Assert.DoesNotContain("gabriel", pack, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(@"C:\Users", pack);
        Assert.Contains("Sem sessão gravada", pack);
    }

    [Fact]
    public void Build_SemDadosDegradaComTextoHonesto()
    {
        string pack = EpisodeSupportPack.Build(
            Array.Empty<DiagnosisFinding>(),
            new ShutdownPatternResult(0, 0, null, null, 0, 0, false, 0,
                Array.Empty<DateTimeOffset>()),
            Array.Empty<PowerExperimentRun>(), null, Now);
        Assert.Contains("não prova", pack);
        Assert.Contains("Nenhum passo registrado", pack);
        Assert.Contains("Sem marcadores na sessão", pack);
    }

    [Fact]
    public void Build_MarcadoresSemRotuloLivreNemInstanteAbsoluto()
    {
        var samples = new List<SensorSample>();
        for (int i = 0; i < 120; i++)
            samples.Add(new SensorSample(
                Now.AddSeconds(i - 120), 60, 65, 40, i < 60 ? 10 : 95,
                60, i < 60 ? 30 : 170));
        var markers = new[]
        {
            new SessionMarker(Now.AddSeconds(-60),
                @"travou, log em C:\Users\gabriel\x",
                SessionMarkerKind.Travamento),
        };
        string pack = EpisodeSupportPack.Build(
            Array.Empty<DiagnosisFinding>(), Pattern(),
            Array.Empty<PowerExperimentRun>(),
            SessionEpisodeAnalysis.Analyze(samples), Now,
            SessionMarkerCorrelation.Correlate(samples, markers));
        Assert.Contains("Marcadores e correlação", pack);
        Assert.Contains("Travamento: 1", pack);
        Assert.Contains("antes do fim da sessão", pack);
        Assert.DoesNotContain("gabriel", pack, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(@"C:\Users", pack);
    }
}
