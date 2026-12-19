using System.Xml.Linq;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Cartão-herói do veredito na Visão geral (repaginação "Azul Sinal"
/// aprovada por Gabriel em 2026-12-18,
/// files/design-elite/03-proposta-por-tela.md §01, faixa 1): a tela
/// inicial abre respondendo "meu PC está bem?" com a frase da régua
/// testada de DashSummaryPresentation.BuildVerdict (Interface 21),
/// até 3 motivos do checklist de saúde e as ações Pedir ajuda
/// (Relatório) e Otimizar. No modo Low o cartão some: quem responde
/// é o LowHomeCard. A falha da coleta também aparece no cartão —
/// nada de herói mudo.
/// </summary>
public sealed class HomeVerdictCardTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2006/xaml";

    private static XDocument Janela() =>
        XDocument.Load(Path.Combine(Raiz, "MainWindow.xaml"));

    private static XElement PaginaDash(XDocument janela) =>
        janela.Descendants(Xaml + "ScrollViewer")
            .Single(e => e.Attribute(X + "Name")?.Value == "PageDash");

    private static HashSet<string> Nomes(XElement pagina) =>
        pagina.Descendants()
            .Select(e => e.Attribute(X + "Name")?.Value)
            .Where(n => n != null)
            .Select(n => n!)
            .ToHashSet();

    private static string Codigo(string arquivo) =>
        File.ReadAllText(Path.Combine(Raiz, arquivo));

    [Fact]
    public void Dash_TemCartaoHeroiDoVeredito()
    {
        var nomes = Nomes(PaginaDash(Janela()));
        foreach (string esperado in new[]
        {
            "DashVerdictCard", "DashVerdictHeadline",
            "DashVerdictReasons", "DashVerdictMore",
        })
            Assert.Contains(esperado, nomes);
        // A frase inicial é a do veredito "ainda não verificado" da
        // régua: antes da primeira coleta, nada é afirmado.
        Assert.Contains("Ainda não consegui verificar a saúde do PC.",
            PaginaDash(Janela()).ToString());
    }

    [Fact]
    public void Dash_VereditoVemDaReguaTestada()
    {
        string dash = Codigo("MainWindow.Dash.cs");
        Assert.Contains("DashSummaryPresentation.BuildVerdict(_health, esperado)", dash);
        Assert.Contains("DashVerdictHeadline.Text = verdict.Headline", dash);
        Assert.Contains("DashVerdictReasons.ItemsSource = verdict.Reasons", dash);
        // Leitura que tentou e não entrou no checklist conta como
        // esperada: sem isso, falta de leitura viraria "está tudo bem".
        Assert.Contains("(sensorProblem == null ? 1 : 0)", dash);
        Assert.Contains("(stuckCom == null ? 1 : 0)", dash);
    }

    [Fact]
    public void Dash_FalhaDaColetaApareceNoCartao()
    {
        string dash = Codigo("MainWindow.Dash.cs");
        Assert.Contains(
            "DashVerdictHeadline.Text = \"Não foi possível verificar a saúde agora.\"",
            dash);
    }

    [Fact]
    public void Dash_AcoesDoVereditoAbremRelatorioEOtimizacao()
    {
        string dash = Codigo("MainWindow.Dash.cs");
        Assert.Contains("NavReport.IsChecked = true", dash);
        string xaml = PaginaDash(Janela()).ToString();
        Assert.Contains("Click=\"DashReport_Click\"", xaml);
        Assert.Contains("Click=\"DashOptimize_Click\"", xaml);
    }

    [Fact]
    public void Low_EscondeOCartaoHeroi()
    {
        // No Low, quem responde "está tudo bem com o meu PC?" é o
        // LowHomeCard; dois vereditos na mesma tela confundiriam.
        string janela = Codigo("MainWindow.xaml.cs");
        Assert.Contains(
            "DashVerdictCard.Visibility = low ? Visibility.Collapsed : Visibility.Visible",
            janela);
    }
}
