using Xunit;

namespace ResetExplode.Tests;

/// <summary>Prontidão de evidência de tela azul (módulo puro).</summary>
public sealed class CrashEvidenceAuditTests
{
    private static CrashEvidenceSnapshot Snap(
        long? dumpType = 3, bool? autoReboot = false, bool? pageFile = true) =>
        new(dumpType, autoReboot, true, true, pageFile, 2, 40.5);

    [Fact]
    public void Classify_Matriz()
    {
        Assert.Equal(CrashEvidenceVerdict.Unknown,
            CrashEvidenceAudit.Classify(Snap(dumpType: null)));
        Assert.Equal(CrashEvidenceVerdict.Unknown,
            CrashEvidenceAudit.Classify(Snap(dumpType: 99)));
        Assert.Equal(CrashEvidenceVerdict.Disabled,
            CrashEvidenceAudit.Classify(Snap(dumpType: 0)));
        Assert.Equal(CrashEvidenceVerdict.AtRiskNoPageFile,
            CrashEvidenceAudit.Classify(Snap(pageFile: false)));
        Assert.Equal(CrashEvidenceVerdict.ReadyWithCaveat,
            CrashEvidenceAudit.Classify(Snap(autoReboot: true)));
        Assert.Equal(CrashEvidenceVerdict.Ready,
            CrashEvidenceAudit.Classify(Snap()));
        // Paginação desconhecida não vira risco nem bloqueia o pronto.
        Assert.Equal(CrashEvidenceVerdict.Ready,
            CrashEvidenceAudit.Classify(Snap(pageFile: null)));
        foreach (long type in new long[] { 1, 2, 3, 7 })
            Assert.Equal(CrashEvidenceVerdict.Ready,
                CrashEvidenceAudit.Classify(Snap(dumpType: type)));
    }

    [Fact]
    public void Describe_SemCaminhoNemCausa()
    {
        string text = CrashEvidenceAudit.DescribeText(Snap());
        Assert.Contains("pequeno (minidespejo)", text);
        Assert.Contains("Minidespejos guardados: 2", text);
        Assert.Contains("40.5 dia(s) atrás", text);
        Assert.Contains("deve gravar evidência", text);
        Assert.DoesNotContain(":\\", text);
        Assert.DoesNotContain("Minidump\\", text);

        string off = CrashEvidenceAudit.DescribeText(Snap(dumpType: 0));
        Assert.Contains("não haverá despejo", off);
        string unknown = CrashEvidenceAudit.DescribeText(
            new CrashEvidenceSnapshot(null, null, null, null, null, null, null));
        Assert.Contains("não identificado", unknown);
        Assert.Contains("nenhuma conclusão", unknown);
    }
}
