using System.Globalization;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>Apresentação da verificação de superfície: selo, veredito e linhas.</summary>
public sealed class DiskScanPresentationTests : IDisposable
{
    private readonly CultureInfo _previous = CultureInfo.CurrentCulture;
    public DiskScanPresentationTests() => CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
    public void Dispose() => CultureInfo.CurrentCulture = _previous;

    [Theory]
    [InlineData(1, 0, "COM DEFEITO")]
    [InlineData(1, 99, "COM DEFEITO")] // defeito vence atenção
    [InlineData(0, 6, "ATENÇÃO")]
    [InlineData(0, 5, "OK")] // fronteira: mais de 5
    [InlineData(0, 0, "OK")]
    public void Badge_Fronteiras(long bad, int slow, string expected) =>
        Assert.Equal(expected, DiskScanPresentation.Badge(bad, slow));

    [Fact]
    public void Verdict_Textos()
    {
        Assert.Contains("Faça backup", DiskScanPresentation.Verdict(3, 0));
        Assert.Contains("SMART", DiskScanPresentation.Verdict(0, 9));
        Assert.Equal("Nenhum setor ruim encontrado.", DiskScanPresentation.Verdict(0, 5));
    }

    [Fact]
    public void BadLocations_PrimeirosCincoEmMb()
    {
        var ranges = Enumerable.Range(0, 7).Select(i => (Offset: i * 1048576L, Length: 4096L)).ToList();
        Assert.Equal("Primeiros locais: 0 MB, 1 MB, 2 MB, 3 MB, 4 MB",
                     DiskScanPresentation.BadLocations(ranges));
        Assert.Contains("Cada falha", DiskScanPresentation.BadLocations(new List<(long, long)>()));
    }

    [Fact]
    public void Rows_CompletoERapido()
    {
        var r = new SurfaceScanResult("C:\\", true, 2L << 30, 4L << 30, 0, 3, 500,
                                      new List<(long, long)>(), false);
        var rows = DiskScanPresentation.Rows(r, full: true);
        Assert.Equal(5, rows.Count);
        Assert.Equal(("Resultado", "OK"), (rows[0].Label, rows[0].Value));
        Assert.Equal("2.0 GB", rows[3].Value);
        Assert.Equal("Volume inteiro.", rows[3].Hint);
        Assert.Equal("500 MB/s", rows[4].Value);
        Assert.Contains("10%", DiskScanPresentation.Rows(r, full: false)[3].Hint);
    }

    [Fact]
    public void Rows_CanceladoSemLer_VelocidadeSemLeitura()
    {
        // Cancelada antes do primeiro bloco: 0 bytes lidos. A média 0
        // ali é ausência de leitura, não medição — mostra "—".
        var r = new SurfaceScanResult("C:\\", true, 0, 4L << 30, 0, 0, 0.0,
                                      new List<(long, long)>(), true);
        var rows = DiskScanPresentation.Rows(r, full: true);
        Assert.Equal("— MB/s", rows[4].Value);
        Assert.Equal("Nada foi lido.", rows[4].Hint);
    }

    [Fact]
    public void OpcoesEStatusFinal()
    {
        Assert.Equal("Escolha uma unidade.", DiskScanPresentation.Options(null, "full").Error);
        Assert.Equal("Escolha uma unidade.", DiskScanPresentation.Options("", null).Error);
        var rapido = DiskScanPresentation.Options("C:\\", "quick");
        Assert.Equal("C:\\", rapido.Root);
        Assert.False(rapido.Full);
        Assert.True(DiskScanPresentation.Options("C:\\", "full").Full);
        Assert.False(DiskScanPresentation.Options("C:\\", "FULL").Full);
        Assert.Equal("Concluído em C: · Nenhum setor ruim encontrado.",
            DiskScanPresentation.FinalStatus(false, "C:", "Nenhum setor ruim encontrado."));
        Assert.StartsWith("Cancelado em D:", DiskScanPresentation.FinalStatus(true, "D:", "x"));
        Assert.Equal("Falhou: causa", DiskScanPresentation.FailureStatus(
            new AggregateException(new InvalidOperationException("causa"))));
    }

    [Fact]
    public void CanceladoOuAmostra_NaoAfirmaDiscoLimpo()
    {
        Assert.Equal("INCOMPLETO", DiskScanPresentation.Badge(0, 0, cancelled: true));
        Assert.Contains("restante do volume não foi verificado",
            DiskScanPresentation.Verdict(0, 0, cancelled: true));
        Assert.Contains("amostra lida",
            DiskScanPresentation.Verdict(0, 0, full: false));
        Assert.Equal("Nenhum setor ruim encontrado.",
            DiskScanPresentation.Verdict(0, 0));
        Assert.Equal("COM DEFEITO", DiskScanPresentation.Badge(1, 0, cancelled: true));
    }
}
