using System.Xml.Linq;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Faixa 4 da Visão geral (repaginação "Azul Sinal" aprovada por
/// Gabriel em 2026-12-18, files/design-elite/03-proposta-por-tela.md
/// §01): atalhos vivos para Jogos, Histórico e Cuidados, cada um com
/// o dado real da sua área. A régua da proposta é dura: cartão sem
/// conteúdo real não entra — e sem nenhum cartão, a faixa some.
/// Nenhuma coleta nova nasce na home: os textos vêm do que o painel
/// já lê (testes de jogo salvos, evento mais recente, disco C:).
/// </summary>
public sealed class HomeFaixa4Tests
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
    public void Atalhos_ComOsTresDados_EntramNaOrdemJogosHistoricoCuidados()
    {
        var lista = HomeShortcutsPresentation.Build(
            "Cena de jogo (GPU) · 60 fps · hoje 10:00",
            "RESET BENCH · hoje 09:00",
            "Disco C: · 35 % usado · 100 GB livres");
        Assert.Equal(3, lista.Count);
        Assert.Equal("jogos", lista[0].Key);
        Assert.Equal("PageGames", lista[0].Page);
        Assert.Equal("historico", lista[1].Key);
        Assert.Equal("PageHistory", lista[1].Page);
        Assert.Equal("cuidados", lista[2].Key);
        Assert.Equal("PageComponents", lista[2].Page);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Atalhos_SemDadoReal_CartaoNaoEntra(string? vazio)
    {
        var lista = HomeShortcutsPresentation.Build(vazio, vazio, vazio);
        Assert.Empty(lista);
        var parcial = HomeShortcutsPresentation.Build(vazio, "RESET BENCH · hoje 09:00", vazio);
        Assert.Single(parcial);
        Assert.Equal("historico", parcial[0].Key);
    }

    [Fact]
    public void Dash_TemFaixaDeAtalhosDepoisDaFaixaAoVivo()
    {
        var pagina = PaginaDash(Janela());
        var faixa = PorNome(pagina, "DashShortcutsRow");
        Assert.Equal("3", faixa.Attribute("Columns")?.Value);
        string faixaTexto = faixa.ToString();
        Assert.Contains("DashShortcutGames", faixaTexto);
        Assert.Contains("DashShortcutHistory", faixaTexto);
        Assert.Contains("DashShortcutCare", faixaTexto);
        string xaml = pagina.ToString();
        int aoVivo = xaml.IndexOf("DashLiveRow", StringComparison.Ordinal);
        int atalhos = xaml.IndexOf("DashShortcutsRow", StringComparison.Ordinal);
        Assert.True(aoVivo >= 0 && atalhos > aoVivo,
            "ordem esperada: faixa ao vivo (3), depois os atalhos vivos (4)");
    }

    [Fact]
    public void Dash_AtalhosUsamDadosQueOPainelJaLe_SemColetaNova()
    {
        string codigo = Codigo("MainWindow.Dash.cs");
        Assert.Contains("UpdateDashShortcuts", codigo);
        Assert.Contains("HomeShortcutsPresentation.Build(jogos, historico, cuidados)", codigo);
        Assert.Contains("BenchEventPresentation.Saved(", codigo);
        Assert.Contains("c0.UsedPercent", codigo);
        Assert.Contains("DriveCard.Fmt(c0.Free)", codigo);
    }
}
