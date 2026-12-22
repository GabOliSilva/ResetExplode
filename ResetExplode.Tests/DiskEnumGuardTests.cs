using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// MF-DISCOS-ENUMERACAO (revisão do Codex, rodada 2, item 2 +
/// carona do item 15 — conferidos pelo Muse em 2026-12-22):
/// a enumeração de unidades do benchmark lia TotalFreeSpace de
/// TODA unidade (inclusive rede mapeada indisponível e CD) antes
/// de o filtro de tipo/prontidão rejeitar — leitura que pode
/// prender por tempo indeterminado — e rodava sincronamente na
/// thread da janela, na navegação para a página. E o progresso
/// dos benchmarks de disco/superfície era uma tupla local mutável
/// escrita pelo worker e lida pelo timer, que podia ler um par
/// rasgado (fase nova com fração velha). Estas guardas fixam:
/// filtro de tipo/prontidão antes de qualquer leitura de espaço,
/// enumeração fora da UI com descarte de resultado velho e
/// progresso como snapshot imutável publicado por referência.
/// </summary>
public sealed class DiskEnumGuardTests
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
    public void Drives_FiltraTipoEProntidaoAntesDeLerEspaco()
    {
        string corpo = Corpo(Ler("DiskBench.cs"),
            "public static List<(string Root, string Text)> Drives()");
        int filtro = corpo.IndexOf("DriveTypeEligible", StringComparison.Ordinal);
        int espaco = corpo.IndexOf("TotalFreeSpace", StringComparison.Ordinal);
        Assert.True(filtro >= 0, "Drives precisa filtrar por DriveTypeEligible");
        Assert.True(espaco > filtro,
            "TotalFreeSpace só pode ser lido depois do filtro de tipo/prontidão");
    }

    [Fact]
    public void InitDiskBench_EnumeraForaDaUiEDescartaResultadoVelho()
    {
        string discos = Ler("MainWindow.Disks.cs");
        Assert.Contains("private async Task InitDiskBenchAsync()", discos);
        Assert.Contains("await Task.Run(() => DiskBench.Drives())", discos);
        string corpo = Corpo(discos, "private async Task InitDiskBenchAsync()");
        Assert.Contains("_diskDriveEnumGeneration", corpo);
        Assert.Contains("generation != _diskDriveEnumGeneration", corpo);
        Assert.Contains("_closed", corpo);
    }

    [Fact]
    public void ProgressoDosBenchmarks_EhSnapshotImutavel()
    {
        string discos = Ler("MainWindow.Disks.cs");
        string superficie = Ler("MainWindow.DiskScan.cs");
        Assert.DoesNotContain("(string Phase, double Frac) progress", discos);
        Assert.DoesNotContain("(string Phase, double Frac) progress", superficie);
        Assert.Contains("new BenchProgress()", discos);
        Assert.Contains("new BenchProgress()", superficie);
        string progresso = Ler("BenchProgress.cs");
        Assert.Contains("record Snapshot", progresso);
        Assert.Contains("Volatile.Write", progresso);
        Assert.Contains("Volatile.Read", progresso);
    }
}
