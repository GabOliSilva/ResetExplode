using Xunit;
using System.Reflection;

namespace ResetExplode.Tests;

// MF-STRESS-RESIDUO: testes portados da segunda opiniao do Codex sobre
// 6fe7b44 (stress-revisao-6fe7b44.patch), conferidos pelo Muse contra
// a main. Tres residuos da MF-STRESS-PARTIDA: (1) cancelar durante o
// dimensionamento WMI publicava RamAllocationFailed sem falha de
// alocacao; (2) o catch de StartStress na janela nao encaminhava a
// limpeza (sem parada pendente) e desarmava o watchdog com Running
// ainda verdadeiro; (3) RollbackFailedStart sondava com Sleep ate 3 s
// na thread do chamador (a janela).
public sealed class StressRevisaoPartidaTests
{
    [Fact]
    public async Task RollbackComWorkerBloqueado_NaoDeveBloquearChamador()
    {
        // Não há costura para o corpo de um worker de CPU. Monta-se o estado
        // parcial para testar o rollback real sem executar carga de stress.
        using var liberar = new ManualResetEventSlim();
        using var tester = new StressTester();
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var tipo = typeof(StressTester);
        var cts = new CancellationTokenSource();
        tipo.GetField("_cts", flags)!.SetValue(tester, cts);
        var threads = (List<Thread>)tipo.GetField("_threads", flags)!.GetValue(tester)!;
        var worker = new Thread(() => liberar.Wait()) { IsBackground = true };
        threads.Add(worker);
        worker.Start();
        Task rollback = Task.Run(() => tipo.GetMethod("RollbackFailedStart", flags)!.Invoke(tester, null));
        bool retornou;
        try
        {
            Assert.True(SpinWait.SpinUntil(() => cts.IsCancellationRequested, TimeSpan.FromSeconds(10)));
            retornou = await Task.WhenAny(rollback, Task.Delay(1000)) == rollback;
        }
        finally
        {
            liberar.Set();
            await rollback.WaitAsync(TimeSpan.FromSeconds(10));
            worker.Join(TimeSpan.FromSeconds(10));
        }
        Assert.True(retornou, "O rollback bloqueou o chamador enquanto o worker não encerrava.");
    }

    [Fact]
    public void CancelarDuranteDimensionamento_NaoDeveSinalizarFalhaDeAlocacao()
    {
        using var entrou = new ManualResetEventSlim();
        using var liberar = new ManualResetEventSlim();
        using var tester = new StressTester(() =>
        {
            entrou.Set();
            liberar.Wait();
            return 1L << 30;
        }, null);
        try
        {
            tester.Start(cpu: false, ram: true);
            Assert.True(entrou.Wait(TimeSpan.FromSeconds(10)));
            Assert.False(tester.Stop()); // O provedor ainda está bloqueado.
            liberar.Set();
            Assert.True(SpinWait.SpinUntil(() => tester.RamAllocationDone, TimeSpan.FromSeconds(10)));
            Assert.Equal(0, tester.MemoryAllocatedBytes);
            Assert.False(tester.RamAllocationFailed); // Cancelamento não é falta de memória.
        }
        finally
        {
            liberar.Set();
            SpinWait.SpinUntil(() => tester.Stop(), TimeSpan.FromSeconds(10));
        }
    }

    [Fact]
    public void FalhaNaPartidaDaJanela_DeveEncaminharLimpezaDasCargas()
    {
        // StartStress é privado e acoplado a controles WPF e à GPU.
        // Sem costura de janela, esta guarda fixa o encaminhamento da limpeza.
        string fonte = File.ReadAllText(Path.Combine(GuardasContencaoTests.RaizPublica(), "MainWindow.xaml.cs"));
        int inicio = fonte.IndexOf("private void StartStress()", StringComparison.Ordinal);
        Assert.True(inicio >= 0);
        int captura = fonte.IndexOf("catch (Exception ex)", inicio, StringComparison.Ordinal);
        int fim = fonte.IndexOf("SetStressControls(running: true)", captura, StringComparison.Ordinal);
        Assert.True(captura > inicio && fim > captura);
        string tratamento = fonte[captura..fim];
        Assert.True(tratamento.Contains("StopStress(", StringComparison.Ordinal) ||
                    tratamento.Contains("_stressStopPendingReason =", StringComparison.Ordinal),
            "A falha deve encaminhar a parada e a limpeza, inclusive quando a GPU falha após CPU/RAM.");
    }
}
