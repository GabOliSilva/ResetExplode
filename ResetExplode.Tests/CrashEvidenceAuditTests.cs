using System.IO;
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
        // Paginação desconhecida não vira risco, mas também não é
        // prontidão pura: ressalva explícita.
        Assert.Equal(CrashEvidenceVerdict.ReadyWithCaveat,
            CrashEvidenceAudit.Classify(Snap(pageFile: null)));
        Assert.Contains("não está garantida",
            CrashEvidenceAudit.DescribeText(Snap(pageFile: null)));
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
        Assert.Contains("40.5 dias atrás", text);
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

    [Fact]
    public void Minidumps_ContagemIdadeETetoHonesto()
    {
        string folder = Path.Combine(Path.GetTempPath(),
            "reset-explode-minidump-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            DateTime now = new(2026, 12, 15, 12, 0, 0, DateTimeKind.Utc);
            (int? vazio, double? idadeVazia) =
                CrashEvidenceAudit.MinidumpsIn(folder, now, 10);
            Assert.Equal(0, vazio);
            Assert.Null(idadeVazia);
            for (int i = 1; i <= 3; i++)
            {
                string path = Path.Combine(folder, $"d{i}.dmp");
                File.WriteAllText(path, "x");
                File.SetLastWriteTimeUtc(path, now.AddDays(-i));
            }
            File.WriteAllText(Path.Combine(folder, "ignorado.txt"), "x");
            (int? count, double? age) =
                CrashEvidenceAudit.MinidumpsIn(folder, now, 10);
            Assert.Equal(3, count);
            Assert.Equal(1.0, age!.Value, precision: 6);
            // Acima do teto: desconhecido, nunca total parcial.
            (int? acima, double? idadeAcima) =
                CrashEvidenceAudit.MinidumpsIn(folder, now, 2);
            Assert.Null(acima);
            Assert.Null(idadeAcima);
        }
        finally { Directory.Delete(folder, recursive: true); }
    }
}
