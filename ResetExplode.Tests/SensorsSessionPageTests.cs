using System.Xml.Linq;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Gravação de sessão de sensores em Sensores (repaginação "Azul
/// Sinal" aprovada por Gabriel em 2026-12-18,
/// files/design-elite/03-proposta-por-tela.md §03): o cartão de
/// gravação sai do Histórico e vai para a página de Sensores, onde
/// o dado nasce — mesmos nomes internos, mesmos tratadores, mesmo
/// comportamento; só mudou o endereço. Abrir Sensores relê o estado
/// da sessão (PageOpenAction.SensorsSession) e o tick de gravação
/// acompanha a visibilidade da página nova.
/// </summary>
public sealed class SensorsSessionPageTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2006/xaml";

    private static XDocument Janela() =>
        XDocument.Load(Path.Combine(Raiz, "MainWindow.xaml"));

    private static XElement PaginaGrid(XDocument janela, string nome) =>
        janela.Descendants(Xaml + "Grid")
            .Single(e => e.Attribute(X + "Name")?.Value == nome);

    private static XElement PaginaScroll(XDocument janela, string nome) =>
        janela.Descendants(Xaml + "ScrollViewer")
            .Single(e => e.Attribute(X + "Name")?.Value == nome);

    private static HashSet<string> Nomes(XElement pagina) =>
        pagina.Descendants()
            .Select(e => e.Attribute(X + "Name")?.Value)
            .Where(n => n != null)
            .Select(n => n!)
            .ToHashSet();

    [Fact]
    public void Sensores_ConcentraAGravacaoDeSessao()
    {
        var nomes = Nomes(PaginaGrid(Janela(), "PageSensors"));
        foreach (string esperado in new[]
        {
            "SessionStatus", "SessionMarkerKindPanel",
            "BtnSessionStart", "BtnSessionMark", "BtnSessionStop",
            "BtnSessionExport", "BtnSessionCompare",
            // A tabela de sensores continua na mesma página.
            "SensorGrid", "SensorSearch",
            // Desde a frente de Sensores do zero, a sessão mora no
            // expansor SessionCard, no fim da página.
            "SessionCard", "SessionExpander", "SessionShortStatus",
        })
            Assert.Contains(esperado, nomes);
        // O título em caixa alta saiu: o cabeçalho do expansor traz
        // "Gravação de sessão" em padrão de seção (spec §6) e o nome
        // de automação completo no alternador.
        var pagina = PaginaGrid(Janela(), "PageSensors");
        Assert.Contains("Gravação de sessão", pagina.ToString());
        var expansor = pagina.Descendants()
            .Single(e => e.Attribute(X + "Name")?.Value == "SessionExpander");
        Assert.Equal("Gravação de sessão de sensores",
            expansor.Attribute("AutomationProperties.Name")?.Value);
    }

    [Fact]
    public void Historico_NaoTemMaisAGravacaoDeSessao()
    {
        var nomes = Nomes(PaginaScroll(Janela(), "PageHistory"));
        Assert.DoesNotContain("BtnSessionStart", nomes);
        Assert.DoesNotContain("SessionStatus", nomes);
        // O Histórico continua com eventos e recomendações.
        Assert.Contains("HistoryList", nomes);
        Assert.Contains("RecommendationList", nomes);
    }

    [Fact]
    public void AbrirSensores_ReleOEstadoDaSessao()
    {
        Assert.Equal(
            new[] { PageOpenAction.SensorsSession },
            NavigationRules.OnOpen("PageSensors"));
        string codigo = File.ReadAllText(
            Path.Combine(Raiz, "MainWindow.xaml.cs"));
        Assert.Contains(
            "case PageOpenAction.SensorsSession: RefreshSessionStatus(); break;",
            codigo);
        string historico = File.ReadAllText(
            Path.Combine(Raiz, "MainWindow.History.cs"));
        Assert.Contains("private void RefreshSessionStatus()", historico);
        // O tick da gravação acompanha a página onde o estado mora.
        Assert.Contains("if (PageSensors.IsVisible) UpdateSessionStatus();",
            historico);
    }

    [Fact]
    public void Relatorio_BotaoDaSessaoAbreSensores()
    {
        // S10: o item virou linha de tabela (sem Content em caixa
        // alta); o destino segue no Tag da linha-botao.
        var botao = PaginaScroll(Janela(), "PageReport").Descendants(Xaml + "Button")
            .Single(b => b.Attribute("Tag")?.Value == "PageSensors");
        Assert.Equal("BtnReportGoto_Click", botao.Attribute("Click")!.Value);
    }
}

