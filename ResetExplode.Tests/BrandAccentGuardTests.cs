using System.Windows.Media;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// MF-PAINEL-GPU-MARCA (Gabriel, 2026-12-23 02:16: no painel da placa
/// de vídeo faltou a COR DA MARCA — a GPU dele é AMD, ele esperava
/// vermelho; estudo de interfaces do mesmo dia, seção 3):
/// 1) cada fabricante conhecido tem o acento oficial (AMD #ED1C24,
///    NVIDIA #76B900, Intel #0068B5), em pincel congelado e estável;
/// 2) marca desconhecida/ausente NÃO ganha cor inventada (null =
///    fallback neutro da pele);
/// 3) o cartão-herói da página da GPU tem o filete de marca nomeado
///    (GpuBrandFilete) e o ponto da pílula do fabricante nomeado
///    (GpuVendorDot), e o ShowGpu liga os dois ao BrandAccent —
///    acento fino acompanhando o nome do fabricante em texto,
///    nunca fundo do cartão.
/// </summary>
public sealed class BrandAccentGuardTests
{
    private static string Ler(string arquivo) =>
        File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), arquivo));

    [Theory]
    [InlineData("AMD", "#ED1C24")]
    [InlineData("NVIDIA", "#76B900")]
    [InlineData("Intel", "#0068B5")]
    [InlineData("amd", "#ED1C24")]
    [InlineData(" NVIDIA ", "#76B900")]
    public void MarcaConhecida_TemAcentoOficial(string vendor, string hex)
    {
        Assert.Equal(hex, BrandAccent.HexForVendor(vendor));
        var brush = Assert.IsType<SolidColorBrush>(BrandAccent.BrushForVendor(vendor));
        Assert.True(brush.IsFrozen);
        Assert.Same(brush, BrandAccent.BrushForVendor(vendor));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("Não identificado")]
    [InlineData("Qualcomm")]
    [InlineData("AMD Radeon")]
    public void MarcaDesconhecida_SemCorInventada(string? vendor)
    {
        Assert.Null(BrandAccent.HexForVendor(vendor));
        Assert.Null(BrandAccent.BrushForVendor(vendor));
    }

    [Fact]
    public void CartaoHeroi_FileteEPontoDaPilulaNomeados()
    {
        string xaml = Ler("MainWindow.xaml");
        Assert.Contains("x:Name=\"GpuBrandFilete\"", xaml);
        Assert.Contains("x:Name=\"GpuVendorDot\"", xaml);
        // O filete nasce oculto: sem marca conhecida, nada aparece.
        int i = xaml.IndexOf("x:Name=\"GpuBrandFilete\"", StringComparison.Ordinal);
        string filete = xaml[i..Math.Min(i + 400, xaml.Length)];
        Assert.Contains("Visibility=\"Collapsed\"", filete);
        Assert.Contains("Height=\"3\"", filete);
    }

    [Fact]
    public void ShowGpu_LigaFileteEPontoAoAcentoDaMarca()
    {
        string fonte = Ler("MainWindow.xaml.cs");
        int i = fonte.IndexOf("private void ShowGpu", StringComparison.Ordinal);
        Assert.True(i >= 0);
        string trecho = fonte[i..Math.Min(i + 1600, fonte.Length)];
        Assert.Contains("BrandAccent.BrushForVendor(g.Vendor)", trecho);
        Assert.Contains("GpuBrandFilete", trecho);
        Assert.Contains("GpuVendorDot", trecho);
    }

    [Fact]
    public void DosagemA_LinhaDoGraficoENumeroHeroiNaMarca()
    {
        // Dosagem A aprovada por Gabriel em 2026-12-23 (a contida;
        // a B foi descartada por ele): filete, ícone/ponto, linha
        // do gráfico e número-herói — nada além disso.
        string dash = Ler("MainWindow.Dash.cs");
        Assert.Contains("BrandAccent.BrushForVendor(_gpus[0].Vendor)", dash);
        Assert.Contains("DashLiveGpuTemp.Foreground", dash);
        Assert.Contains("DashChartGpuSwatch.Fill = gpuBrush", dash);
        string xaml = Ler("MainWindow.xaml");
        Assert.Contains("x:Name=\"DashChartGpuSwatch\"", xaml);
    }
}
