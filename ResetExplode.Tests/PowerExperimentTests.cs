using Xunit;

namespace ResetExplode.Tests;

public sealed class PowerExperimentTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 14, 4, 0, 0, TimeSpan.FromHours(-3));

    private static PowerExperimentRun Run(string step, ExperimentOutcome outcome, int daysAgo = 1) =>
        new(step, Now.AddDays(-daysAgo), Now.AddDays(-daysAgo).AddHours(1), outcome, "", 5);

    [Fact]
    public void Catalogo_OrdemSeguraSemCargaAntesDeCarga()
    {
        Assert.Equal(PowerExperiment.Steps.Count,
            PowerExperiment.Steps.Select(s => s.Id).Distinct().Count());
        int ultimaSemCarga = PowerExperiment.Steps.Where(s => !s.RequiresLoad).Max(s => s.Order);
        int primeiraComCarga = PowerExperiment.Steps.Where(s => s.RequiresLoad).Min(s => s.Order);
        Assert.True(ultimaSemCarga < primeiraComCarga);
        foreach (PowerExperimentStep step in PowerExperiment.Steps)
        {
            Assert.False(string.IsNullOrWhiteSpace(step.Instruction));
            Assert.False(string.IsNullOrWhiteSpace(step.StopCondition));
            Assert.DoesNotContain("a causa é", step.Instruction, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("atualize a BIOS", step.Instruction, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public void NextStep_ComecaPeloBackupEAvancaUmPorVez()
    {
        Assert.Equal("backup", PowerExperiment.NextStep(Array.Empty<PowerExperimentRun>())?.Id);
        var runs = new[] { Run("backup", ExperimentOutcome.Estavel) };
        Assert.Equal("conectores", PowerExperiment.NextStep(runs)?.Id);
    }

    [Fact]
    public void NextStep_CargaExigePassosSemCargaRegistrados()
    {
        var runs = PowerExperiment.Steps.Where(s => !s.RequiresLoad)
            .Select(s => Run(s.Id, ExperimentOutcome.Inconclusivo)).ToList();
        Assert.Equal("carga-leve", PowerExperiment.NextStep(runs)?.Id);
        runs.RemoveAll(r => r.StepId == "tomada");
        // tomada volta a ser o próximo; carga não é liberada por cima
        Assert.Equal("tomada", PowerExperiment.NextStep(runs)?.Id);
    }

    [Fact]
    public void NextStep_BloqueioDeSegurancaTravaCarga()
    {
        var runs = PowerExperiment.Steps.Where(s => !s.RequiresLoad)
            .Select(s => Run(s.Id, s.Id == "conectores"
                ? ExperimentOutcome.BloqueadoSeguranca
                : ExperimentOutcome.Estavel)).ToList();
        Assert.Null(PowerExperiment.NextStep(runs));
        Assert.True(PowerExperiment.HasSafetyBlock(runs));
    }

    [Fact]
    public void NextStep_CortouNaoAvancaSozinhoParaCargaMaior()
    {
        var runs = PowerExperiment.Steps.Where(s => !s.RequiresLoad)
            .Select(s => Run(s.Id, ExperimentOutcome.Estavel)).ToList();
        runs.Add(Run("carga-leve", ExperimentOutcome.Cortou));
        // próximo é a carga de GPU, mas o registro do corte fica visível
        // para a tela decidir; o núcleo não apaga o desfecho
        Assert.Equal("carga-gpu", PowerExperiment.NextStep(runs)?.Id);
        Assert.Equal(ExperimentOutcome.Cortou,
            PowerExperiment.LatestByStep(runs)["carga-leve"].Outcome);
    }

    [Fact]
    public void Sanitize_DescartaHostilEMantemValido()
    {
        var runs = new[]
        {
            Run("passo-inventado", ExperimentOutcome.Estavel),
            Run("backup", ExperimentOutcome.Estavel) with
            {
                Note = @"salvo em C:\Users\gabriel\backup",
                EpisodesBefore = 999_999,
            },
            Run("tomada", ExperimentOutcome.Cortou) with
            {
                StartedAt = Now.AddDays(2),
            },
            Run("ventoinhas", ExperimentOutcome.EmTeste) with
            {
                EndedAt = Now.AddDays(-3),
            },
        };
        List<PowerExperimentRun> limpos = PowerExperiment.Sanitize(runs, Now);
        Assert.Equal(2, limpos.Count);
        Assert.Equal("", limpos[0].Note);
        Assert.Equal(10_000, limpos[0].EpisodesBefore);
        Assert.Null(limpos[1].EndedAt);
    }

    [Fact]
    public void EpisodiosDesconhecidos_NaoViramZero()
    {
        var run = Run("backup", ExperimentOutcome.Cortou) with { EpisodesBefore = -1 };
        List<PowerExperimentRun> limpos = PowerExperiment.Sanitize(new[] { run }, Now);
        Assert.Equal(-1, limpos[0].EpisodesBefore);
        string summary = PowerExperimentPresentation.HistorySummary(
            PowerExperiment.StepById("backup")!, limpos[0]);
        Assert.Contains("desconhecidos", summary);
        Assert.DoesNotContain(": -1", summary);
    }

    [Fact]
    public void SanitizeNote_TruncaELimpaSeparadores()
    {
        string nota = PowerExperiment.SanitizeNote("cortou; de novo\n" + new string('x', 300));
        Assert.True(nota.Length <= PowerExperiment.MaxNoteChars);
        Assert.DoesNotContain(";", nota);
        Assert.Equal("", PowerExperiment.SanitizeNote("  "));
        Assert.Equal("", PowerExperiment.SanitizeNote(null));
    }
}
