using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Fusão Placa de vídeo + Discos + Rede em "Componentes"
/// (repaginação aprovada por Gabriel em 2026-12-18,
/// files/design-elite/03-proposta-por-tela.md): um destino só no
/// grupo MEU PC, uma página só em sequência — primeiro a placa de
/// vídeo, depois o armazenamento e por fim a rede. Muda o endereço,
/// não o dado: os nomes internos das três áreas (Gpu*, Disk*, Net*)
/// e os tratadores ficam os mesmos.
/// </summary>
public sealed class ComponentesFusionTests
{
    [Fact]
    public void DestinoUnico_TresPaginasViraramUmaSo()
    {
        Assert.DoesNotContain("PageGpu", NavigationRules.Pages);
        Assert.DoesNotContain("PageDisks", NavigationRules.Pages);
        Assert.DoesNotContain("PageNet", NavigationRules.Pages);
        Assert.Equal(21, NavigationRules.Pages.Length);
        Assert.Equal("PageComponents",
            NavigationRules.Pages[Array.IndexOf(NavigationRules.Pages, "PageSensors") + 1]);
        var entrada = PageSearch.Catalog.Single(e => e.PageTag == "PageComponents");
        Assert.Equal("Componentes", entrada.Title);
        Assert.Equal("NavComponents", entrada.NavName);
        Assert.DoesNotContain(PageSearch.Catalog, e => e.PageTag == "PageGpu");
        Assert.DoesNotContain(PageSearch.Catalog, e => e.PageTag == "PageDisks");
        Assert.DoesNotContain(PageSearch.Catalog, e => e.PageTag == "PageNet");
        Assert.DoesNotContain(PageSearch.Catalog, e => e.NavName == "NavGpu");
        Assert.DoesNotContain(PageSearch.Catalog, e => e.NavName == "NavDisks");
        Assert.DoesNotContain(PageSearch.Catalog, e => e.NavName == "NavNet");
    }

    [Theory]
    [InlineData("gpu")]
    [InlineData("placa de video")]
    [InlineData("video")]
    [InlineData("vram")]
    [InlineData("discos")]
    [InlineData("ssd")]
    [InlineData("nvme")]
    [InlineData("smart")]
    [InlineData("saude")]
    [InlineData("armazenamento")]
    [InlineData("rede")]
    [InlineData("internet")]
    [InlineData("ping")]
    [InlineData("dns")]
    [InlineData("download")]
    [InlineData("upload")]
    [InlineData("latencia")]
    public void Busca_NomesAntigosLevamAoDestinoUnico(string busca)
    {
        Assert.Contains(PageSearch.Filter(busca),
            e => e.PageTag == "PageComponents");
    }

    [Fact]
    public void AbrirPaginaUnica_CarregaSaudeDosDiscos()
    {
        Assert.Equal(new[] { PageOpenAction.DiskHealth },
            NavigationRules.OnOpen("PageComponents"));
        Assert.Empty(NavigationRules.OnOpen("PageGpu"));
        Assert.Empty(NavigationRules.OnOpen("PageDisks"));
        Assert.Empty(NavigationRules.OnOpen("PageNet"));
    }

    [Fact]
    public void Low_ComponentesUmaVezComNomeSimples()
    {
        Assert.Equal(1, LowMode.Pages.Count(p => p == "PageComponents"));
        Assert.Equal("Componentes", LowMode.SimpleName("PageComponents"));
        Assert.DoesNotContain("PageGpu", LowMode.Pages);
        Assert.DoesNotContain("PageDisks", LowMode.Pages);
        Assert.DoesNotContain("PageNet", LowMode.Pages);
        Assert.Null(LowMode.SimpleName("PageGpu"));
        Assert.Null(LowMode.SimpleName("PageDisks"));
        Assert.Null(LowMode.SimpleName("PageNet"));
    }

    [Fact]
    public void Janela_UmDestinoSoComSecoesNaOrdemGpuArmazenamentoRede()
    {
        string raiz = GuardasContencaoTests.RaizPublica();
        string xaml = File.ReadAllText(Path.Combine(raiz, "MainWindow.xaml"));
        Assert.DoesNotContain("NavGpu", xaml);
        Assert.DoesNotContain("NavDisks", xaml);
        Assert.DoesNotContain("NavNet", xaml);
        Assert.DoesNotContain("PageGpu", xaml);
        Assert.DoesNotContain("PageDisks", xaml);
        Assert.DoesNotContain("PageNet", xaml);
        Assert.Contains("x:Name=\"NavComponents\"", xaml);
        Assert.Contains("AutomationProperties.Name=\"Componentes\"", xaml);
        int pagina = xaml.IndexOf("x:Name=\"PageComponents\"", StringComparison.Ordinal);
        int gpu = xaml.IndexOf("x:Name=\"GpuSections\"", StringComparison.Ordinal);
        int discos = xaml.IndexOf("x:Name=\"DiskCards\"", StringComparison.Ordinal);
        int rede = xaml.IndexOf("x:Name=\"NetCards\"", StringComparison.Ordinal);
        Assert.True(pagina >= 0 && gpu > pagina && discos > gpu && rede > discos,
            "placa de vídeo, armazenamento e rede moram na mesma página, nesta ordem");
        Assert.Contains("x:Name=\"BtnDiskRefresh\"", xaml);
        Assert.Contains("x:Name=\"DiskHealthStatus\"", xaml);
        Assert.Contains("x:Name=\"BtnNetTest\"", xaml);
        Assert.Contains("x:Name=\"NetProgress\"", xaml);
        Assert.Contains("x:Name=\"NetStatus\"", xaml);
        string codigo = File.ReadAllText(Path.Combine(raiz, "MainWindow.xaml.cs"));
        Assert.DoesNotContain("PageGpu", codigo);
        Assert.DoesNotContain("PageDisks", codigo);
        Assert.DoesNotContain("PageNet", codigo);
        Assert.Contains("PageComponents.IsVisible", codigo);
    }
}
