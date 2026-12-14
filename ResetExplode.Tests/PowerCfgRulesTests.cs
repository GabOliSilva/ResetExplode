using Xunit;

namespace ResetExplode.Tests;

/// <summary>powercfg com falha nunca vira sucesso declarado.</summary>
public sealed class PowerCfgRulesTests
{
    [Fact]
    public void OutputOrThrow_SucessoDevolveSaida() =>
        Assert.Equal("ok", PowerCfgRules.OutputOrThrow(
            new ExternalProcessResult(0, "ok", "", false, false), "ler o plano"));

    [Theory]
    [InlineData(1, false)]
    [InlineData(-1, false)]
    [InlineData(0, true)]
    public void OutputOrThrow_FalhaOuTimeoutLanca(int exitCode, bool timedOut) =>
        Assert.Throws<InvalidOperationException>(() =>
            PowerCfgRules.OutputOrThrow(
                new ExternalProcessResult(exitCode, "", "erro", timedOut, false),
                "restaurar o plano"));

    [Fact]
    public void Chamadores_ConferemResultadoDoPowerCfg()
    {
        string raiz = GuardasContencaoTests.RaizPublica();
        string launcher = File.ReadAllText(Path.Combine(raiz, "GameLauncher.cs"));
        string tweaks = File.ReadAllText(Path.Combine(raiz, "WindowsTweaks.cs"));
        Assert.Contains("PowerCfgRules.OutputOrThrow", launcher);
        Assert.Contains("PowerCfgRules.OutputOrThrow", tweaks);
        // Sem plano anterior conhecido, o jogo não ativa alto desempenho
        // (não haveria o que restaurar) e o ajuste não grava backup nulo.
        Assert.Contains("oldPlan == null", launcher);
        Assert.DoesNotContain("s.TweakBackup[\"power\"] = ActiveScheme();", tweaks);
    }
}
