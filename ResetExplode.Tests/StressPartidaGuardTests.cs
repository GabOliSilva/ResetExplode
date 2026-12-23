using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// MF-STRESS-PARTIDA (revisão do Codex, rodada 2, itens 1+3 —
/// conferidos pelo Muse em 2026-12-22): iniciar o stress com RAM
/// chamava FreePhysicalMemory() (consulta WMI síncrona, teto de
/// 10 s) NA thread da janela, e uma falha no meio da partida
/// (ex.: Thread.Start lançando) deixava _cts pendurado com
/// Running preso em verdadeiro e a tela dizendo "parado".
/// Estas guardas fixam: o dimensionamento da RAM mora dentro do
/// worker de RAM (fora da thread chamadora, via provedor
/// injetável) e a partida tem rollback próprio que cancela na hora,
/// relança a exceção para o chamador e conclui a espera com teto e a
/// limpeza do estado em tarefa de fundo (MF-STRESS-SLEEP-UI).
/// </summary>
public sealed class StressPartidaGuardTests
{
    private static string Fonte() =>
        File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "StressTester.cs"));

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
    public void Start_NaoDimensionaRamNaThreadChamadora()
    {
        string corpo = Corpo(Fonte(), "public void Start(bool cpu, bool ram");
        Assert.DoesNotContain("FreePhysicalMemory", corpo);
        Assert.DoesNotContain("RamBytes(", corpo);
    }

    [Fact]
    public void RamWorker_DimensionaDentroDoWorkerComProvedor()
    {
        string corpo = Corpo(Fonte(), "private void RamWorker");
        Assert.Contains("_freeMemoryProvider", corpo);
        Assert.Contains("RamBytes(", corpo);
        Assert.Contains("MemoryRequestedBytes = totalBytes", corpo);
    }

    [Fact]
    public void Start_FalhaNoMeioDaPartidaFazRollbackERelanca()
    {
        string corpo = Corpo(Fonte(), "public void Start(bool cpu, bool ram");
        Assert.Contains("catch", corpo);
        Assert.Contains("RollbackFailedStart();", corpo);
        Assert.Contains("throw;", corpo);
    }

    [Fact]
    public void Rollback_CancelaEsperaComTetoELimpaOEstado()
    {
        // MF-STRESS-SLEEP-UI: o rollback cancela na thread chamadora e
        // agenda o restante em tarefa de fundo; a sondagem com teto e
        // a limpeza do estado moram em FinishRollbackFailedStart.
        string corpo = Corpo(Fonte(), "private void RollbackFailedStart()");
        Assert.Contains("Cancel()", corpo);
        Assert.Contains("Task.Run", corpo);
        string fim = Corpo(Fonte(), "private void FinishRollbackFailedStart()");
        // Espera sondada por IsAlive com teto de Stopwatch, nunca
        // Join: a guarda da casa (QualityGuardTests) proíbe ".Join("
        // no StressTester e Join em thread não iniciada lançaria
        // ThreadStateException sobre a falha original.
        Assert.Contains("IsAlive", fim);
        Assert.Contains("Stopwatch", fim);
        Assert.DoesNotContain(".Join(", Fonte());
        Assert.Contains("_threads.Clear()", fim);
        Assert.Contains("_cts = null", fim);
    }
}
