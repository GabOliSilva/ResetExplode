using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Guarda da frente D2 da Onda Excelência Visual (2026-12-20):
/// o Ctrl+K ganha o embaçado de verdade que Gabriel cobrou
/// ("Cadê a embaçada quando puxa a barra de pesquisa???").
/// Decisão da Pesquisa A (pesquisa-a-blur-vidro.md §7.1): snapshot
/// + blur 100% WPF nativo — ao abrir, o conteúdo da janela é
/// capturado em RenderTargetBitmap a 0,30×, recebe BlurEffect
/// gaussiano (Radius 18, RenderingBias Quality) UMA vez, é
/// congelado (Freeze) e exibido numa camada ENTRE o véu (ZIndex 15)
/// e o painel (ZIndex 20), que segue nítido, sem efeito, agora com
/// o raio 24 da referência medida da ficha 1 (hoje 20).
/// Quedas obrigatórias para o véu sólido atual, sem exceção
/// visível: alto contraste do Windows, Modo Low ativo, render
/// tier 0 e falha/exceção na captura. Ao fechar, a captura é
/// descartada. Divergência nomeada aceita: sem o saturate 1.5 da
/// referência (BlurEffect não satura) — rota nativa.
/// </summary>
public sealed class CtrlKBlurGuardTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static string Xaml() =>
        File.ReadAllText(Path.Combine(Raiz, "MainWindow.xaml"));

    private static string Busca() =>
        File.ReadAllText(Path.Combine(Raiz, "MainWindow.Search.cs"));

    private static string Bloco(string texto, string marcador, int tamanho)
    {
        int i = texto.IndexOf(marcador, StringComparison.Ordinal);
        Assert.True(i >= 0, $"marcador não encontrado: {marcador}");
        return texto.Substring(i, Math.Min(tamanho, texto.Length - i));
    }

    private static int ZIndexDe(string xaml, string nome)
    {
        string bloco = Bloco(xaml, $"x:Name=\"{nome}\"", 500);
        int i = bloco.IndexOf("Panel.ZIndex=\"", StringComparison.Ordinal);
        Assert.True(i >= 0, $"{nome}: Panel.ZIndex ausente");
        int ini = i + "Panel.ZIndex=\"".Length;
        int fim = bloco.IndexOf('"', ini);
        return int.Parse(bloco[ini..fim]);
    }

    [Fact]
    public void CamadaDeBlur_ExisteEntreVeuEPainelNaOrdemDeZIndex()
    {
        string xaml = Xaml();
        int zVeu = ZIndexDe(xaml, "PageSearchVeil");
        int zBlur = ZIndexDe(xaml, "PageSearchBlurLayer");
        int zPainel = ZIndexDe(xaml, "PageSearchPanel");
        Assert.True(zVeu < zBlur && zBlur < zPainel,
            $"ordem exigida: véu ({zVeu}) < blur ({zBlur}) < painel ({zPainel})");
        string camada = Bloco(xaml, "x:Name=\"PageSearchBlurLayer\"", 500);
        Assert.Contains("Grid.ColumnSpan=\"2\"", camada, StringComparison.Ordinal);
        Assert.Contains("Visibility=\"Collapsed\"", camada, StringComparison.Ordinal);
        Assert.Contains("IsHitTestVisible=\"False\"", camada, StringComparison.Ordinal);
    }

    [Fact]
    public void Painel_Raio24DaReferencia()
    {
        string painel = Bloco(Xaml(), "x:Name=\"PageSearchPanel\"", 700);
        Assert.Contains("CornerRadius=\"24\"", painel, StringComparison.Ordinal);
    }

    [Fact]
    public void Blur_SnapshotReduzidoGaussianoQualityCongelado()
    {
        string codigo = Busca();
        Assert.Contains("RenderTargetBitmap", codigo, StringComparison.Ordinal);
        Assert.Contains("0.30", codigo, StringComparison.Ordinal);
        Assert.Contains("BlurEffect", codigo, StringComparison.Ordinal);
        Assert.Contains("Radius = 18", codigo, StringComparison.Ordinal);
        Assert.Contains("KernelType.Gaussian", codigo, StringComparison.Ordinal);
        Assert.Contains("RenderingBias.Quality", codigo, StringComparison.Ordinal);
        Assert.Contains("Freeze()", codigo, StringComparison.Ordinal);
    }

    [Fact]
    public void Quedas_AsQuatroCondicoesEstaoNoCodigo()
    {
        string codigo = Busca();
        // 1) Alto contraste do Windows.
        Assert.Contains("SystemParameters.HighContrast", codigo, StringComparison.Ordinal);
        // 2) Modo Low ativo.
        Assert.Contains("_settings.LowModeEnabled", codigo, StringComparison.Ordinal);
        // 3) Render tier 0 (software).
        Assert.Contains("RenderCapability.Tier", codigo, StringComparison.Ordinal);
        // 4) Falha/exceção na captura cai para o véu sólido.
        Assert.Contains("catch", codigo, StringComparison.Ordinal);
    }

    [Fact]
    public void Fechamento_DescartaACaptura()
    {
        string codigo = Busca();
        Assert.Contains("PageSearchBlurLayer.Source = null", codigo, StringComparison.Ordinal);
        string abrir = Bloco(codigo, "private void SetSearchPanelOpen(bool open)", 700);
        Assert.Contains("ClearSearchBackdrop()", abrir, StringComparison.Ordinal);
    }
}
