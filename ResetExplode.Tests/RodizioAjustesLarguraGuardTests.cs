using System.Xml.Linq;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Rodízio de 2026-12-23, defeito 5: na janela maximizada do Gabriel,
/// a página Ajustes ficava espremida à esquerda com ~40% de vão vazio
/// à direita. Causa no XAML: a raiz de conteúdo da PageSettings era a
/// ÚNICA entre as páginas de rolagem com MaxWidth="880" — a correção
/// da época subiu Ajustes para o teto da casa de 1280 centralizado,
/// como Visão geral, Histórico, Integração e Overclock.
///
/// Revalidação de 2026-12-24, defeito 6 (supersede a régua acima):
/// mesmo com 1280, na tela de 1920 do Gabriel sobrava uma faixa vazia
/// à direita, enquanto Sensores e Componentes — as irmãs que ele
/// comparou na tela — usam a largura toda, sem teto. Correção por
/// ordem expressa dele ("iguale o comportamento de largura ao das
/// irmãs"): a raiz de Ajustes perde o teto e o centramento; o respiro
/// (Margin 32,24,32,40) fica. Guarda da frente:
/// RevalidacaoAjustesLarguraGuardTests.
/// </summary>
public sealed class RodizioAjustesLarguraGuardTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2006/xaml";

    private static XElement RaizDaPagina(string nome)
    {
        var janela = XDocument.Load(Path.Combine(Raiz, "MainWindow.xaml"));
        var pagina = janela.Descendants(Xaml + "ScrollViewer")
            .Single(e => e.Attribute(X + "Name")?.Value == nome);
        return pagina.Elements().Single();
    }

    [Fact]
    public void Ajustes_SemTeto_UsaALarguraToda()
    {
        var raiz = RaizDaPagina("PageSettings");
        Assert.Null(raiz.Attribute("MaxWidth"));
        Assert.Null(raiz.Attribute("HorizontalAlignment"));
        Assert.Equal("32,24,32,40", raiz.Attribute("Margin")?.Value);
    }

    [Fact]
    public void Ajustes_AcompanhaAsIrmasDeLarguraToda()
    {
        // A régua agora é a das irmãs sem teto (Componentes é a
        // referência conferida no XAML): se um dia elas ganharem
        // teto, Ajustes ganha junto — nunca mais um teto só dela.
        Assert.Null(RaizDaPagina("PageSettings").Attribute("MaxWidth"));
        Assert.Null(RaizDaPagina("PageComponents").Attribute("MaxWidth"));
    }
}
