using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// MF-PILULA-EM-USO (#36 da S12) — guardas de fiação: o estado "em uso"
/// do pacote serial é a pílula visual do template de MakerPackages,
/// chaveada no bool InUse (molde da pílula INSTALADO da S14), e o texto
/// do Detail não carrega mais o sufixo "EM USO" fundido.
/// </summary>
public sealed class PilulaEmUsoGuardTests
{
    private static string Ler(string arquivo) =>
        File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), arquivo));

    private static string Recorte(string fonte, string inicio, string fim)
    {
        int i = fonte.IndexOf(inicio, StringComparison.Ordinal);
        Assert.True(i >= 0, inicio);
        int j = fonte.IndexOf(fim, i, StringComparison.Ordinal);
        Assert.True(j > i, fim);
        return fonte[i..j];
    }

    [Fact]
    public void TemplateDosPacotes_PilulaEmUsoChaveadaNoBool()
    {
        string xaml = Ler("MainWindow.xaml");
        string recorte = Recorte(xaml, "MakerPackages", "Arduino IDE");
        Assert.Contains("DataTrigger Binding=\"{Binding InUse}\" Value=\"True\"", recorte);
        Assert.Contains("Text=\"EM USO\"", recorte);
        Assert.Contains("StatePillOk", recorte);
        Assert.Contains("StatePillDotOk", recorte);
    }

    [Fact]
    public void DetailDoPacote_SemSufixoEmUso()
    {
        string fonte = Ler("MakerDrivers.cs");
        string recorte = Recorte(fonte,
            "public string Detail => $\"{OriginalName}", ";");
        Assert.DoesNotContain("EM USO", recorte, StringComparison.Ordinal);
        Assert.DoesNotContain("InUse ?", recorte, StringComparison.Ordinal);
    }
}
