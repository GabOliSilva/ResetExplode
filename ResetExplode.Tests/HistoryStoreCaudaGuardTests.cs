using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// MF-HISTORYSTORE-CAUDA (cauda nomeada pela MF-LIGHTBACKENDS-OBSERVACAO
/// e pelo achado N-5 da auditoria de codigo de 2026-12-23): o laco de
/// drenagem da fila do HistoryStore (DrainQueuedSaves) so capturava
/// IOException, UnauthorizedAccessException e JsonException. SaveLocked
/// tambem pode falhar fora dessa lista (serializacao, File.Replace,
/// criacao da pasta): a excecao escapava do Task.Run solto, a tarefa
/// morria defeituosa sem registro e _saveRunning ficava true para
/// sempre — nenhum evento seguinte voltava a gravar. A correcao e o
/// catch amplo no laco, com o mesmo rollback e o mesmo registro: a
/// falha segue contida, nunca lanca para quem registrou, e a fila
/// volta a viver para o proximo evento.
/// </summary>
public sealed class HistoryStoreCaudaGuardTests
{
    private static string CorpoDoLaco()
    {
        string fonte = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "HistoryStore.cs"))
            .Replace("\r\n", "\n");
        int inicio = fonte.IndexOf("private void DrainQueuedSaves()",
            StringComparison.Ordinal);
        Assert.True(inicio >= 0, "DrainQueuedSaves nao encontrado");
        int fim = fonte.IndexOf("internal Task FlushQueuedSavesAsync()",
            inicio, StringComparison.Ordinal);
        Assert.True(fim > inicio, "fim do laco nao encontrado");
        return fonte[inicio..fim];
    }

    [Fact]
    public void LacoCapturaQualquerExcecaoSemFiltroDeTipos()
    {
        string corpo = CorpoDoLaco();
        Assert.Contains("catch (Exception ex)\n", corpo);
        Assert.DoesNotContain("when (ex is", corpo);
    }

    [Fact]
    public void FalhaNoLacoDesfazAteOUltimoEstadoGravadoERegistra()
    {
        string corpo = CorpoDoLaco();
        Assert.Contains("_events = _persistedEvents.ToList();", corpo);
        Assert.Contains("_saveDirty = false;", corpo);
        Assert.Contains("AppLog.Warn(\"historico\"", corpo);
    }
}
