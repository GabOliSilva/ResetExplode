using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// MF-SNAPSHOT-IMUTAVEL — guardas de fiação (o comportamento do
/// snapshot em si é provado em SensorSnapshotTests): os leitores de
/// fundo recebem a fotografia, não linhas vivas; a continuação de
/// energia reverifica o fechamento (C10); o stream do logo é
/// descartado (C11); e exportar o relatório reverifica o fechamento
/// depois da gravação (item 14 da rodada 2).
/// </summary>
public sealed class SensorSnapshotGuardTests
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
    public void LeitoresDeFundo_RecebemSnapshotNaoLinhasVivas()
    {
        Assert.Contains("IEnumerable<SensorSnapshot>",
            Ler("DiskHealth.cs"));
        Assert.Contains("IEnumerable<SensorSnapshot>",
            Ler("BatteryInfo.cs"));
        Assert.DoesNotContain("IEnumerable<SensorRow>",
            Ler("DiskHealth.cs"));
        Assert.DoesNotContain("IEnumerable<SensorRow>",
            Ler("BatteryInfo.cs"));
    }

    [Fact]
    public void Chamadores_FotografamNaThreadDaTela()
    {
        string disks = Ler("MainWindow.Disks.cs");
        Assert.Contains("SensorSnapshot.SnapshotOf(_monitor.Rows)", disks);
        Assert.DoesNotContain("_monitor.Rows.ToList()", disks);
        string net = Ler("MainWindow.Net.cs");
        Assert.Contains("SensorSnapshot.SnapshotOf(_monitor.Rows)", net);
        Assert.DoesNotContain("_monitor.Rows.ToList()", net);
    }

    [Fact]
    public void Energia_ReverificaFechamentoNasContinuacoes()
    {
        string net = Ler("MainWindow.Net.cs");
        string corpo = Corpo(net, "RefreshEnergyAsync");
        int leitura = corpo.IndexOf("await readTask", StringComparison.Ordinal);
        int guarda = corpo.IndexOf("if (_closed) return;", leitura, StringComparison.Ordinal);
        Assert.True(leitura >= 0 && guarda > leitura,
            "depois do await da leitura, a continuação precisa reverificar _closed");
        Assert.True(corpo.IndexOf("if (_closed) return;",
            StringComparison.Ordinal) < leitura,
            "o ramo de prazo também reverifica _closed antes de escrever na tela");
    }

    [Fact]
    public void Relatorio_ReverificaFechamentoDepoisDeGravar()
    {
        string disks = Ler("MainWindow.Disks.cs");
        string corpo = Corpo(disks, "ExportMainReportAsync");
        int grava = corpo.IndexOf("AtomicFile.WriteText", StringComparison.Ordinal);
        int guarda = corpo.IndexOf("if (_closed) return null;", grava, StringComparison.Ordinal);
        Assert.True(grava >= 0 && guarda > grava,
            "depois do await da gravação, histórico/tela/abertura exigem _closed reverificado");
    }

    [Fact]
    public void Logo_DescartaOStreamDeOrigem()
    {
        string disks = Ler("MainWindow.Disks.cs");
        string corpo = Corpo(disks, "LoadLogoBase64()");
        Assert.Contains("using var origin = info?.Stream;", corpo);
        Assert.DoesNotContain("info.Stream.CopyTo", corpo);
    }
}
