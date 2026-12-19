using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Régua do veredito da página inicial (DashSummaryPresentation.BuildVerdict):
/// problema confirmado vence, atenção vem depois, leitura faltando nunca
/// vira "está tudo bem" e sem item lido nada é afirmado.
/// </summary>
public sealed class HomeVerdictTests
{
    private static DashCheck Ok(string title = "Item") =>
        new(title, "tudo certo.", true);

    private static DashCheck Attention(string title = "Item") =>
        new(title, "merece atenção.", false);

    private static DashCheck Problem(string title = "Erros de hardware (7 dias)") =>
        new(title, "2 WHEA em 7 dias.", false, DashCheckSeverity.Problem);

    private static DashCheck Unreadable(string title = "Erros de hardware (7 dias)") =>
        new(title, "Não foi possível ler o registro do Windows.", false,
            DashCheckSeverity.Attention, Unreadable: true);

    [Fact]
    public void SemItens_NadaAfirmado()
    {
        foreach (var checks in new IReadOnlyList<DashCheck>?[]
                 { null, Array.Empty<DashCheck>() })
        {
            var v = DashSummaryPresentation.BuildVerdict(checks, 5);
            Assert.Equal(HomeVerdictKind.Unknown, v.Kind);
            Assert.Empty(v.Reasons);
            Assert.Equal(0, v.HiddenReasons);
        }
    }

    [Fact]
    public void TudoOkECompleto_EstaTudoBem()
    {
        var v = DashSummaryPresentation.BuildVerdict(
            new[] { Ok("a"), Ok("b"), Ok("c") }, 3);
        Assert.Equal(HomeVerdictKind.AllOk, v.Kind);
        Assert.Equal("Está tudo bem.", v.Headline);
        Assert.Empty(v.Reasons);
    }

    [Fact]
    public void TudoOkMasChecklistCurto_NaoAfirmaTudoBem()
    {
        // Só 2 dos 5 itens esperados foram coletados: o que foi lido
        // está bem, mas afirmar "está tudo bem" seria chute.
        var v = DashSummaryPresentation.BuildVerdict(
            new[] { Ok("a"), Ok("b") }, 5);
        Assert.Equal(HomeVerdictKind.Incomplete, v.Kind);
        Assert.NotEqual("Está tudo bem.", v.Headline);
    }

    [Fact]
    public void ExpectedCountZeroOuNegativo_UsaOChecklistPresente()
    {
        foreach (int expected in new[] { 0, -1 })
        {
            var v = DashSummaryPresentation.BuildVerdict(
                new[] { Ok("a") }, expected);
            Assert.Equal(HomeVerdictKind.AllOk, v.Kind);
        }
    }

    [Fact]
    public void ProblemaConfirmado_VenceAtencaoEComecaOsMotivos()
    {
        var v = DashSummaryPresentation.BuildVerdict(
            new[] { Attention("Modo de Jogo ligado"), Problem(), Ok() }, 3);
        Assert.Equal(HomeVerdictKind.Problem, v.Kind);
        Assert.Equal("Tem um problema que merece cuidado.", v.Headline);
        Assert.Equal(DashCheckSeverity.Problem, v.Reasons[0].Severity);
        Assert.Equal(2, v.Reasons.Count);
    }

    [Fact]
    public void AtencaoSemProblema_MereceAtencao()
    {
        var v = DashSummaryPresentation.BuildVerdict(
            new[] { Ok(), Attention("Portas COM livres") }, 2);
        Assert.Equal(HomeVerdictKind.Attention, v.Kind);
        Assert.Equal("Merece atenção.", v.Headline);
        var only = Assert.Single(v.Reasons);
        Assert.Equal("Portas COM livres", only.Title);
    }

    [Fact]
    public void RegistroIlegivel_SozinhoEhIncompleto_NuncaProblema()
    {
        // F03 na régua: não ler o registro não é problema da máquina
        // nem "sem erros" — é verificação que faltou.
        var v = DashSummaryPresentation.BuildVerdict(
            new[] { Ok(), Unreadable() }, 2);
        Assert.Equal(HomeVerdictKind.Incomplete, v.Kind);
        var only = Assert.Single(v.Reasons);
        Assert.True(only.Unreadable);
    }

    [Fact]
    public void AtencaoComLeituraFaltando_AvisaDosDois()
    {
        var v = DashSummaryPresentation.BuildVerdict(
            new[] { Attention("Sensores da CPU"), Unreadable() }, 2);
        Assert.Equal(HomeVerdictKind.Attention, v.Kind);
        Assert.Contains("nem tudo pôde ser verificado", v.Headline);
        Assert.Equal(2, v.Reasons.Count);
        Assert.False(v.Reasons[0].Unreadable);
    }

    [Fact]
    public void Motivos_NoMaximoTresProblemasPrimeiro_RestoContado()
    {
        var checks = new[]
        {
            Attention("a1"), Attention("a2"), Problem("p1"),
            Attention("a3"), Problem("p2"),
        };
        var v = DashSummaryPresentation.BuildVerdict(checks, 5);
        Assert.Equal(HomeVerdictKind.Problem, v.Kind);
        Assert.Equal(3, v.Reasons.Count);
        Assert.Equal(2, v.HiddenReasons);
        Assert.All(v.Reasons.Take(2),
            r => Assert.Equal(DashCheckSeverity.Problem, r.Severity));
    }

    [Fact]
    public void BuildHealth_ClassificaSeveridadeEIlegivel()
    {
        // Erros de hardware registrados de verdade: problema.
        var comErros = DashSummaryPresentation.BuildHealth(
            null, null, new HardwareErrors(2, 0, null, null), null, null, null);
        var item = Assert.Single(comErros);
        Assert.False(item.Ok);
        Assert.Equal(DashCheckSeverity.Problem, item.Severity);
        Assert.False(item.Unreadable);

        // Registro ilegível: ilegível, sem severidade de problema.
        var ilegivel = DashSummaryPresentation.BuildHealth(
            null, null, new HardwareErrors(0, 0, null, "falhou"), null, null, null);
        var itemI = Assert.Single(ilegivel);
        Assert.False(itemI.Ok);
        Assert.True(itemI.Unreadable);
        Assert.Equal(DashCheckSeverity.Attention, itemI.Severity);

        // Sem erros e leitura boa: OK, régua fecha em "está tudo bem"
        // quando o checklist esperado é só esse item.
        var limpo = DashSummaryPresentation.BuildHealth(
            null, null, new HardwareErrors(0, 0, null, null), null, null, null);
        Assert.True(Assert.Single(limpo).Ok);
        Assert.Equal(HomeVerdictKind.AllOk,
            DashSummaryPresentation.BuildVerdict(limpo, 1).Kind);

        // Sensor sem leitura é atenção, nunca problema confirmado.
        var sensores = DashSummaryPresentation.BuildHealth(
            SensorMonitor.CpuSensorProblem.ReadFailed, "A leitura falhou. Tente de novo.",
            new HardwareErrors(0, 0, null, null), null, null, null);
        Assert.All(sensores, c => Assert.NotEqual(
            DashCheckSeverity.Problem, c.Severity));
        Assert.Equal(HomeVerdictKind.Attention,
            DashSummaryPresentation.BuildVerdict(sensores, 2).Kind);
    }
}
