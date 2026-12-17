using System.Globalization;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>Apresentação pura de discos e relatório.</summary>
public sealed class DiskPresentationTests
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    private static readonly DateTime When = new(2026, 12, 13, 8, 5, 9);
    private static readonly DiskBenchResult Result =
        new("C:\\", 1024, 7000, 6000, 80000, 70000, 12.34, 14.0, 300000);

    [Fact]
    public void HealthStatus_TresCasos()
    {
        Assert.Equal("Nenhum disco encontrado.", DiskPresentation.HealthStatus(0, 0, When, Inv));
        Assert.Equal("2 discos · nenhum problema encontrado · lido às 08:05:09",
            DiskPresentation.HealthStatus(2, 0, When, Inv));
        Assert.Equal("2 discos · 1 precisa de atenção · lido às 08:05:09",
            DiskPresentation.HealthStatus(2, 1, When, Inv));
    }

    [Fact]
    public void PickDrive_MantemEscolhaOuCaiParaC()
    {
        Assert.Null(DiskPresentation.PickDrive("D:\\", null));
        Assert.Equal("D:\\", DiskPresentation.PickDrive("D:\\", new[] { "C:\\", "D:\\" }));
        Assert.Equal("C:\\", DiskPresentation.PickDrive("E:\\", new[] { "D:\\", "C:\\" }));
        Assert.Equal("c:\\", DiskPresentation.PickDrive(null, new[] { "D:\\", "c:\\" }));
        Assert.Equal("D:\\", DiskPresentation.PickDrive(null, new[] { "D:\\", "E:\\" }));
    }

    [Fact]
    public void Bench_LinhasResumoEConclusao()
    {
        var rows = DiskPresentation.BenchRows(Result, Inv);
        Assert.Equal(5, rows.Count);
        Assert.Equal("7,000 MB/s", rows[0].Value);
        Assert.Contains("12.3 µs", rows[2].Hint);
        Assert.Equal("Concluído em C:\\ · arquivo de teste (1024 MB) apagado",
            DiskPresentation.BenchCompleted(Result));
        Assert.Equal("C:\\ · 7,000/6,000 MB/s · 4K 80k IOPS",
            DiskPresentation.BenchSummary(Result, Inv));
    }

    [Fact]
    public void Bench_ChaveEMetricasPorUnidadeSemRotulo()
    {
        Assert.Equal("disk:c", DiskPresentation.BenchHistoryKey(Result));
        Assert.Equal("disk:d", DiskPresentation.BenchHistoryKey(
            Result with { Drive = @"D:\" }));
        Assert.Equal("disk", DiskPresentation.BenchHistoryKey(
            Result with { Drive = "volume-sem-letra" }));

        var metrics = DiskPresentation.BenchMetrics(Result);
        Assert.Equal(7000, metrics["disco:c:seqLeituraMBs"]);
        Assert.Equal(6000, metrics["disco:c:seqEscritaMBs"]);
        Assert.Equal(80000, metrics["disco:c:leitura4kQ1Iops"]);
        Assert.Equal(300000, metrics["disco:c:leitura4kQ8Iops"]);
        Assert.Equal(1024, metrics["disco:c:arquivoMb"]);
        Assert.All(metrics.Keys, key => Assert.DoesNotContain("\\", key));

        var invalid = DiskPresentation.BenchMetrics(Result with
        {
            SeqReadMBs = double.NaN,
            SeqWriteMBs = -1,
            ReadLatencyUs = double.PositiveInfinity,
        });
        Assert.False(invalid.ContainsKey("disco:c:seqLeituraMBs"));
        Assert.False(invalid.ContainsKey("disco:c:seqEscritaMBs"));
        Assert.False(invalid.ContainsKey("disco:c:latenciaLeituraUs"));
    }

    [Fact]
    public void Relatorio_NomeFormatoEHistorico()
    {
        Assert.Equal("RESET-EXPLODE-relatorio-20261213-0805",
            DiskPresentation.ReportFileName(When, Inv));
        // Calendário não gregoriano não muda o nome do arquivo.
        Assert.Equal("RESET-EXPLODE-relatorio-20261213-0805",
            DiskPresentation.ReportFileName(When,
                System.Globalization.CultureInfo.GetCultureInfo("ar-SA")));
        Assert.Equal("json", DiskPresentation.ReportFormat(".JSON"));
        Assert.Equal("csv", DiskPresentation.ReportFormat(".csv"));
        Assert.Equal("html", DiskPresentation.ReportFormat(".html"));
        Assert.Equal("html", DiskPresentation.ReportFormat(null));
        Assert.Equal("Formato JSON gerado sem nome da máquina.",
            DiskPresentation.ReportHistoryDetail(".json"));
        Assert.Equal("causa", DiskPresentation.InnerMessage(
            new AggregateException(new InvalidOperationException("causa"))));
        Assert.Equal("direta", DiskPresentation.InnerMessage(
            new InvalidOperationException("direta")));
    }

    [Fact]
    public void PedidoBenchEContagemRuins()
    {
        var ok = DiskPresentation.RequestBench(@"C:\", "2048");
        Assert.Null(ok.Error);
        Assert.Equal(@"C:\", ok.Root);
        Assert.Equal(2048, ok.FileMb);
        Assert.Equal(1024, DiskPresentation.RequestBench(@"C:\", null).FileMb);
        Assert.Equal(1024, DiskPresentation.RequestBench(@"C:\", "abc").FileMb);
        Assert.Equal("Escolha uma unidade.",
            DiskPresentation.RequestBench(null, "2048").Error);
        Assert.Equal("Escolha uma unidade.",
            DiskPresentation.RequestBench("", "2048").Error);
        Assert.Equal(2, DiskPresentation.BadCount(new[]
        {
            DiskVerdict.Good, DiskVerdict.Warning,
            DiskVerdict.Critical, DiskVerdict.Unknown,
        }));
        Assert.Equal(0, DiskPresentation.BadCount(Array.Empty<DiskVerdict>()));
    }

    [Fact]
    public void BenchCompleted_SoAfirmaApagadoComProva()
    {
        Assert.Contains("apagado", DiskPresentation.BenchCompleted(Result));
        Assert.Contains("não consegui apagar",
            DiskPresentation.BenchCompleted(
                Result with { CleanupConfirmed = false }));
    }
}
