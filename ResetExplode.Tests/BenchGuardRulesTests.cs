using Xunit;

namespace ResetExplode.Tests;

/// <summary>Exclusão mútua dos testes pesados.</summary>
public sealed class BenchGuardRulesTests
{
    [Theory]
    [InlineData(false, false, false, 0)]
    [InlineData(false, true, false, 2)]
    [InlineData(false, false, true, 2)]
    [InlineData(false, true, true, 2)]
    [InlineData(true, false, false, 1)]
    [InlineData(true, true, false, 1)]
    [InlineData(true, false, true, 1)]
    [InlineData(true, true, true, 1)]
    public void Decide_MatrizCompleta(bool own, bool other, bool stress,
        int expected) =>
        Assert.Equal(expected, (int)BenchGuardRules.Decide(own, other, stress));

    [Theory]
    [InlineData(false, false, false, false)]
    [InlineData(true, false, false, true)]
    [InlineData(false, true, false, true)]
    [InlineData(false, false, true, true)]
    [InlineData(true, true, true, true)]
    public void StressStartBlocked_BenchmarkOcOuRede(
        bool bench, bool oc, bool net, bool expected) =>
        Assert.Equal(expected,
            BenchGuardRules.StressStartBlocked(bench, oc, net));

    [Fact]
    public void Janela_StressConsultaBloqueioAntesDeComecar()
    {
        string janela = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "MainWindow.xaml.cs"));
        int inicio = janela.IndexOf("private void StartStress()",
            StringComparison.Ordinal);
        Assert.True(inicio >= 0);
        string trecho = janela[inicio..(inicio + 600)];
        Assert.Contains("StressStartBlocked(AnyBenchRunning, _ocRunning, _netRunning)",
            trecho);
    }

    [Theory]
    [InlineData(0, 0, false, false, 0)] // ninguém rodando: começa
    [InlineData(1, 1, false, false, 1)] // dono clica: cancela o próprio
    [InlineData(6, 3, false, false, 2)] // outro dono: bloqueia, não cancela alheio
    [InlineData(3, 6, false, false, 2)]
    [InlineData(1, 0, true, false, 2)]  // OC/rede/CPU rodando: bloqueia
    [InlineData(1, 0, false, true, 2)]  // stress rodando: bloqueia
    [InlineData(2, 2, true, true, 1)]   // dono sempre cancela o próprio
    public void DecideGameBench_DonoExplicito(int self, int current,
        bool otherHeavy, bool stress, int expected) =>
        Assert.Equal(expected, (int)BenchGuardRules.DecideGameBench(
            (GameBenchOwner)self, (GameBenchOwner)current, otherHeavy, stress));

    [Fact]
    public void Janela_NenhumCallsitePassaGameBenchRunningCruComoProprio()
    {
        string raiz = GuardasContencaoTests.RaizPublica();
        foreach (string arquivo in Directory.GetFiles(raiz, "MainWindow*.cs"))
        {
            string texto = File.ReadAllText(arquivo);
            Assert.DoesNotContain(
                "BenchGuardRules.Decide(_gameBenchRunning", texto);
        }
        string oc = File.ReadAllText(Path.Combine(raiz, "MainWindow.Oc.cs"));
        Assert.Contains("AnyBenchRunning || _netRunning", oc);
        string net = File.ReadAllText(Path.Combine(raiz, "MainWindow.Net.cs"));
        Assert.Contains("AnyBenchRunning || _ocRunning", net);
    }

    [Fact]
    public void Oc_CargaOrfaContinuaBloqueando()
    {
        Assert.False(BenchGuardRules.OcStillRunningAfterStop(true));
        Assert.True(BenchGuardRules.OcStillRunningAfterStop(false));
        string oc = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "MainWindow.Oc.cs"));
        Assert.Contains("_ocRunning = _ocLoadOrphan;", oc);
        Assert.Contains("if (_ocLoadOrphan)", oc);
    }

    [Fact]
    public void IsBlocked_SoComTesteRodando()
    {
        Assert.False(BenchGuardRules.IsBlocked(false, false));
        Assert.True(BenchGuardRules.IsBlocked(true, false));
        Assert.True(BenchGuardRules.IsBlocked(false, true));
        Assert.True(BenchGuardRules.IsBlocked(true, true));
    }
}
