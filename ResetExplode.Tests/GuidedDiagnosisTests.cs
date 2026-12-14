using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Diagnóstico guiado: indícios ordenados a partir do registro do Windows,
/// sem nunca afirmar a causa e sem concluir saúde na falta de evidência.
/// </summary>
public sealed class GuidedDiagnosisTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 14, 1, 0, 0, TimeSpan.Zero);

    private static WindowsEventSample Abrupt(int daysAgo) => new(
        Now.AddDays(-daysAgo), "Microsoft-Windows-Kernel-Power", 41, 0, 0);

    [Fact]
    public void CortesRepetidosSemTelaAzul_IndicioDeEnergiaPrimeiro()
    {
        var findings = GuidedDiagnosis.Analyze(
            new[] { Abrupt(0), Abrupt(1), Abrupt(2), Abrupt(5) }, Now);
        var first = Assert.Single(findings);
        Assert.Equal(1, first.Priority);
        Assert.Contains("4 corte(s)", first.Evidence);
        Assert.Contains("backup", first.NextStep);
        Assert.Contains("conector", first.NextStep);
    }

    [Fact]
    public void TelaAzulNaoViraCorteDeEnergia()
    {
        var events = new[]
        {
            new WindowsEventSample(Now.AddDays(-1),
                "Microsoft-Windows-Kernel-Power", 41, 0x124, 0),
            new WindowsEventSample(Now.AddDays(-2),
                "Microsoft-Windows-WER-SystemErrorReporting", 1001),
        };
        var findings = GuidedDiagnosis.Analyze(events, Now);
        var finding = Assert.Single(findings);
        Assert.Equal("Telas azuis registradas", finding.Title);
    }

    [Fact]
    public void SuspencaoInterrompidaNaoEhCorte()
    {
        var events = new[]
        {
            new WindowsEventSample(Now.AddDays(-1),
                "Microsoft-Windows-Kernel-Power", 41, 0, 6),
        };
        Assert.Empty(GuidedDiagnosis.Analyze(events, Now));
    }

    [Fact]
    public void OrdemDePrioridadeEForaDaJanelaIgnorado()
    {
        var events = new[]
        {
            new WindowsEventSample(Now.AddDays(-1), "Display", 4101),
            new WindowsEventSample(Now.AddDays(-1), "Microsoft-Windows-WHEA-Logger", 18),
            Abrupt(60),
        };
        var findings = GuidedDiagnosis.Analyze(events, Now);
        Assert.Equal(new[] { 3, 4 }, findings.Select(f => f.Priority).ToArray());
    }

    [Fact]
    public void SemEvidencia_NaoConcluiSaude()
    {
        Assert.Empty(GuidedDiagnosis.Analyze(Array.Empty<WindowsEventSample>(), Now));
        Assert.Contains("não prova", GuidedDiagnosis.NoEvidenceText());
    }

    [Fact]
    public void NenhumTextoAfirmaCausa()
    {
        var events = new[]
        {
            Abrupt(0), Abrupt(1), Abrupt(2),
            new WindowsEventSample(Now, "Display", 4101),
            new WindowsEventSample(Now, "Microsoft-Windows-WHEA-Logger", 18),
            new WindowsEventSample(Now, "EventLog", 6008),
        };
        foreach (var finding in GuidedDiagnosis.Analyze(events, Now))
        {
            Assert.DoesNotContain("a causa é", finding.Evidence + finding.NextStep);
            Assert.DoesNotContain("certamente", finding.Evidence + finding.NextStep);
        }
    }

    [Fact]
    public void ConsultaDeDesligamento_CobreOsTresEventos()
    {
        var since = new DateTime(2026, 11, 14, 0, 0, 0, DateTimeKind.Utc);
        string critical = OcCheck.CriticalShutdownQuery(since);
        Assert.Contains("Microsoft-Windows-Kernel-Power", critical);
        Assert.Contains("EventID=41", critical);
        Assert.Contains("EventID=6008", critical);
        Assert.Contains("EventID=1001", critical);
        Assert.DoesNotContain("WHEA", critical);
        string noisy = OcCheck.NoisyShutdownQuery(since);
        Assert.Contains("Microsoft-Windows-WHEA-Logger", noisy);
        Assert.Contains("EventID=4101", noisy);
        Assert.DoesNotContain("EventID=41)", noisy);
    }

    [Fact]
    public void TempestadeWhea_NaoExpulsaCortesDoTeto()
    {
        var critical = new[] { Abrupt(1), Abrupt(2), Abrupt(3) };
        var noisy = Enumerable.Range(0, 1000)
            .Select(i => new WindowsEventSample(
                Now.AddMinutes(-i), "Microsoft-Windows-WHEA-Logger", 18))
            .ToList();
        var merged = OcCheck.MergeCapped(critical, noisy, 400, OcCheck.MaxNoisyEvents);
        Assert.Equal(3, merged.Count(GuidedDiagnosis.IsAbruptShutdown));
        Assert.Equal(OcCheck.MaxNoisyEvents, merged.Count(GuidedDiagnosis.IsWhea));
    }

    [Fact]
    public void TelaAzul_Par41eWerContaUmaVez()
    {
        var events = new[]
        {
            new WindowsEventSample(Now.AddDays(-1),
                "Microsoft-Windows-Kernel-Power", 41, 0x124, 0),
            new WindowsEventSample(Now.AddDays(-1).AddMinutes(2),
                "Microsoft-Windows-WER-SystemErrorReporting", 1001),
        };
        var finding = Assert.Single(GuidedDiagnosis.Analyze(events, Now));
        Assert.Contains("1 tela(s) azul(is)", finding.Evidence);
        Assert.Single(GuidedDiagnosis.BugcheckEpisodes(events));
    }

    [Fact]
    public void TelaAzul_DoisEpisodiosDistintosContamDois()
    {
        var events = new[]
        {
            new WindowsEventSample(Now.AddDays(-1),
                "Microsoft-Windows-Kernel-Power", 41, 0x124, 0),
            new WindowsEventSample(Now.AddDays(-1).AddMinutes(2),
                "Microsoft-Windows-WER-SystemErrorReporting", 1001),
            new WindowsEventSample(Now.AddDays(-3),
                "Microsoft-Windows-WER-SystemErrorReporting", 1001),
        };
        Assert.Equal(2, GuidedDiagnosis.BugcheckEpisodes(events).Count);
    }
}
