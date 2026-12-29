using System.Xml.Linq;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Cartões de leitura da Visão geral. Na repaginação "Azul Sinal"
/// (2026-12-18) eram três números grandes abaixo do gráfico; na
/// composição aprovada na pele Mac (congelada por Gabriel em
/// 2026-12-19) viraram quatro cartões discretos entre o herói e o
/// gráfico — temperatura da GPU, carga da CPU, memória RAM e disco
/// C: — com pílulas de estado tiradas dos limiares da casa e barras
/// de uso na RAM e no disco. Os valores vêm das mesmas leituras da
/// tabela de componentes, na mesma atualização de 1 segundo; sem
/// leitura, "—", nunca zero inventado. Correção anotada por Gabriel
/// no congelamento da pele: o título "Temperatura da GPU" não pode
/// quebrar em duas linhas — aqui, TextWrapping desligado nele por
/// construção.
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
    public void Dash_GraficoAoVivoNaAlturaDoMockupMac()
    {
        // A altura era 140 na composição anterior; o mockup
        // Mac aprovado manda 240 (refação da Visão geral,
        // fatia PageDash, D4 da spec batedor-visao-geral).
        var grafico = PorNome(PaginaDash(Janela()), "DashChart");
        Assert.Equal("240", grafico.Attribute("Height")?.Value);
    }

    [Fact]
    public void Dash_TemQuatroCartoesDeLeituraEntreHeroiEGrafico()
    {
        var pagina = PaginaDash(Janela());
        var faixa = PorNome(pagina, "DashLiveRow");
        Assert.Equal("4", faixa.Attribute("Columns")?.Value);
        string faixaTexto = faixa.ToString();
        Assert.Contains("DashLiveGpuTemp", faixaTexto);
        Assert.Contains("DashLiveCpuLoad", faixaTexto);
        Assert.Contains("DashLiveRam", faixaTexto);
        Assert.Contains("DashLiveDisk", faixaTexto);
        // Onda 1 da Direção A: os cartões ficam DEPOIS da linha do
        // topo, que abriga o veredito e o gráfico-herói lado a lado.
        string xaml = pagina.ToString();
        int veredito = xaml.IndexOf("DashVerdictCard", StringComparison.Ordinal);
        int cartoes = xaml.IndexOf("DashLiveRow", StringComparison.Ordinal);
        int grafico = xaml.IndexOf("DashChartRow", StringComparison.Ordinal);
        Assert.True(grafico >= 0 && veredito > grafico && cartoes > veredito,
            "ordem esperada: linha do topo (veredito + gráfico), quatro cartões de leitura");
    }

    [Fact]
    public void Dash_TituloDaGpuNaoQuebraEmDuasLinhas()
    {
        // Correção de Gabriel no congelamento da pele Mac: o título
        // do cartão da GPU fica em linha única por construção.
        var faixa = PorNome(PaginaDash(Janela()), "DashLiveRow");
        var titulo = faixa.Descendants(Xaml + "TextBlock")
            .Single(e => e.Attribute("Text")?.Value == "TEMPERATURA DA GPU");
        Assert.Equal("NoWrap", titulo.Attribute("TextWrapping")?.Value);
    }

    [Fact]
    public void Dash_NumerosGrandesUsamAsLeiturasReaisSemInventarZero()
    {
        string codigo = Codigo("MainWindow.Dash.cs");
        Assert.Contains("UpdateDashLiveNumbers", codigo);
        Assert.Contains("float? gpuTemp = MainGpuTemp();", codigo);
        // Valor e unidade separados (refação Mac, D3): o número
        // puro vai para o Run do valor; a unidade é o Run ao
        // lado e some junto quando falta leitura.
        Assert.Contains("DashLiveGpuTempValue.Text = F(gpuTemp", codigo);
        Assert.Contains("DashLiveCpuLoadValue.Text = F(_monitor.CpuLoad", codigo);
        Assert.Contains("DashLiveRamValue.Text = ramOk", codigo);
        // O percentual da RAM sai da mesma fração testada
        // (UsageFraction), formatado no Run do valor — o
        // RamLoadText pronto trazia o % embutido e não
        // separava valor de unidade.
        Assert.Contains("DashChartMath.UsageFraction(total - avail, total) * 100", codigo);
        // O cartão do disco espelha a unidade C: da tabela; sem ela,
        // a casa diz "não encontrada" em vez de inventar um disco.
        Assert.Contains("DashLiveDiskValue.Text = (c0.UsedFraction * 100)", codigo);
        Assert.Contains("Unidade C: não encontrada", codigo);
        // Barras de uso e pílulas saem das leituras e dos limiares
        // da casa, nunca de número ou estado solto na tela.
        Assert.Contains("DashLiveRamBar.Value", codigo);
        Assert.Contains("DashLiveDiskBar.Value = c0.UsedFraction * 100", codigo);
        Assert.Contains("DashOverlayRules.GpuTempPill(gpuTemp)", codigo);
        Assert.Contains(
            "DashOverlayRules.DiskSpacePill(1 - c0.UsedFraction, c0.Free)", codigo);
    }
}
