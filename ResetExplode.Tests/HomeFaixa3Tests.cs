using System.Xml.Linq;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Faixa 3 da Visão geral (repaginação "Azul Sinal" aprovada por
/// Gabriel em 2026-12-18, files/design-elite/03-proposta-por-tela.md
/// §01): o gráfico ao vivo fica menor e, logo abaixo dele, três
/// números grandes mostram o que importa — temperatura da placa de
/// vídeo, carga do processador e uso da memória RAM. Os valores vêm
/// das mesmas leituras da tabela de componentes, na mesma
/// atualização de 1 segundo; sem leitura, "—", nunca zero inventado.
/// </summary>
public sealed class HomeFaixa3Tests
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
    public void Dash_GraficoAoVivoFicouMenor()
    {
        var grafico = PorNome(PaginaDash(Janela()), "DashChart");
        Assert.Equal("140", grafico.Attribute("Height")?.Value);
    }

    [Fact]
    public void Dash_TemFaixaDeTresNumerosGrandesAbaixoDoGrafico()
    {
        var pagina = PaginaDash(Janela());
        var faixa = PorNome(pagina, "DashLiveRow");
        Assert.Equal("3", faixa.Attribute("Columns")?.Value);
        string faixaTexto = faixa.ToString();
        Assert.Contains("DashLiveGpuTemp", faixaTexto);
        Assert.Contains("DashLiveCpuLoad", faixaTexto);
        Assert.Contains("DashLiveRam", faixaTexto);
        // A faixa fica depois do gráfico, dentro da mesma linha ao vivo.
        string xaml = pagina.ToString();
        int grafico = xaml.IndexOf("DashChart\"", StringComparison.Ordinal);
        int numeros = xaml.IndexOf("DashLiveRow", StringComparison.Ordinal);
        Assert.True(grafico >= 0 && numeros > grafico,
            "ordem esperada: gráfico menor, depois os três números grandes");
    }

    [Fact]
    public void Dash_NumerosGrandesUsamAsLeiturasReaisSemInventarZero()
    {
        string codigo = Codigo("MainWindow.Dash.cs");
        Assert.Contains("UpdateDashLiveNumbers", codigo);
        Assert.Contains("DashLiveGpuTemp.Text = F(MainGpuTemp()", codigo);
        Assert.Contains("DashLiveCpuLoad.Text = F(_monitor.CpuLoad", codigo);
        Assert.Contains("DashLiveRam.Text = total > 0", codigo);
        Assert.Contains("RamLoadText((long)(total - avail), total", codigo);
    }
}
