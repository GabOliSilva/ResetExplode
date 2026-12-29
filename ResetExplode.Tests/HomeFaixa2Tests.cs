using System.Xml.Linq;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Desempenho na Visão geral. Na repaginação "Azul Sinal" (2026-12-18)
/// a faixa 2 tinha o My home resumido (2/3) ao lado do Desempenho
/// (1/3); em 2026-12-19 Gabriel ordenou remover o cartão My home
/// ("Meu gabinete") da tela — ele volta como página própria — e a
/// composição aprovada na pele Mac (congelada por ele em 2026-12-19)
/// põe o Desempenho (placar do RESET BENCH com o botão RODAR
/// BENCHMARK) ao lado do gráfico ao vivo, na coluna 2 da mesma linha.
/// Estes testes guardam as duas coisas: a composição nova e a
/// ausência do cartão removido (guarda da #1212). No Low, o
/// Desempenho some.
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
    public void Dash_DesempenhoFicaAoLadoDosComponentes()
    {
        // Onda 1 da Direção A (2026-12-28): a composição Mac (placar
        // ao lado do gráfico) foi supersedida pelo mockup A — o topo
        // agora é veredito + gráfico-herói, e o Desempenho desceu
        // para a linha do meio, na coluna 0, ao lado dos componentes.
        var pagina = PaginaDash(Janela());
        var meio = PorNome(pagina, "DashMidRow");
        Assert.Equal("0", PorNome(meio, "DashScoreCard")
            .Attribute("Grid.Column")?.Value);
        Assert.Equal("2", PorNome(meio, "DashComponentsCard")
            .Attribute("Grid.Column")?.Value);
        Assert.Empty(pagina.Descendants()
            .Where(e => e.Attribute(X + "Name")?.Value == "DashHomeRow"));
    }

    [Fact]
    public void Dash_OrdemHeroiCartoesColunasComponentes()
    {
        // Nova ordem da Direção A: linha do topo (veredito + gráfico),
        // cartões de leitura, linha do meio (Desempenho + componentes).
        string xaml = PaginaDash(Janela()).ToString();
        int topo = xaml.IndexOf("DashChartRow", StringComparison.Ordinal);
        int veredito = xaml.IndexOf("DashVerdictCard", StringComparison.Ordinal);
        int cartoes = xaml.IndexOf("DashLiveRow", StringComparison.Ordinal);
        int meio = xaml.IndexOf("DashMidRow", StringComparison.Ordinal);
        int componentes = xaml.IndexOf("DashComponentsCard", StringComparison.Ordinal);
        Assert.True(topo >= 0 && veredito > topo && cartoes > veredito
            && meio > cartoes && componentes > meio,
            "ordem esperada: topo (veredito + gráfico), cartões de leitura, meio (Desempenho + componentes)");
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
        // O Desempenho carrega o placar e a ação de rodar benchmark,
        // dentro do próprio cartão (desde a Onda 1 da Direção A ele
        // mora na linha do meio, não mais na linha do gráfico).
        var cartao = PorNome(PaginaDash(Janela()), "DashScoreCard").ToString();
        Assert.Contains("DashBench_Click", cartao);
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
