using Xunit;

namespace ResetExplode.Tests;

/// <summary>Sentinela opt-in: arma só sem evidência pendente; rotação só apaga o próprio formato.</summary>
public sealed class SentinelRulesTests
{
    [Fact]
    public void AutoArm_SoComOptInSemGravacaoSemRecuperada()
    {
        Assert.True(SentinelRules.ShouldAutoArm(true, false, false));
        Assert.False(SentinelRules.ShouldAutoArm(false, false, false));
        Assert.False(SentinelRules.ShouldAutoArm(true, true, false));
        Assert.False(SentinelRules.ShouldAutoArm(true, false, true));
    }

    [Fact]
    public void Rotacao_NomeCarimbadoEFormatoEstrito()
    {
        string name = SentinelRules.RotatedFileName(
            new DateTimeOffset(2026, 12, 14, 8, 15, 30, TimeSpan.FromHours(-3)));
        Assert.Equal("sessao-sentinela-20261214-081530.csv", name);
        Assert.True(SentinelRules.IsRotatedFileName(name));
        Assert.False(SentinelRules.IsRotatedFileName("sessao-sentinela-ontem.csv"));
        Assert.False(SentinelRules.IsRotatedFileName("sessao-sentinela-20261214-081530.txt"));
        Assert.False(SentinelRules.IsRotatedFileName("outro-20261214-081530.csv"));
        Assert.False(SentinelRules.IsRotatedFileName(null));
    }

    [Fact]
    public void Rotacao_MantemRecentesENuncaApagaAlheio()
    {
        var files = new List<string>
        {
            "sessao-sentinela-20261210-010000.csv",
            "sessao-sentinela-20261214-010000.csv",
            "sessao-sentinela-20261212-010000.csv",
            "sessao-sentinela-20261213-010000.csv",
            "sessao-sentinela-20261211-010000.csv",
            "sessao-sentinela-20261209-010000.csv",
            "historico.json",
            "sessao-sensores.diario",
        };
        List<string> prune = SentinelRules.FilesToPrune(files, keep: 5);
        Assert.Equal(new[] { "sessao-sentinela-20261209-010000.csv" }, prune);
        Assert.Empty(SentinelRules.FilesToPrune(files, keep: 10));
    }

    [Fact]
    public void Rotacao_AcimaDoTetoNaoApagaNenhum()
    {
        var files = new List<string>
        {
            "sessao-sentinela-20261214-010000.csv",
            "sessao-sentinela-20261213-010000.csv",
            "sessao-sentinela-20261212-010000.csv",
            "sessao-sentinela-20261211-010000.csv",
        };
        // Acima do teto: lista vazia e truncado sinalizado.
        Assert.Empty(SentinelRules.FilesToPruneCapped(
            files, keep: 1, maxScan: 3, out bool acima));
        Assert.True(acima);
        // No teto exato: poda normal, sem truncar.
        Assert.Equal(3, SentinelRules.FilesToPruneCapped(
            files, keep: 1, maxScan: 4, out bool exato).Count);
        Assert.False(exato);
        // Teto zero com arquivo presente: truncado, nada apagado.
        Assert.Empty(SentinelRules.FilesToPruneCapped(
            files, keep: 1, maxScan: 0, out bool zero));
        Assert.True(zero);
    }

    [Fact]
    public void RotatedStatus_SoAfirmaGuardadoSeGravou()
    {
        Assert.Contains("guardada em CSV", SentinelRules.RotatedStatus(true));
        Assert.Contains("não consegui guardar",
            SentinelRules.RotatedStatus(false));
    }
}
