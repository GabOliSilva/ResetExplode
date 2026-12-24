using System.Xml.Linq;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Rodízio de 2026-12-23, defeito 5: na janela maximizada do Gabriel,
/// a página Ajustes ficava espremida à esquerda com ~40% de vão vazio
/// à direita. Causa no XAML: a raiz de conteúdo da PageSettings era a
/// ÚNICA entre as páginas de rolagem com MaxWidth="880" — todas as
/// irmãs (Visão geral, Histórico, Drivers, Integração, Componentes,
/// Overlay, Otimização, Inicialização, Instalar apps, Portas seriais
/// e Overclock) usam o teto da casa de 1280 centralizado, com a mesma
/// margem 32,24,32,40. Correção: Ajustes adota o teto da casa — usa a
/// largura disponível como as demais e não muda nada em largura
/// estreita (MaxWidth só limita; a margem é a mesma).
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
    public void Ajustes_UsaOTetoDeLarguraDaCasa()
    {
        var raiz = RaizDaPagina("PageSettings");
        Assert.Equal("1280", raiz.Attribute("MaxWidth")?.Value);
        Assert.Equal("Center", raiz.Attribute("HorizontalAlignment")?.Value);
        Assert.Equal("32,24,32,40", raiz.Attribute("Margin")?.Value);
    }

    [Fact]
    public void Ajustes_AcompanhaAsPaginasIrmas()
    {
        // A régua é a das irmãs: se o teto da casa mudar um dia, muda
        // para todas juntas — Ajustes nunca mais fica para trás com
        // um teto só dela.
        string teto = RaizDaPagina("PageSettings").Attribute("MaxWidth")?.Value ?? "";
        foreach (string irma in new[] { "PageDash", "PageHistory", "PageInteg", "PageOc" })
        {
            Assert.Equal(teto,
                RaizDaPagina(irma).Attribute("MaxWidth")?.Value);
        }
    }
}
