using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// MF-BATERIA-ASYNC (frente 4 da fila do estudo de codigo de 2026-12-23;
/// auditoria N-2, checklist R-09): BatteryInfo.Read bloqueava a thread
/// chamadora com GetAwaiter().GetResult() sobre as 6 consultas WMI,
/// lia o resultado por .Result e resgatava o plano pelo
/// ExternalProcess.Run sincrono — e a pagina Energia abandonava a
/// leitura pelo prazo sem token nenhum, acumulando leituras em
/// provedor lento. Esta guarda proibe os tres padroes bloqueantes no
/// arquivo inteiro: a leitura assincrona com CancellationToken
/// (ReadAsync) e o unico caminho.
/// </summary>
public sealed class BatteryAsyncGuardTests
{
    private static string Fonte() => File.ReadAllText(
        Path.Combine(GuardasContencaoTests.RaizPublica(), "BatteryInfo.cs"));

    [Fact]
    public void BatteryInfo_SemGetAwaiterGetResult()
    {
        Assert.DoesNotContain("GetAwaiter().GetResult()", Fonte(),
            StringComparison.Ordinal);
    }

    [Fact]
    public void BatteryInfo_SemAcessoResult()
    {
        Assert.DoesNotContain(".Result", Fonte(), StringComparison.Ordinal);
    }

    [Fact]
    public void BatteryInfo_SemExternalProcessSincrono()
    {
        // RunAsync( nao contem o padrao "ExternalProcess.Run(".
        Assert.DoesNotContain("ExternalProcess.Run(", Fonte(),
            StringComparison.Ordinal);
    }

    [Fact]
    public void BatteryInfo_ExpoeReadAsyncComToken()
    {
        string fonte = Fonte();
        Assert.Contains("ReadAsync", fonte, StringComparison.Ordinal);
        Assert.Contains("CancellationToken", fonte, StringComparison.Ordinal);
    }
}
