using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// MF-HISTORICO-FILA (C3 da revisão do Codex, 2026-12-22): registrar
/// histórico pela tela gravava o disco na thread da interface
/// (Flush(flushToDisk: true) + File.Replace síncronos no Append
/// chamado por RecordSafe). Estas guardas fixam a fiação que os
/// testes comportamentais de HistoryQueueTests não enxergam: a
/// fachada enfileira (não grava direto) e o fechamento drena a fila
/// no Closing, fora da thread da janela, com teto — nunca no Closed.
/// </summary>
public sealed class HistoryQueueGuardTests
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
    public void RecordSafe_EnfileiraEmVezDeGravarNaThreadDeQuemChama()
    {
        string fonte = Ler("HistoryStore.cs");
        string corpo = Corpo(fonte, "public static void RecordSafe(");
        Assert.Contains("AppendQueued(", corpo);
        Assert.DoesNotContain(".Append(", corpo);
    }

    [Fact]
    public void ClosingUnico_DrenaAHistoricoForaDaUiComTeto()
    {
        // Um coordenador só de fechamento (o do diário, MF-FECHAMENTO):
        // dois handlers chamando Close() disputariam o fechamento.
        string history = Ler("MainWindow.History.cs");
        string corpo = Corpo(history, "OnJournalClosing(object sender");
        Assert.Contains("History.FlushQueuedSavesAsync()", corpo);
        Assert.Contains("filaHistorico.IsCompleted", corpo);
        Assert.Contains("Task.WhenAny(filaHistorico", corpo);
        Assert.Contains("TimeSpan.FromSeconds(2)", corpo);
        Assert.Contains("Fila de gravação do histórico não drenou", corpo);
    }

    [Fact]
    public void FilaDoHistorico_NaoEsperaNaThreadDeQuemRegistra()
    {
        string fonte = Ler("HistoryStore.cs");
        string corpo = Corpo(fonte, "public HistoryEvent AppendQueued(");
        // MF-HISTORICO-GRAVACAO-CUSTO: a cadeia de ContinueWith (um elo
        // por evento, para sempre) virou um laco de drenagem unico
        // arrancado por Task.Run — a intencao desta guarda segue a
        // mesma: enfileirar sem gravar nem esperar nesta thread.
        Assert.Contains("Task.Run(DrainQueuedSaves)", corpo);
        Assert.DoesNotContain("SaveLocked", corpo);
        Assert.DoesNotContain(".Wait(", corpo);
    }
}
