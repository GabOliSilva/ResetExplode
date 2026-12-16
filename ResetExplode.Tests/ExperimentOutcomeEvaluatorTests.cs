using Xunit;

namespace ResetExplode.Tests;

public sealed class ExperimentOutcomeEvaluatorTests
{
    private static readonly DateTimeOffset Start =
        new(2026, 12, 10, 12, 0, 0, TimeSpan.FromHours(-3));

    private static WindowsEventSample Cut(DateTimeOffset when) =>
        new(when, "Microsoft-Windows-Kernel-Power", 41, BugcheckCode: 0, SleepInProgress: 0);

    private static PowerExperimentRun Run() =>
        new("tomada", Start, Start, ExperimentOutcome.Estavel, "", 4);

    private static List<WindowsEventSample> Before() => new()
    {
        Cut(Start.AddHours(-30)), Cut(Start.AddHours(-24)),
        Cut(Start.AddHours(-18)), Cut(Start.AddHours(-12)),
    };

    [Fact]
    public void CorteDepois_NaoResolveu()
    {
        var events = Before(); events.Add(Cut(Start.AddHours(1)));
        OutcomeVerdict v = ExperimentOutcomeEvaluator.Evaluate(
            Run(), events, Start.AddHours(3));
        Assert.Equal("nao-resolveu", v.Direction);
        Assert.Equal(1, v.EpisodesAfter);
        Assert.DoesNotContain("a causa", v.Text, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void PoucasHorasLimpo_AindaECedo()
    {
        OutcomeVerdict v = ExperimentOutcomeEvaluator.Evaluate(
            Run(), Before(), Start.AddHours(3));
        Assert.Equal("cedo", v.Direction);
        Assert.Contains("ainda é cedo", v.Text);
    }

    [Fact]
    public void Quase48Horas_TextoNaoMostraJanelaIgualAoMinimo()
    {
        OutcomeVerdict v = ExperimentOutcomeEvaluator.Evaluate(
            Run(), Before(), Start.AddHours(47.96));
        Assert.Equal("cedo", v.Direction);
        Assert.DoesNotContain("em 48 h, mas ainda é cedo", v.Text);
        Assert.Contains("mínimo de observação é 48 h", v.Text);
    }

    [Fact]
    public void DoisDiasLimpoComRitmoDeSeisHoras_IndicioDeMelhora()
    {
        OutcomeVerdict v = ExperimentOutcomeEvaluator.Evaluate(
            Run(), Before(), Start.AddHours(49));
        Assert.Equal("melhora", v.Direction);
        Assert.Contains("não prova", v.Text);
    }

    [Fact]
    public void SuspencaoNaoContaComoCorte()
    {
        var events = Before();
        events.Add(new WindowsEventSample(Start.AddHours(2),
            "Microsoft-Windows-Kernel-Power", 41, BugcheckCode: 0, SleepInProgress: 6));
        OutcomeVerdict v = ExperimentOutcomeEvaluator.Evaluate(
            Run(), events, Start.AddHours(49));
        Assert.Equal("melhora", v.Direction);
        Assert.Equal(0, v.EpisodesAfter);
    }

    [Fact]
    public void HistoricoDoDiagnostico_NaoRepeteMesmoQuadroNoDia()
    {
        var history = new[]
        {
            new HistoryEvent("1", Start, "diagnostico",
                GuidedDiagnosis.HistoryTitle, "quadro A", "aviso",
                new Dictionary<string, double>()),
        };
        Assert.False(GuidedDiagnosis.ShouldRecordHistory(
            history, "quadro A", Start.AddHours(2)));
        Assert.True(GuidedDiagnosis.ShouldRecordHistory(
            history, "quadro B", Start.AddHours(2)));
        Assert.True(GuidedDiagnosis.ShouldRecordHistory(
            history, "quadro A", Start.AddHours(25)));
        Assert.True(GuidedDiagnosis.ShouldRecordHistory(
            Array.Empty<HistoryEvent>(), "quadro A", Start));
    }

    [Fact]
    public void SemBaseAnterior_NaoAfirmaMelhora()
    {
        OutcomeVerdict zero = ExperimentOutcomeEvaluator.Evaluate(
            Run(), new List<WindowsEventSample>(), Start.AddHours(49));
        Assert.Equal("sem-base", zero.Direction);
        Assert.Contains("sem base", zero.Text);
        OutcomeVerdict one = ExperimentOutcomeEvaluator.Evaluate(
            Run(), new List<WindowsEventSample> { Cut(Start.AddHours(-10)) },
            Start.AddHours(49));
        Assert.Equal("sem-base", one.Direction);
    }

    [Fact]
    public void PrazoExigido_MaiorEntre48hEMediana()
    {
        Assert.Equal(TimeSpan.FromHours(48),
            ExperimentOutcomeEvaluator.RequiredObservation(null));
        Assert.Equal(TimeSpan.FromHours(48),
            ExperimentOutcomeEvaluator.RequiredObservation(TimeSpan.FromHours(6)));
        Assert.Equal(TimeSpan.FromDays(7),
            ExperimentOutcomeEvaluator.RequiredObservation(TimeSpan.FromDays(7)));
    }

    [Fact]
    public void CedoSemBase_NaoInventaMedianaZero()
    {
        // 0 ou 1 episódio antes: não há ritmo; o texto não pode dizer
        // que os cortes vinham "a cada 0,0 h (mediana)".
        OutcomeVerdict zero = ExperimentOutcomeEvaluator.Evaluate(
            Run(), new List<WindowsEventSample>(), Start.AddHours(3));
        Assert.Equal("cedo", zero.Direction);
        Assert.DoesNotContain("mediana", zero.Text);
        Assert.Contains("0 episódios registrados", zero.Text);
        OutcomeVerdict one = ExperimentOutcomeEvaluator.Evaluate(
            Run(), new List<WindowsEventSample> { Cut(Start.AddHours(-10)) },
            Start.AddHours(3));
        Assert.Equal("cedo", one.Direction);
        Assert.DoesNotContain("mediana", one.Text);
        Assert.Contains("1 episódio registrado", one.Text);
        // Com ritmo real, a mediana continua aparecendo.
        OutcomeVerdict comRitmo = ExperimentOutcomeEvaluator.Evaluate(
            Run(), Before(), Start.AddHours(3));
        Assert.Contains("mediana", comRitmo.Text);
    }
}
