using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// MF-QUARENTENA-FONTE [estudo de código §2, frente 13; CHK R-13]:
/// fonte de sensores que falha seguidamente entra em quarentena com
/// o motivo e para de ser tentada; sucesso antes do limiar a recupera;
/// reabilitação só por tentativa explícita ou reinício da coleta.
/// Comportamento puro com fonte falsa + guardas da fiação no
/// SensorMonitor (o consumidor desta fatia).
/// </summary>
public sealed class SourceQuarantineTests
{
    [Fact]
    public void FalhasAbaixoDoLimiar_NaoQuarentenam()
    {
        var q = new SourceQuarantine(threshold: 3);
        Assert.False(q.RecordFailure("CPU", "InvalidOperationException"));
        Assert.False(q.RecordFailure("CPU", "InvalidOperationException"));
        Assert.False(q.IsQuarantined("CPU"));
        Assert.Equal(2, q.ConsecutiveFailures("CPU"));
        Assert.Null(q.QuarantineReason("CPU"));
    }

    [Fact]
    public void FalhaNoLimiar_QuarentenaComMotivo_ETransicaoSoUmaVez()
    {
        var q = new SourceQuarantine(threshold: 3);
        q.RecordFailure("GPU", "NullReferenceException");
        q.RecordFailure("GPU", "NullReferenceException");
        Assert.True(q.RecordFailure("GPU", "NullReferenceException"));
        Assert.True(q.IsQuarantined("GPU"));
        Assert.Equal("NullReferenceException", q.QuarantineReason("GPU"));
        // Ja em quarentena: falha nova nao e transicao nem troca o motivo.
        Assert.False(q.RecordFailure("GPU", "OutraFalha"));
        Assert.Equal("NullReferenceException", q.QuarantineReason("GPU"));
    }

    [Fact]
    public void SucessoAntesDoLimiar_ZeraAContagem()
    {
        var q = new SourceQuarantine(threshold: 3);
        q.RecordFailure("Rede", "TimeoutException");
        q.RecordFailure("Rede", "TimeoutException");
        q.RecordSuccess("Rede");
        Assert.Equal(0, q.ConsecutiveFailures("Rede"));
        // Precisa de um ciclo inteiro novo de falhas para quarentenar.
        Assert.False(q.RecordFailure("Rede", "TimeoutException"));
        Assert.False(q.RecordFailure("Rede", "TimeoutException"));
        Assert.False(q.IsQuarantined("Rede"));
        Assert.True(q.RecordFailure("Rede", "TimeoutException"));
        Assert.True(q.IsQuarantined("Rede"));
    }

    [Fact]
    public void FontesSaoIndependentes()
    {
        var q = new SourceQuarantine(threshold: 2);
        q.RecordFailure("CPU", "FalhaA");
        Assert.True(q.RecordFailure("CPU", "FalhaA"));
        Assert.True(q.IsQuarantined("CPU"));
        Assert.False(q.IsQuarantined("GPU"));
        Assert.Equal(0, q.ConsecutiveFailures("GPU"));
    }

    [Fact]
    public void Reabilitacao_SoPorTentativaExplicitaOuReinicio()
    {
        var q = new SourceQuarantine(threshold: 1);
        Assert.True(q.RecordFailure("Disco", "IOException"));
        Assert.True(q.IsQuarantined("Disco"));
        // Sucesso nao reabilita: fonte em quarentena nem e tentada.
        q.RecordSuccess("Disco");
        Assert.True(q.IsQuarantined("Disco"));
        // Tentativa explicita reabilita e zera.
        Assert.True(q.Retry("Disco"));
        Assert.False(q.IsQuarantined("Disco"));
        Assert.False(q.Retry("Disco"));
        // Reinicio da coleta reabilita todas.
        Assert.True(q.RecordFailure("Disco", "IOException"));
        q.RetryAll();
        Assert.False(q.IsQuarantined("Disco"));
        Assert.Empty(q.QuarantineReport());
    }

    [Fact]
    public void Relatorio_ListaFonteEMotivoOrdenado()
    {
        var q = new SourceQuarantine(threshold: 1);
        q.RecordFailure("Zulu", "FalhaZ");
        q.RecordFailure("Alfa", "FalhaA");
        Assert.Equal(new[] { "Alfa (FalhaA)", "Zulu (FalhaZ)" }, q.QuarantineReport());
    }

    [Fact]
    public void Bordas_LimiarMinimoEMotivoAusenteEFonteVazia()
    {
        var q = new SourceQuarantine(threshold: 0);
        Assert.Equal(1, q.Threshold);
        Assert.True(q.RecordFailure("CPU", null));
        Assert.Equal("FalhaSemCodigo", q.QuarantineReason("CPU"));
        Assert.False(q.RecordFailure(null, "X"));
        Assert.False(q.RecordFailure("  ", "X"));
        Assert.False(q.IsQuarantined(null));
        Assert.Equal(0, q.ConsecutiveFailures(null));
        Assert.Null(q.QuarantineReason("Desconhecida"));
    }

    // ---- guardas da fiacao no SensorMonitor ----

    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static string Fonte(string rel) =>
        File.ReadAllText(Path.Combine(Raiz, rel)).Replace("\r\n", "\n");

    [Fact]
    public void SensorMonitor_ConsultaAQuarentenaAntesDeColetar()
    {
        string fonte = Fonte("SensorMonitor.cs");
        Assert.Contains("_quarantine.IsQuarantined(hw.Name)", fonte, StringComparison.Ordinal);
        Assert.Contains("_quarantine.RecordSuccess(hw.Name)", fonte, StringComparison.Ordinal);
        Assert.Contains("_quarantine.RecordFailure(hw.Name, ex.GetType().Name)", fonte, StringComparison.Ordinal);
    }

    [Fact]
    public void SensorMonitor_ReinicioDaColetaReabilitaFontes()
    {
        string fonte = Fonte("SensorMonitor.cs");
        Assert.Contains("_quarantine.RetryAll()", fonte, StringComparison.Ordinal);
        Assert.Contains("RetryQuarantinedSources", fonte, StringComparison.Ordinal);
        Assert.Contains("QuarantinedSources", fonte, StringComparison.Ordinal);
    }
}
