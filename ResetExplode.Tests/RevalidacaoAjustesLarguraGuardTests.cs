using System.Xml.Linq;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Revalidação de 2026-12-24, defeito 6 da revisão das capturas
/// (Ajustes não enche a tela): em janela maximizada ainda sobra
/// uma faixa vazia à direita, enquanto Sensores e Componentes
/// usam a largura toda.
/// Causa com evidência: a raiz da PageSettings é a única entre as
/// irmãs com teto de largura — MaxWidth="1280" com
/// HorizontalAlignment="Center" (o teto subiu de 880 para 1280 no
/// rodízio de 2026-12-23, defeito 5, mas o vão persistiu na tela
/// de 1920 do Gabriel). PageComponents e PageSensors não têm
/// teto: a pilha estica até as margens da janela.
/// Correção por ordem expressa na revalidação ("iguale o
/// comportamento de largura ao das irmãs"): a raiz de Ajustes
/// perde o teto e o centramento; o respiro (Margin 32,24,32,40)
/// fica. As guardas irmãs que fixavam o teto de 1280
/// (AjustesPaginaGuardTests e SettingsRefacaoGuardTests) foram
/// atualizadas no mesmo PR, com o motivo registrado nelas.
/// </summary>
public sealed class RevalidacaoAjustesLarguraGuardTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2006/xaml";

    private static XElement PainelRaiz(string pagina)
    {
        XDocument doc = XDocument.Load(Path.Combine(Raiz, "MainWindow.xaml"));
        XElement scroll = doc.Descendants(Xaml + "ScrollViewer")
            .Single(e => e.Attribute(X + "Name")?.Value == pagina);
        return scroll.Elements(Xaml + "StackPanel").Single();
    }

    [Fact]
    public void Ajustes_SemTetoDeLargura_ComoAsIrmas()
    {
        XElement painel = PainelRaiz("PageSettings");
        Assert.True(painel.Attribute("MaxWidth") is null,
            "PageSettings não pode ter teto de largura");
        Assert.True(painel.Attribute("HorizontalAlignment") is null,
            "PageSettings não pode nascer centrada sob um teto");
        Assert.Equal("32,24,32,40", painel.Attribute("Margin")?.Value);
    }

    [Fact]
    public void Irmas_SegueSemTeto_ReferenciaDoComportamento()
    {
        XElement componentes = PainelRaiz("PageComponents");
        Assert.True(componentes.Attribute("MaxWidth") is null);
    }
}
