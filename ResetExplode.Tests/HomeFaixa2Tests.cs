using System.Xml.Linq;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Faixa 2 da Visão geral (repaginação "Azul Sinal" aprovada por
/// Gabriel em 2026-12-18, files/design-elite/03-proposta-por-tela.md
/// §01): logo abaixo do cartão-herói do veredito ficava o My home
/// resumido (2/3) ao lado do Desempenho (1/3). Em 2026-12-19, na
/// onda Interface do Zero, Gabriel ordenou remover o cartão My home
/// ("Meu gabinete") da Visão geral — ele volta como página própria.
/// A faixa 2 guarda agora só o Desempenho (placar do RESET BENCH
/// com o botão RODAR BENCHMARK), e estes testes viraram também a
/// guarda da remoção: o cartão não pode voltar a esta tela sem
/// decisão nova dele. O gráfico ao vivo fica com a largura inteira.
/// No Low, o Desempenho some.
/// </summary>
public sealed class HomeFaixa2Tests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2006/xaml";

    private static XDocument Janela() =>
        XDocument.Load(Path.Combine(Raiz, "MainWindow.xaml"));

    private static XElement PaginaDash(XDocument janela) =>
        janela.Descendants(Xaml + "ScrollViewer")
            .Single(e => e.Attribute(X + "Name")?.Value == "PageDash");

    private static XElement PorNome(XElement raiz, string nome) =>
        raiz.Descendants()
            .Single(e => e.Attribute(X + "Name")?.Value == nome);

    private static string Codigo(string arquivo) =>
        File.ReadAllText(Path.Combine(Raiz, arquivo));

    [Fact]
    public void Dash_TemFaixa2SoComDesempenho()
    {
        var pagina = PaginaDash(Janela());
        var faixa = PorNome(pagina, "DashHomeRow");
        // A grade da faixa segue de três colunas e o Desempenho
        // continua na coluna 2; a coluna 0, do antigo My home, fica
        // vazia — o cartão saiu da tela (ordem de Gabriel, 2026-12-19).
        Assert.Contains("2*", faixa.ToString());
        Assert.Equal("2", PorNome(faixa, "DashScoreCard")
            .Attribute("Grid.Column")?.Value);
        Assert.DoesNotContain("MyHomeCard", faixa.ToString());
    }

    [Fact]
    public void Dash_Faixa2FicaEntreVereditoEGrafico()
    {
        string xaml = PaginaDash(Janela()).ToString();
        int veredito = xaml.IndexOf("DashVerdictCard", StringComparison.Ordinal);
        int faixa = xaml.IndexOf("DashHomeRow", StringComparison.Ordinal);
        int grafico = xaml.IndexOf("DashChartRow", StringComparison.Ordinal);
        Assert.True(veredito >= 0 && faixa > veredito && grafico > faixa,
            "ordem esperada: veredito, faixa 2 (My home + Desempenho), gráfico");
    }

    [Fact]
    public void Dash_CartaoMyHomeNaoExisteMaisNaJanela()
    {
        string xaml = Janela().ToString();
        // Guarda da remoção ordenada por Gabriel (2026-12-19): nem o
        // cartão nem as quatro peças clicáveis dele podem existir no
        // XAML; o placar do Desempenho segue único no arquivo inteiro.
        Assert.Equal(0, xaml.Split("x:Name=\"MyHomeCard\"").Length - 1);
        Assert.Equal(1, xaml.Split("x:Name=\"DashScore\"").Length - 1);
        Assert.DoesNotContain("BtnMyHome", xaml);
        var faixa = PorNome(PaginaDash(Janela()), "DashHomeRow").ToString();
        // O Desempenho carrega o placar e a ação de rodar benchmark.
        Assert.Contains("DashBench_Click", faixa);
        // O gráfico ao vivo não divide mais a linha com o placar.
        var grafico = PorNome(PaginaDash(Janela()), "DashChartRow").ToString();
        Assert.DoesNotContain("DashScore", grafico);
    }

    [Fact]
    public void Low_EscondeDesempenho()
    {
        string janela = Codigo("MainWindow.xaml.cs");
        Assert.Contains(
            "DashScoreCard.Visibility = low ? Visibility.Collapsed : Visibility.Visible",
            janela);
        // O cartão My home saiu da tela por inteiro (remoção de
        // 2026-12-19): não há mais visibilidade dele para o Low
        // controlar, nem no modo completo nem no Low.
        Assert.DoesNotContain("MyHomeCard.Visibility = low", janela);
    }
}
