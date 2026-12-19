using System.Xml.Linq;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>My home (F03-6/I-1): silhueta pelo tipo detectado e peças honestas.</summary>
public sealed class MyHomePresentationTests
{
    [Theory]
    [InlineData(NotebookKind.Notebook, "Notebook", "Meu notebook")]
    [InlineData(NotebookKind.Desktop, "Gabinete", "Meu gabinete")]
    [InlineData(NotebookKind.Unknown, "Generico", "Meu computador")]
    public void ShapeFor_CadaTipoTemSuaSilhuetaSemChute(
        NotebookKind kind, string expected, string title)
    {
        // Nome como texto: o enum é interno do núcleo e o método de
        // teste público não pode expô-lo na assinatura (CS0051).
        MyHomeShape shape = MyHomePresentation.ShapeFor(kind);
        Assert.Equal(expected, shape.ToString());
        Assert.Equal(title, MyHomePresentation.TitleFor(shape));
    }

    [Fact]
    public void BuildParts_ComTudoColetadoMantemValoresEDestinosDaDash()
    {
        var parts = MyHomePresentation.BuildParts(
            "Ryzen 5 3600", "RX 570", "16 GB", "SSD 480 GB");
        Assert.Equal(4, parts.Count);
        Assert.Equal("Ryzen 5 3600", parts[0].Value);
        Assert.Equal("RX 570", parts[1].Value);
        Assert.Equal("16 GB", parts[2].Value);
        Assert.Equal("SSD 480 GB", parts[3].Value);
        Assert.Equal(
            new[] { "PageSensors", "PageComponents", "PageSystem", "PageComponents" },
            parts.Select(p => p.Target).ToArray());
    }

    [Fact]
    public void BuildParts_SemLeituraNenhumaPecaSomeEmSilencio()
    {
        // F03-3: ausência é dita na peça, nunca é peça que some.
        var parts = MyHomePresentation.BuildParts(null, "  ", null, "");
        Assert.Equal(4, parts.Count);
        Assert.Equal("Não identificado", parts[0].Value);
        Assert.Equal("Não identificada neste computador", parts[1].Value);
        Assert.Equal("Sem leitura", parts[2].Value);
        Assert.Equal("Unidade C: não encontrada", parts[3].Value);
    }

    [Fact]
    public void BuildParts_ValorComEspacosEAparado()
    {
        var parts = MyHomePresentation.BuildParts("  CPU X  ", null, null, null);
        Assert.Equal("CPU X", parts[0].Value);
    }

    // ---- Passo 2: fiação visual (guarda estática sobre o XAML) ----

    private static readonly XNamespace XNs =
        "http://schemas.microsoft.com/winfx/2006/xaml";

    private static XDocument LoadMain() => XDocument.Load(Path.Combine(
        GuardasContencaoTests.RaizPublica(), "MainWindow.xaml"));

    private static XElement ByName(XDocument doc, string name) =>
        doc.Descendants().Single(
            e => (string?)e.Attribute(XNs + "Name") == name);

    [Fact]
    public void Xaml_CartaoMyHomeExisteNaVisaoGeralComNomeFalado()
    {
        XDocument main = LoadMain();
        XElement card = ByName(main, "MyHomeCard");
        Assert.False(string.IsNullOrWhiteSpace(
            (string?)card.Attribute("AutomationProperties.Name")));
        // As três silhuetas existem; quem decide qual aparece é o
        // núcleo puro (ShapeFor), nunca um chute no XAML.
        ByName(main, "MyHomeArtNotebook");
        ByName(main, "MyHomeArtGabinete");
        ByName(main, "MyHomeArtGenerico");
        ByName(main, "MyHomeTitle");
        ByName(main, "MyHomeStatus");
    }

    [Theory]
    [InlineData("BtnMyHomeCpu", "PageSensors")]
    [InlineData("BtnMyHomeGpu", "PageComponents")]
    [InlineData("BtnMyHomeRam", "PageSystem")]
    [InlineData("BtnMyHomeDisk", "PageComponents")]
    public void Xaml_PecasSaoBotoesQueReusamODashGo(string name, string target)
    {
        XDocument main = LoadMain();
        XElement button = ByName(main, name);
        Assert.Equal("Button", button.Name.LocalName);
        Assert.Equal(target, (string?)button.Attribute("Tag"));
        Assert.Equal("DashGo_Click", (string?)button.Attribute("Click"));
        Assert.False(string.IsNullOrWhiteSpace(
            (string?)button.Attribute("AutomationProperties.Name")), name);
    }

    [Fact]
    public void Xaml_ValoresDasPecasComecamComOTextoDeAusenciaDoNucleo()
    {
        // Antes da primeira coleta, a peça já nasce dizendo a
        // ausência (régua F03-3), com o mesmo texto do núcleo puro.
        XDocument main = LoadMain();
        var parts = MyHomePresentation.BuildParts(null, null, null, null);
        Assert.Equal(parts[0].Value,
            (string?)ByName(main, "MyHomeCpuValue").Attribute("Text"));
        Assert.Equal(parts[1].Value,
            (string?)ByName(main, "MyHomeGpuValue").Attribute("Text"));
        Assert.Equal(parts[2].Value,
            (string?)ByName(main, "MyHomeRamValue").Attribute("Text"));
        Assert.Equal(parts[3].Value,
            (string?)ByName(main, "MyHomeDiskValue").Attribute("Text"));
    }
}
