using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// MF-DISKBENCH-CANCEL (AUD-N-7): o laço de espera do ParallelRead era
/// "sem cancelamento de propósito" — uma leitura pendurada no driver
/// prendia o Cancelar para sempre. Estas guardas fixam a fiação que os
/// testes comportamentais de DiskBenchCancelTests não enxergam: a espera
/// passa pelo WaitForWorkers com carência nomeada, o abandono preserva
/// o handle e o resultado do abandono vira cancelamento honesto.
/// </summary>
public sealed class DiskBenchCancelGuardTests
{
    private static string Ler(string arquivo) =>
        File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), arquivo));

    private static string Corpo(string fonte, string assinatura)
    {
        int i = fonte.IndexOf(assinatura, StringComparison.Ordinal);
        Assert.True(i >= 0, assinatura);
        int abre = fonte.IndexOf('{', i);
        int prof = 0;
        for (int j = abre; j < fonte.Length; j++)
        {
            if (fonte[j] == '{') prof++;
            else if (fonte[j] == '}' && --prof == 0) return fonte[abre..(j + 1)];
        }
        throw new InvalidOperationException(assinatura);
    }

    [Fact]
    public void Espera_ObservaOCancelamentoComCarenciaNomeada()
    {
        string fonte = Ler("DiskBench.cs");
        Assert.Contains("internal static readonly TimeSpan ParallelCancelGrace", fonte);
        string corpo = Corpo(fonte, "internal static ParallelWaitOutcome WaitForWorkers");
        Assert.Contains("ct.IsCancellationRequested", corpo);
        Assert.Contains("ParallelWaitOutcome.AbandonedAfterCancel", corpo);
        Assert.Contains("Task.WaitAll(tasks, 150", corpo);
    }

    [Fact]
    public void ParallelRead_UsaAEsperaComTetoENaoEsperaInfinita()
    {
        string fonte = Ler("DiskBench.cs");
        string corpo = Corpo(fonte, "private static unsafe double ParallelRead");
        Assert.Contains("WaitForWorkers(tasks, ct,", corpo);
        Assert.Contains("throw new OperationCanceledException(ct);", corpo);
        Assert.DoesNotContain("Task.WaitAll", corpo);
    }

    [Fact]
    public void Abandono_PreservaOHandleDasTarefas()
    {
        string fonte = Ler("DiskBench.cs");
        Assert.Contains("out bool abandoned", fonte);
        Assert.Contains("if (!parallelAbandoned) parallelHandle?.Dispose();", fonte);
        Assert.DoesNotContain("using var h = File.OpenHandle", fonte);
    }
}
