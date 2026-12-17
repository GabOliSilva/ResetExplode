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
        Assert.Contains("4 cortes", first.Evidence);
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
    public void SuspencaoInterrompidaNaoEhCorte_MasViraIndicioProprio()
    {
        var events = new[]
        {
            new WindowsEventSample(Now.AddDays(-1),
                "Microsoft-Windows-Kernel-Power", 41, 0, 6),
        };
        // Único sinal da janela: indício próprio, zero episódio abrupto.
        var finding = Assert.Single(GuidedDiagnosis.Analyze(events, Now));
        Assert.Equal("Suspensões interrompidas", finding.Title);
        Assert.Equal(0, ShutdownPattern.Analyze(events, Now).EpisodeCount);

        // Repetida ao lado de corte: continua indício, sem virar corte.
        var repetida = events.Concat(new[]
        {
            new WindowsEventSample(Now.AddDays(-2),
                "Microsoft-Windows-Kernel-Power", 41, 0, 6),
            Abrupt(1),
        }).ToArray();
        var findings = GuidedDiagnosis.Analyze(repetida, Now);
        Assert.Contains(findings, f => f.Title == "Suspensões interrompidas");
        Assert.Equal(1, ShutdownPattern.Analyze(repetida, Now).EpisodeCount);

        // Uma isolada ao lado de corte fica só no contexto.
        var isolada = events.Concat(new[] { Abrupt(1) }).ToArray();
        Assert.DoesNotContain(GuidedDiagnosis.Analyze(isolada, Now),
            f => f.Title == "Suspensões interrompidas");
    }

    [Fact]
    public void TelaAzulDuranteSuspensaoEhAnotada()
    {
        var events = new[]
        {
            new WindowsEventSample(Now.AddDays(-1),
                "Microsoft-Windows-Kernel-Power", 41, 0x9F, 6),
        };
        var finding = Assert.Single(GuidedDiagnosis.Analyze(events, Now));
        Assert.Contains("durante suspensão/retomada", finding.Evidence);
    }

    [Fact]
    public void UltimoDesligamento_LimpoInesperadoOuNaoIdentificado()
    {
        WindowsEventSample Ev(DateTimeOffset when, string provider, int id,
            long? bug = null, int? sleep = null) => new(when, provider, id, bug, sleep);
        var limpo = new[]
        {
            Ev(Now.AddHours(-3), "EventLog", 6006),
            Ev(Now.AddHours(-2), "EventLog", 6005),
        };
        ShutdownContextResult c1 = ShutdownContext.Analyze(limpo, Now);
        Assert.Equal("limpo", c1.LastShutdownKind);
        Assert.Contains("Inicialização Rápida", ShutdownContext.Describe(c1));

        var inesperado = new[]
        {
            Ev(Now.AddHours(-3), "Microsoft-Windows-Kernel-Power", 41, 0, 0),
            Ev(Now.AddHours(-2), "EventLog", 6005),
        };
        Assert.Equal("inesperado",
            ShutdownContext.Analyze(inesperado, Now).LastShutdownKind);

        var soBoot = new[] { Ev(Now.AddHours(-2), "EventLog", 6005) };
        Assert.Equal("não identificado",
            ShutdownContext.Analyze(soBoot, Now).LastShutdownKind);
        Assert.Contains("EventID=6006",
            OcCheck.CriticalShutdownQuery(Now.UtcDateTime.AddDays(-30)));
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
        Assert.Contains("1 tela azul", finding.Evidence);
        Assert.Single(GuidedDiagnosis.BugcheckEpisodes(events));
    }

    [Fact]
    public void TelaAzul_DuplicadosIdenticosNaoContamEmDobro()
    {
        // Dois Kernel 41 idênticos (mesmo segundo) + dois WER: são dois
        // episódios, não três — o pareamento é por ocorrência.
        var events = new[]
        {
            new WindowsEventSample(Now.AddDays(-1),
                "Microsoft-Windows-Kernel-Power", 41, 0x124, 0),
            new WindowsEventSample(Now.AddDays(-1),
                "Microsoft-Windows-Kernel-Power", 41, 0x124, 0),
            new WindowsEventSample(Now.AddDays(-1).AddMinutes(2),
                "Microsoft-Windows-WER-SystemErrorReporting", 1001),
            new WindowsEventSample(Now.AddDays(-1).AddMinutes(2),
                "Microsoft-Windows-WER-SystemErrorReporting", 1001),
        };
        Assert.Equal(2, GuidedDiagnosis.BugcheckEpisodes(events).Count);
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

    [Fact]
    public void ContagemNoTeto_ApareceComoPiso()
    {
        var events = Enumerable.Range(0, 3).Select(i =>
            new WindowsEventSample(Now.AddDays(-i - 1),
                "Microsoft-Windows-WHEA-Logger", 19)).ToList();
        var finding = Assert.Single(GuidedDiagnosis.Analyze(
            events, Now, noisyCapped: true));
        Assert.Contains("3+ erros WHEA", finding.Evidence);
        var exato = Assert.Single(GuidedDiagnosis.Analyze(events, Now));
        Assert.Contains("3 erros WHEA", exato.Evidence);
    }
}

public sealed class GuidedDiagnosisUnreadableTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 14, 1, 0, 0, TimeSpan.Zero);
    [Fact]
    public void KernelPower41SemCampos_NaoViraCorteSemTelaAzul()
    {
        var semCampos = new WindowsEventSample(
            Now.AddDays(-1), "Microsoft-Windows-Kernel-Power", 41);
        var soCodigo = new WindowsEventSample(
            Now.AddDays(-1), "Microsoft-Windows-Kernel-Power", 41, 0, null);
        var soSuspensao = new WindowsEventSample(
            Now.AddDays(-1), "Microsoft-Windows-Kernel-Power", 41, null, 6);
        foreach (WindowsEventSample e in new[] { semCampos, soCodigo, soSuspensao })
        {
            Assert.False(GuidedDiagnosis.IsAbruptShutdown(e));
            Assert.False(GuidedDiagnosis.IsInterruptedSleep(e));
            Assert.True(GuidedDiagnosis.IsUnreadableKernelPower(e));
        }
        var finding = Assert.Single(GuidedDiagnosis.Analyze(new[] { semCampos }, Now));
        Assert.Equal("Desligamentos sem campos legíveis", finding.Title);
        Assert.DoesNotContain("sem código de erro", finding.Evidence);
        Assert.Equal(0, ShutdownPattern.Analyze(new[] { semCampos }, Now).EpisodeCount);
    }
}
