using System.Xml.Linq;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Faixa 2 da Visão geral (repaginação "Azul Sinal" aprovada por
/// Gabriel em 2026-12-18, files/design-elite/03-proposta-por-tela.md
/// §01): logo abaixo do cartão-herói do veredito, o My home resumido
/// (2/3) fica ao lado do Desempenho (1/3). São os mesmos cartões que
/// já existiam — MyHomeCard e o placar do RESET BENCH com o botão
/// RODAR BENCHMARK — mudando de endereço, não de dado nem de
/// comportamento. O gráfico ao vivo fica com a largura inteira.
/// No Low, o Desempenho some e o My home fica.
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
    public void Dash_TemFaixa2ComMyHomeEDesempenho()
    {
        var pagina = PaginaDash(Janela());
        var faixa = PorNome(pagina, "DashHomeRow");
        // My home em 2/3 e Desempenho em 1/3, na mesma grade.
        Assert.Contains("2*", faixa.ToString());
        Assert.Equal("0", PorNome(faixa, "MyHomeCard")
            .Attribute("Grid.Column")?.Value);
        Assert.Equal("2", PorNome(faixa, "DashScoreCard")
            .Attribute("Grid.Column")?.Value);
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
    public void Dash_CartoesDaFaixa2SaoOsMesmosDeAntes()
    {
        string xaml = Janela().ToString();
        // Um My home só e um placar só no arquivo inteiro: a frente
        // moveu os cartões, não duplicou.
        Assert.Equal(1, xaml.Split("x:Name=\"MyHomeCard\"").Length - 1);
        Assert.Equal(1, xaml.Split("x:Name=\"DashScore\"").Length - 1);
        var faixa = PorNome(PaginaDash(Janela()), "DashHomeRow").ToString();
        // O Desempenho carrega o placar e a ação de rodar benchmark;
        // o My home carrega as quatro peças clicáveis.
        Assert.Contains("DashBench_Click", faixa);
        Assert.Contains("BtnMyHomeCpu", faixa);
        Assert.Contains("BtnMyHomeGpu", faixa);
        Assert.Contains("BtnMyHomeRam", faixa);
        Assert.Contains("BtnMyHomeDisk", faixa);
        // O gráfico ao vivo não divide mais a linha com o placar.
        var grafico = PorNome(PaginaDash(Janela()), "DashChartRow").ToString();
        Assert.DoesNotContain("DashScore", grafico);
    }

    [Fact]
    public void Low_EscondeDesempenhoEMantemMyHome()
    {
        string janela = Codigo("MainWindow.xaml.cs");
        Assert.Contains(
            "DashScoreCard.Visibility = low ? Visibility.Collapsed : Visibility.Visible",
            janela);
        // O My home não entra na lista do que o Low esconde: ele é a
        // ficha simples da máquina e continua visível no Low.
        Assert.DoesNotContain("MyHomeCard.Visibility = low", janela);
    }
}
