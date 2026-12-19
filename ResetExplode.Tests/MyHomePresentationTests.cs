using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// My home (F03-6/I-1): silhueta pelo tipo detectado e peças
/// honestas. O núcleo puro MyHomePresentation é a semente da futura
/// página própria do My Home. O cartão que o desenhava na Visão
/// geral foi removido por ordem expressa de Gabriel em 2026-12-19
/// (onda Interface do Zero); os testes do núcleo continuam, e a
/// guarda de ausência abaixo impede o cartão de voltar a esta tela
/// sem decisão nova dele.
/// </summary>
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

    // ---- Guarda da remoção do cartão (2026-12-19) ----

    [Fact]
    public void Xaml_CartaoMyHomeNaoExisteMaisNaVisaoGeral()
    {
        // O cartão "Meu gabinete" e tudo o que só existia para ele
        // (silhuetas, título, estado e as quatro peças clicáveis)
        // saíram do MainWindow.xaml por ordem de Gabriel; o My Home
        // volta como página própria em frente futura, desenhada do
        // zero — não como este cartão de volta à Visão geral.
        string xaml = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "MainWindow.xaml"));
        Assert.DoesNotContain("MyHomeCard", xaml);
        Assert.DoesNotContain("BtnMyHome", xaml);
        Assert.DoesNotContain("MyHomeArt", xaml);
        Assert.DoesNotContain("MyHomeTitle", xaml);
        Assert.DoesNotContain("MyHomeStatus", xaml);
        Assert.DoesNotContain("MyHomeCpuValue", xaml);
        Assert.DoesNotContain("MyHomeGpuValue", xaml);
        Assert.DoesNotContain("MyHomeRamValue", xaml);
        Assert.DoesNotContain("MyHomeDiskValue", xaml);
    }
}
