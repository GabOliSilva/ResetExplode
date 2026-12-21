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

    // Geometria DIP × pixel (devolução da PR #1251, achados B1/A1):
    // o bitmap reduzido vive em PIXELS (DIP × 0,30 × DpiScale), mas o
    // holder que o BlurEffect renderiza vive em DIP. Dimensionar o
    // holder pelos números de pixel comprime o borrado no canto
    // superior esquerdo (~30% × 30% da camada) e deixa o resto da
    // janela sem blur. O holder tem que ter o tamanho de EXIBIÇÃO da
    // fonte recortada: largura = Root.ActualWidth, altura =
    // Root.ActualHeight − 48 (a faixa da barra de título recortada).
    // O bloco da captura vai do método até o método seguinte
    // (ClearSearchBackdrop): tamanho fixo em caracteres truncava o
    // fim do método quando o comentário da correção B1 cresceu.
    private static string BlocoCaptura(string codigo)
    {
        int i = codigo.IndexOf("private void CaptureSearchBackdrop()",
            StringComparison.Ordinal);
        Assert.True(i >= 0, "método CaptureSearchBackdrop não encontrado");
        int fim = codigo.IndexOf("private void ClearSearchBackdrop()", i,
            StringComparison.Ordinal);
        Assert.True(fim > i, "fim do método de captura não encontrado");
        return codigo.Substring(i, fim - i);
    }

    private static void AfirmaGeometriaDoHolder(string captura)
    {
        // Fonte em DIP: as dimensões de exibição nascem de Actual*.
        Assert.Contains("double width = Root.ActualWidth;", captura, StringComparison.Ordinal);
        Assert.Contains("double height = Root.ActualHeight;", captura, StringComparison.Ordinal);
        // Holder em DIP da fonte recortada (largura cheia; altura sem
        // os 48 DIP da barra de título).
        Assert.Contains("Width = width,", captura, StringComparison.Ordinal);
        Assert.Contains("Height = height - 48,", captura, StringComparison.Ordinal);
        Assert.Contains("holder.Measure(new Size(width, height - 48))", captura, StringComparison.Ordinal);
        Assert.Contains("holder.Arrange(new Rect(0, 0, width, height - 48))", captura, StringComparison.Ordinal);
        // NUNCA os números de pixel do bitmap cru como se fossem DIP.
        Assert.False(captura.Contains("Width = pixelWidth", StringComparison.Ordinal),
            "holder dimensionado em pixels (defeito B1 da devolução)");
        Assert.False(captura.Contains("Height = pixelHeight", StringComparison.Ordinal),
            "holder dimensionado em pixels (defeito B1 da devolução)");
        Assert.False(captura.Contains("new Size(pixelWidth", StringComparison.Ordinal),
            "Measure do holder em pixels (defeito B1 da devolução)");
        Assert.False(captura.Contains("new Rect(0, 0, pixelWidth", StringComparison.Ordinal),
            "Arrange do holder em pixels (defeito B1 da devolução)");
    }

    [Fact]
    public void Geometria_HolderEmDipDaFonteRecortada()
    {
        AfirmaGeometriaDoHolder(BlocoCaptura(Busca()));
    }

    [Fact]
    public void Geometria_PlantadoComHolderEmPixels_EhReprovado()
    {
        // Plantado: reproduz a forma DEVOLVIDA (holder dimensionado
        // pelos pixels do bitmap cru). A mesma afirmação aplicada ao
        // código real TEM que reprovar este trecho — se um dia ela
        // passar aqui, a guarda ficou cega de novo (falso verde).
        const string plantado = """
            private void CaptureSearchBackdrop()
            {
                double width = Root.ActualWidth;
                double height = Root.ActualHeight;
                var holder = new Image
                {
                    Width = pixelWidth,
                    Height = pixelHeight - cropY,
                };
                holder.Measure(new Size(pixelWidth, pixelHeight - cropY));
                holder.Arrange(new Rect(0, 0, pixelWidth, pixelHeight - cropY));
            }
            """;
        Assert.ThrowsAny<Xunit.Sdk.XunitException>(
            () => AfirmaGeometriaDoHolder(plantado));
    }

    [Fact]
    public void Geometria_RecorteEBitmapFinalSeguemEmPixelsDoRaw()
    {
        string captura = BlocoCaptura(Busca());
        // O snapshot reduzido é calculado em pixels a partir do DIP.
        Assert.Contains("width * scale * dpi.DpiScaleX", captura, StringComparison.Ordinal);
        Assert.Contains("height * scale * dpi.DpiScaleY", captura, StringComparison.Ordinal);
        // O recorte da barra de título opera em pixels do raw
        // (espaço do CroppedBitmap/WIC), não em DIP.
        Assert.Contains("new Int32Rect(0, cropY, pixelWidth, pixelHeight - cropY)",
            captura, StringComparison.Ordinal);
        // O bitmap final mantém os pixels do raw recortado e o DPI
        // reduzido do raw — quem muda é só o tamanho DIP do holder.
        Assert.Contains("new RenderTargetBitmap(pixelWidth, pixelHeight - cropY,",
            captura, StringComparison.Ordinal);
        Assert.Contains("raw.DpiX, raw.DpiY", captura, StringComparison.Ordinal);
    }

    [Fact]
    public void Captura_UnicaPorAberturaECatchLimpaACamada()
    {
        string captura = BlocoCaptura(Busca());
        // Captura 1× por abertura: camada já visível → retorno.
        Assert.Contains(
            "if (PageSearchBlurLayer.Visibility == Visibility.Visible) return;",
            captura, StringComparison.Ordinal);
        // O catch da captura descarta a camada (véu sólido, sem
        // bitmap preso nem camada visível pela metade).
        string trechoCatch = Bloco(captura, "catch", 300);
        Assert.Contains("ClearSearchBackdrop()", trechoCatch, StringComparison.Ordinal);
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
