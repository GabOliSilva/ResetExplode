using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Fusão Portas COM + Drivers seriais em "Portas e dispositivos
/// seriais" (repaginação aprovada por Gabriel em 2026-12-18,
/// files/design-elite/03-proposta-por-tela.md §23): um destino só no
/// grupo Avançado, uma página só com as duas seções — portas primeiro
/// (fantasmas e números COM), drivers depois (diagnóstico e pacotes).
/// Muda o endereço, não o dado: os nomes internos das duas áreas
/// (Usb*, Maker*) e os tratadores ficam os mesmos.
/// </summary>
public sealed class PortasSeriaisFusionTests
{
    [Fact]
    public void DestinoUnico_PortasEDriversViraramUmaPaginaSo()
    {
        Assert.DoesNotContain("PageMakerDrv", NavigationRules.Pages);
        Assert.Equal(23, NavigationRules.Pages.Length);
        var entrada = PageSearch.Catalog.Single(e => e.PageTag == "PageMakerPorts");
        Assert.Equal("Portas e dispositivos seriais", entrada.Title);
        Assert.Equal("NavMakerPorts", entrada.NavName);
        Assert.DoesNotContain(PageSearch.Catalog, e => e.PageTag == "PageMakerDrv");
        Assert.DoesNotContain(PageSearch.Catalog, e => e.NavName == "NavMakerDrv");
    }

    [Fact]
    public void Busca_NomesAntigosLevamAoDestinoUnico()
    {
        Assert.Contains(PageSearch.Filter("portas com"),
            e => e.PageTag == "PageMakerPorts");
        Assert.Contains(PageSearch.Filter("drivers seriais"),
            e => e.PageTag == "PageMakerPorts");
        Assert.Contains(PageSearch.Filter("arduino"),
            e => e.PageTag == "PageMakerPorts");
    }

    [Fact]
    public void AbrirPaginaUnica_CarregaPortasEDrivers()
    {
        Assert.Equal(
            new[] { PageOpenAction.UsbScan, PageOpenAction.MakerDrivers },
            NavigationRules.OnOpen("PageMakerPorts"));
        Assert.Empty(NavigationRules.OnOpen("PageMakerDrv"));
    }

    [Fact]
    public void Low_SemNenhumaDasDuasPaginas()
    {
        Assert.DoesNotContain("PageMakerPorts", LowMode.Pages);
        Assert.DoesNotContain("PageMakerDrv", LowMode.Pages);
        Assert.Null(LowMode.SimpleName("PageMakerPorts"));
        Assert.Null(LowMode.SimpleName("PageMakerDrv"));
    }

    [Fact]
    public void Janela_UmDestinoSoComPortasAntesDosDrivers()
    {
        string raiz = GuardasContencaoTests.RaizPublica();
        string xaml = File.ReadAllText(Path.Combine(raiz, "MainWindow.xaml"));
        Assert.DoesNotContain("NavMakerDrv", xaml);
        Assert.DoesNotContain("PageMakerDrv", xaml);
        Assert.Contains("AutomationProperties.Name=\"Portas e dispositivos seriais\"", xaml);
        int pagina = xaml.IndexOf("x:Name=\"PageMakerPorts\"", StringComparison.Ordinal);
        int portas = xaml.IndexOf("x:Name=\"UsbList\"", StringComparison.Ordinal);
        int drivers = xaml.IndexOf("x:Name=\"MakerDevices\"", StringComparison.Ordinal);
        Assert.True(pagina >= 0 && portas > pagina && drivers > portas,
            "portas e drivers moram na mesma página, portas primeiro");
        Assert.Contains("x:Name=\"BtnMakerScan\"", xaml);
        Assert.Contains("x:Name=\"BtnUsbRemove\"", xaml);
    }
}
