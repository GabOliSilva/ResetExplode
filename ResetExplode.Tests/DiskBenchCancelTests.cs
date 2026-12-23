using System.Diagnostics;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// MF-DISKBENCH-CANCEL: a espera pelas leituras paralelas do benchmark de
/// disco observa o cancelamento com teto de retorno, mesmo com uma leitura
/// pendurada que nunca volta (o caso do driver travado).
/// </summary>
public sealed class DiskBenchCancelTests
{
    [Fact]
    public void Espera_TarefasRapidas_Completa()
    {
        var tasks = new[] { Task.CompletedTask, Task.Run(() => { }) };
        var outcome = DiskBench.WaitForWorkers(tasks, () => { }, TimeSpan.FromSeconds(2), CancellationToken.None);
        Assert.Equal(DiskBench.ParallelWaitOutcome.Completed, outcome);
    }

    [Fact]
    public void Espera_LeituraPendurada_Cancelar_RetornaDentroDoTeto()
    {
        // Leitura falsa que nunca volta: a tarefa so termina se o portao abrir.
        using var gate = new ManualResetEventSlim(false);
        var hung = Task.Run(() => gate.Wait());
        try
        {
            using var cts = new CancellationTokenSource();
            cts.Cancel();
            var sw = Stopwatch.StartNew();
            var outcome = DiskBench.WaitForWorkers(new[] { hung }, () => { }, TimeSpan.FromMilliseconds(300), cts.Token);
            sw.Stop();
            Assert.Equal(DiskBench.ParallelWaitOutcome.AbandonedAfterCancel, outcome);
            // Teto: carencia (0,3 s) + folga generosa de escalonamento.
            Assert.True(sw.Elapsed < TimeSpan.FromSeconds(5), $"espera levou {sw.Elapsed}");
        }
        finally
        {
            gate.Set(); // solta a tarefa falsa para nao vazar a thread do teste
        }
    }

    [Fact]
    public void Espera_CancelarMasTarefaTerminaNaCarencia_Completa()
    {
        using var cts = new CancellationTokenSource();
        var slow = Task.Run(() =>
        {
            Thread.Sleep(250);
            cts.Cancel();
            Thread.Sleep(100);
        });
        var outcome = DiskBench.WaitForWorkers(new[] { slow }, () => { }, TimeSpan.FromSeconds(2), cts.Token);
        Assert.Equal(DiskBench.ParallelWaitOutcome.Completed, outcome);
    }

    [Fact]
    public void Espera_SemCancelamento_TickChamadoEnquantoEspera()
    {
        int ticks = 0;
        var slow = Task.Run(() => Thread.Sleep(400));
        var outcome = DiskBench.WaitForWorkers(new[] { slow },
            () => Interlocked.Increment(ref ticks), TimeSpan.FromSeconds(2), CancellationToken.None);
        Assert.Equal(DiskBench.ParallelWaitOutcome.Completed, outcome);
        Assert.True(ticks >= 1, "o tick de progresso precisa rodar durante a espera");
    }
}
