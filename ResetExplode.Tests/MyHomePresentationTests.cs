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
            new[] { "PageSensors", "PageGpu", "PageSystem", "PageDisks" },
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
}
