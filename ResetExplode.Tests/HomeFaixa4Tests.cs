using System.Xml.Linq;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Faixa 4 da Visão geral (repaginação "Azul Sinal" aprovada por
/// Gabriel em 2026-12-18, files/design-elite/03-proposta-por-tela.md
/// §01): atalhos vivos para Jogos, Histórico e Cuidados, cada um com
/// o dado real da sua área. Em 2026-12-19, na onda Interface do
/// Zero, Gabriel ordenou remover a faixa da Visão geral: a faixa e a
/// fiação dela (UpdateDashShortcuts) saíram da tela, e estes testes
/// viraram a guarda da remoção — a faixa não pode voltar sem
/// decisão nova dele. A régua pura HomeShortcutsPresentation
/// permanece no núcleo, sem uso na tela, e os testes da lógica dela
/// continuam valendo para o núcleo.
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
    public void Dash_NaoTemMaisFaixaDeAtalhos()
    {
        // Guarda da remoção ordenada por Gabriel (2026-12-19): nem a
        // faixa nem os três cartões dela existem mais na Visão geral.
        string xaml = PaginaDash(Janela()).ToString();
        Assert.DoesNotContain("DashShortcutsRow", xaml);
        Assert.DoesNotContain("DashShortcutGames", xaml);
        Assert.DoesNotContain("DashShortcutHistory", xaml);
        Assert.DoesNotContain("DashShortcutCare", xaml);
    }

    [Fact]
    public void Dash_SemFiacaoDosAtalhos()
    {
        // A fiação saiu junto com a faixa: nada no painel monta nem
        // atualiza atalhos vivos na Visão geral.
        string codigo = Codigo("MainWindow.Dash.cs");
        Assert.DoesNotContain("UpdateDashShortcuts", codigo);
        Assert.DoesNotContain("HomeShortcutsPresentation.Build(", codigo);
        Assert.DoesNotContain("DashShortcut_Click", codigo);
    }
}
