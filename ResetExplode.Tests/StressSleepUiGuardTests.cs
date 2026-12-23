using System.Diagnostics;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// MF-STRESS-SLEEP-UI (estudo de código de 2026-12-23, AUD-N-8 +
/// carona AUD-N-9): (1) o rollback de uma partida que falhou sondava
/// as threads com Thread.Sleep de até 500 ms NA thread de quem chamou
/// Start — a da janela, no handler; a sondagem passa a rodar em tarefa
/// de fundo e o chamador só cancela e relança. (2) O watchdog do
/// stress invocava o callback de aborto DENTRO de lock (_gate): hoje
/// o aborto só sinaliza (barato), mas qualquer aborto futuro que
/// bloqueie travaria armar/desarmar/heartbeat junto; a invocação
/// passa a acontecer fora da trava, com a gravação do disparo
/// revalidada pela geração.
/// </summary>
public sealed class StressSleepUiGuardTests
{
    private static string Fonte(string arquivo) =>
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
    public void Rollback_NaoDormeNaThreadChamadora()
    {
        string corpo = Corpo(Fonte("StressTester.cs"),
            "private void RollbackFailedStart()");
        Assert.Contains("Cancel()", corpo);
        Assert.Contains("Task.Run", corpo);
        Assert.DoesNotContain("Thread.Sleep", corpo);
    }

    [Fact]
    public void Rollback_SondagemComTetoMoraNaTarefaDeFundo()
    {
        string corpo = Corpo(Fonte("StressTester.cs"),
            "private void FinishRollbackFailedStart()");
        Assert.Contains("Thread.Sleep(10)", corpo);
        Assert.Contains("IsAlive", corpo);
        Assert.Contains("Stopwatch", corpo);
        Assert.Contains("_threads.Clear()", corpo);
        Assert.Contains("_cts = null", corpo);
    }

    [Fact]
    public async Task Watchdog_AbortoBloqueadoNaoTravaArmarNemDesarmar()
    {
        using var watchdog = new StressWatchdog();
        using var abortEntrou = new ManualResetEventSlim();
        using var liberarAbort = new ManualResetEventSlim();
        watchdog.Arm(() =>
        {
            abortEntrou.Set();
            liberarAbort.Wait(TimeSpan.FromSeconds(30));
        });
        Task disparo = Task.Run(() =>
            watchdog.Check(Stopwatch.GetTimestamp() + (long)(11 * Stopwatch.Frequency)));
        try
        {
            Assert.True(abortEntrou.Wait(TimeSpan.FromSeconds(10)),
                "o disparo não chegou ao aborto");
            // Com o aborto bloqueado FORA da trava, desarmar responde
            // na hora; dentro da trava, ficaria preso até o aborto voltar.
            Task desarmar = Task.Run(() => watchdog.Disarm());
            Assert.True(
                await Task.WhenAny(desarmar, Task.Delay(TimeSpan.FromSeconds(2))) == desarmar,
                "Disarm travou atrás do aborto em andamento.");
        }
        finally
        {
            liberarAbort.Set();
            await disparo.WaitAsync(TimeSpan.FromSeconds(10));
        }
        // O desarme durante o disparo invalida a gravação na sessão.
        Assert.False(watchdog.Fired);
        Assert.Null(watchdog.TakePendingReason());
    }

    [Fact]
    public async Task Watchdog_DisparoConcorrenteInvocaAbortoUmaUnicaVez()
    {
        using var watchdog = new StressWatchdog();
        using var abortEntrou = new ManualResetEventSlim();
        using var liberarAbort = new ManualResetEventSlim();
        int aborts = 0;
        watchdog.Arm(() =>
        {
            Interlocked.Increment(ref aborts);
            abortEntrou.Set();
            liberarAbort.Wait(TimeSpan.FromSeconds(30));
        });
        long depois = Stopwatch.GetTimestamp() + (long)(11 * Stopwatch.Frequency);
        Task primeiro = Task.Run(() => watchdog.Check(depois));
        try
        {
            Assert.True(abortEntrou.Wait(TimeSpan.FromSeconds(10)));
            // Segunda verificação concorrente não pode invocar o
            // aborto de novo enquanto o primeiro disparo está em voo.
            watchdog.Check(depois);
            Assert.Equal(1, Volatile.Read(ref aborts));
        }
        finally
        {
            liberarAbort.Set();
            await primeiro.WaitAsync(TimeSpan.FromSeconds(10));
        }
        Assert.Equal(1, Volatile.Read(ref aborts));
        Assert.True(watchdog.Fired);
    }
}
