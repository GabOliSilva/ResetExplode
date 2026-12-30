using System.Xml.Linq;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Onda 2, My Home rota B "Painel" (decisão do Gabriel em
/// 2026-12-29, após o rodízio julgar a Explodida "mais ou
/// menos"): a cena desenhada sai da página e entra o painel de
/// instrumentos — 4 leituras-herói vivas e os cartões das 6
/// peças, mantendo o painel de detalhe que já existe.
/// </summary>
public sealed class Onda2PainelGuardTests
{
    private static readonly XNamespace Xaml =
        "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace X =
        "http://schemas.microsoft.com/winfx/2006/xaml";

    private static XDocument Pagina()
        => XDocument.Load(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "MyHomePage.xaml"));

    private static bool TemNome(XDocument doc, string nome)
        => doc.Descendants().Any(e =>
            e.Attribute(X + "Name")?.Value == nome);

    [Fact]
    public void Pagina_SemACenaDesenhada()
    {
        var texto = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "MyHomePage.xaml"));
        Assert.DoesNotContain("MyHomeArtGabinete", texto);
        Assert.DoesNotContain("MyHomeArtNotebook", texto);
        Assert.DoesNotContain("MyHomeStageView", texto);
    }

    [Fact]
    public void Painel_QuatroLeiturasHeroi()
    {
        var doc = Pagina();
        Assert.True(TemNome(doc, "MyHomeHeroGpuTemp"));
        Assert.True(TemNome(doc, "MyHomeHeroCpuTemp"));
        Assert.True(TemNome(doc, "MyHomeHeroRam"));
        Assert.True(TemNome(doc, "MyHomeHeroDisk"));
    }

    [Fact]
    public void Painel_SeisCartoesDePeca()
    {
        var doc = Pagina();
        Assert.True(TemNome(doc, "MyHomeCardCpu"));
        Assert.True(TemNome(doc, "MyHomeCardGpu"));
        Assert.True(TemNome(doc, "MyHomeCardRam"));
        Assert.True(TemNome(doc, "MyHomeCardDisk"));
        Assert.True(TemNome(doc, "MyHomeCardBoard"));
        Assert.True(TemNome(doc, "MyHomeCardPsu"));
    }

    [Fact]
    public void Painel_MantemOPainelDeDetalhe()
    {
        Assert.True(TemNome(Pagina(), "MyHomeDetailPanel"));
    }
}
