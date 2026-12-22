using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// MF-SENSOR-CLOSE (diagnóstico cruzado Codex × Antigravity,
/// 2026-12-22): a coleta de sensores roda em segundo plano
/// (RefreshAsync → Task.Run → CollectBatch) iterando o hardware do
/// LibreHardwareMonitor, enquanto Dispose fecha o Computer sob o
/// _gate. Sem o mesmo cadeado na coleta, Close() concorria com um
/// Update() em voo ao fechar a janela. Estas guardas fixam: coleta
/// sob o _gate, coleta pós-Dispose devolvendo lote vazio e Dispose
/// fechando sob o _gate.
/// </summary>
public sealed class SensorCloseGuardTests
{
    private static string Codigo() =>
        File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "SensorMonitor.cs"));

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
    public void CollectBatch_RodaSobOMesmoGateDoDispose()
    {
        string corpo = Corpo(Codigo(), "private SensorBatch CollectBatch");
        Assert.Contains("lock (_gate)", corpo);
        int cadeado = corpo.IndexOf("lock (_gate)", StringComparison.Ordinal);
        int laco = corpo.IndexOf("foreach (var hw in _computer.Hardware)",
            StringComparison.Ordinal);
        Assert.True(laco > cadeado,
            "a iteração do hardware precisa estar dentro do lock (_gate)");
    }

    [Fact]
    public void CollectBatch_AposDispose_DevolveLoteVazioSemTocarHardware()
    {
        string corpo = Corpo(Codigo(), "private SensorBatch CollectBatch");
        int descarte = corpo.IndexOf("if (_disposed)", StringComparison.Ordinal);
        int laco = corpo.IndexOf("foreach (var hw in _computer.Hardware)",
            StringComparison.Ordinal);
        Assert.True(descarte >= 0 && descarte < laco,
            "a checagem de _disposed precisa vir antes da iteração");
        Assert.Contains("Array.Empty<SensorReading>()", corpo);
    }

    [Fact]
    public void Dispose_FechaOComputerSobOGate()
    {
        string corpo = Corpo(Codigo(), "public void Dispose()");
        Assert.Contains("lock (_gate)", corpo);
        Assert.Contains("_computer.Close()", corpo);
    }
}
