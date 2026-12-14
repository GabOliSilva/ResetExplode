using Xunit;

namespace ResetExplode.Tests;

public sealed class PowerExperimentPresentationTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 14, 4, 0, 0, TimeSpan.FromHours(-3));

    [Fact]
    public void Rows_MarcaProximoPassoEEstado()
    {
        var runs = new[]
        {
            new PowerExperimentRun("backup", Now, Now, ExperimentOutcome.Estavel, "ok", 7),
        };
        List<PowerExperimentRow> rows = PowerExperimentPresentation.Rows(runs);
        Assert.Equal(PowerExperiment.Steps.Count, rows.Count);
        Assert.Contains("ficou estável", rows[0].State);
        Assert.True(rows[1].IsNext);
        Assert.StartsWith("PRÓXIMO PASSO", rows[1].State);
        Assert.StartsWith("Pare se:", rows[1].StopCondition);
    }

    [Fact]
    public void Summary_BloqueioETudoRegistrado()
    {
        var blocked = new[]
        {
            new PowerExperimentRun("conectores", Now, Now,
                ExperimentOutcome.BloqueadoSeguranca, "", 7),
        };
        Assert.Contains("bloqueio de segurança",
            PowerExperimentPresentation.Summary(blocked), StringComparison.OrdinalIgnoreCase);
        var all = PowerExperiment.Steps.Select(s => new PowerExperimentRun(
            s.Id, Now, Now, ExperimentOutcome.Inconclusivo, "", 0)).ToList();
        Assert.Contains("Todos os passos", PowerExperimentPresentation.Summary(all));
    }

    [Fact]
    public void AppSettings_SaneiaExperimentosDoArquivo()
    {
        var settings = new AppSettings
        {
            PowerExperiments = new()
            {
                new PowerExperimentRun("inventado", Now, Now, ExperimentOutcome.Estavel, "", 0),
                new PowerExperimentRun("backup", Now, Now, (ExperimentOutcome)99, "", 0),
            },
        };
        settings.Sanitize();
        Assert.Single(settings.PowerExperiments);
        Assert.Equal(ExperimentOutcome.Inconclusivo, settings.PowerExperiments[0].Outcome);
    }

    [Fact]
    public void Busca_AchaChecklistDeEnergia()
    {
        Assert.Contains(PageSearch.Filter("desligando"),
            e => e.PageTag == "PageOc");
        Assert.Contains(PageSearch.Filter("checklist fonte"),
            e => e.PageTag == "PageOc");
    }
}
