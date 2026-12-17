using Xunit;

namespace ResetExplode.Tests;

/// <summary>Auditoria de energia: ausente é desconhecido, nunca zero.</summary>
public sealed class PowerAuditTests
{
    private static PowerAuditSnapshot Snapshot(
        string? scheme = "381b4222-f694-41f0-9685-ff5bb260df2e",
        bool? fastStartup = true,
        long? sleepAc = 0,
        long? wakeTimers = 2,
        long? cpuMax = 100) => new(
        scheme, fastStartup, HibernateEnabled: true,
        sleepAc, SleepTimeoutDcSeconds: 900,
        HibernateTimeoutAcSeconds: null,
        DisplayTimeoutAcSeconds: 600,
        wakeTimers, UsbSelectiveSuspendAc: 1, PcieAspmAc: 2,
        CpuMinPercentAc: 5, cpuMax);

    [Fact]
    public void Descreve_FotoCompleta()
    {
        string text = PowerAudit.DescribeText(Snapshot());
        Assert.Contains("Plano de energia ativo: Equilibrado", text);
        Assert.Contains("Inicialização Rápida: ligado", text);
        Assert.Contains("Suspender após (tomada): nunca; (bateria): 15 min", text);
        Assert.Contains("Hibernar após (tomada): não identificado", text);
        Assert.Contains("Timers de despertar (tomada): só os importantes", text);
        Assert.Contains("Suspensão seletiva USB (tomada): ligada", text);
        Assert.Contains("ASPM (tomada): economia máxima", text);
        Assert.Contains("mínimo 5%, máximo 100%", text);
        Assert.Contains("somente leitura", text);
    }

    [Fact]
    public void Descreve_TudoDesconhecidoNaoViraZero()
    {
        var empty = new PowerAuditSnapshot(
            null, null, null, null, null, null, null, null, null, null,
            null, null);
        string text = PowerAudit.DescribeText(empty);
        Assert.Contains("Plano de energia ativo: não identificado", text);
        Assert.DoesNotContain("nunca", text);
        Assert.DoesNotContain("0%", text);
    }

    [Fact]
    public void PlanoETimeout_ForaDoFormato()
    {
        Assert.Equal("Alto desempenho",
            PowerAudit.SchemeName("8C5E7FDA-E8BF-4A96-9A85-A6E23A8C635C"));
        Assert.Contains("personalizado",
            PowerAudit.SchemeName("11111111-2222-3333-4444-555555555555"));
        Assert.Equal("2 h", PowerAudit.TimeoutText(7200));
        Assert.Equal("nunca", PowerAudit.TimeoutText(0));
        // Índice fora da lista conhecida não vira rótulo inventado.
        string text = PowerAudit.DescribeText(Snapshot(wakeTimers: 9));
        Assert.Contains("Timers de despertar (tomada): não identificado", text);
    }
}

public sealed class PowerAuditGuidTests
{
    [Fact]
    public void PlanoPersonalizado_NaoExpoeGuidNoTextoExportavel()
    {
        const string guid = "11111111-2222-3333-4444-555555555555";
        Assert.Equal("personalizado", PowerAudit.SchemeName(guid));
        var snapshot = new PowerAuditSnapshot(
            guid, true, true, 0, 900, null, 600, 2, 1, 2, 5, 100);
        Assert.DoesNotContain(guid, PowerAudit.DescribeText(snapshot));
    }
}
