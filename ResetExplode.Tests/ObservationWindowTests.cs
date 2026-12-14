using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Janela de observação ativa: vencida pede desfecho na central de
/// recomendações, em andamento só lembra o prazo, bloqueio suprime.
/// </summary>
public sealed class ObservationWindowTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 14, 6, 0, 0, TimeSpan.Zero);

    private static PowerExperimentRun Run(
        string step, ExperimentOutcome outcome, double hoursAgo) =>
        new(step, Now.AddHours(-hoursAgo), null, outcome, "", 3);

    [Fact]
    public void EmTesteRecente_EmObservacaoComPrazo()
    {
        var state = ObservationWindow.Current(
            new[] { Run("cabo-pcie", ExperimentOutcome.EmTeste, 10) }, Now);
        Assert.NotNull(state);
        Assert.False(state!.Due);
        Assert.Equal(TimeSpan.FromHours(38), state.Remaining);
    }

    [Fact]
    public void EmTesteAntigo_Vencida()
    {
        var state = ObservationWindow.Current(
            new[] { Run("cabo-pcie", ExperimentOutcome.EmTeste, 72) }, Now);
        Assert.True(state!.Due);
        Assert.Equal(TimeSpan.Zero, state.Remaining);
    }

    [Fact]
    public void DesfechoRegistradoOuBloqueio_SemAviso()
    {
        Assert.Null(ObservationWindow.Current(
            new[] { Run("cabo-pcie", ExperimentOutcome.Estavel, 72) }, Now));
        Assert.Null(ObservationWindow.Current(new[]
        {
            Run("cabo-pcie", ExperimentOutcome.EmTeste, 72),
            Run("carga-gpu", ExperimentOutcome.BloqueadoSeguranca, 1),
        }, Now));
        Assert.Null(ObservationWindow.Current(
            Array.Empty<PowerExperimentRun>(), Now));
    }

    [Fact]
    public void Recomendacao_VencidaPedeDesfechoSemAfirmarResolvido()
    {
        var runs = new[] { Run("cabo-pcie", ExperimentOutcome.EmTeste, 72) };
        var result = RecommendationEngine.Build(
            Array.Empty<HistoryEvent>(), Now, powerRuns: runs);
        Recommendation rec = result.First(r => r.Priority == 85);
        Assert.Contains("desfecho", rec.Title);
        Assert.Contains("não prova de causa", rec.Detail);
        Assert.Equal("PageOc", rec.PageTag);
    }

    [Fact]
    public void Recomendacao_EmAndamentoSoLembraPrazo()
    {
        var runs = new[] { Run("tomada", ExperimentOutcome.EmTeste, 10) };
        var result = RecommendationEngine.Build(
            Array.Empty<HistoryEvent>(), Now, powerRuns: runs);
        Assert.Contains(result, r => r.Priority == 35);
        Assert.DoesNotContain(result, r => r.Priority == 85);
    }

    [Fact]
    public void MedianaLonga_PrazoSegueVeredito()
    {
        var runs = new[] { Run("tomada", ExperimentOutcome.EmTeste, 49) };
        var state = ObservationWindow.Current(runs, Now, TimeSpan.FromDays(7));
        Assert.NotNull(state);
        Assert.False(state!.Due);
        var result = RecommendationEngine.Build(
            Array.Empty<HistoryEvent>(), Now, powerRuns: runs,
            medianIntervalBefore: TimeSpan.FromDays(7));
        Assert.DoesNotContain(result, r => r.Priority == 85);
        Assert.Contains(result, r => r.Priority == 35);
    }

    [Fact]
    public void ExperimentoFuturo_NaoSuprimeUrgentes()
    {
        HistoryEvent Ev(string title, DateTimeOffset when, string sev = "aviso") =>
            new(Guid.NewGuid().ToString(), when, "diagnostico", title, "x", sev,
                new Dictionary<string, double> { ["max24h"] = 4 });
        var events = new[]
        {
            Ev(GuidedDiagnosis.HistoryTitle, Now.AddDays(-1)),
            Ev("Sessão de sensores interrompida recuperada", Now.AddDays(-1)),
            Ev("Experimento de energia: tomada", Now.AddDays(30)),
        };
        var result = RecommendationEngine.Build(events, Now);
        Assert.Contains(result, r => r.Priority == 90);
        Assert.Contains(result, r => r.Priority == 88);
    }

    [Fact]
    public void ExperimentoPassado_SuprimeUrgentes()
    {
        HistoryEvent Ev(string title, DateTimeOffset when) =>
            new(Guid.NewGuid().ToString(), when, "diagnostico", title, "x", "aviso",
                new Dictionary<string, double> { ["max24h"] = 4 });
        var events = new[]
        {
            Ev(GuidedDiagnosis.HistoryTitle, Now.AddDays(-2)),
            Ev("Sessão de sensores interrompida recuperada", Now.AddDays(-2)),
            Ev("Experimento de energia: tomada", Now.AddDays(-1)),
        };
        var result = RecommendationEngine.Build(events, Now);
        Assert.DoesNotContain(result, r => r.Priority == 90);
        Assert.DoesNotContain(result, r => r.Priority == 88);
    }
}
