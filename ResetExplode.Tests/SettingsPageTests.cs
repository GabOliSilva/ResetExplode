using System.Xml.Linq;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Ajustes como destino próprio (repaginação "Azul Sinal" aprovada por
/// Gabriel em 2026-12-18, files/design-elite/03-proposta-por-tela.md):
/// alertas, atualização, modo Low e preferências transferíveis saem de
/// dentro do Histórico e ganham a página PageSettings, aberta pelo item
/// fixo da lateral (engrenagem, fora dos grupos, como a Visão geral) e
/// pela busca Ctrl+K. O Histórico fica só com eventos, recomendações e
/// a gravação de sessão (que foi para Sensores na Interface 19).
/// </summary>
public sealed class SettingsPageTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2006/xaml";

    private static XDocument Janela() =>
        XDocument.Load(Path.Combine(Raiz, "MainWindow.xaml"));

    private static XElement Pagina(XDocument janela, string nome) =>
        janela.Descendants(Xaml + "ScrollViewer")
            .Single(e => e.Attribute(X + "Name")?.Value == nome);

    private static HashSet<string> Nomes(XElement pagina) =>
        pagina.Descendants()
            .Select(e => e.Attribute(X + "Name")?.Value)
            .Where(n => n != null)
            .Select(n => n!)
            .ToHashSet();

    [Fact]
    public void Ajustes_ConcentraAlertasAtualizacaoLowEPreferencias()
    {
        var nomes = Nomes(Pagina(Janela(), "PageSettings"));
        foreach (string esperado in new[]
        {
            "ChkThermalAlerts", "ChkBatteryAlerts", "ChkResourceAlerts",
            "ChkSentinel", "ChkAutoUpdate", "ChkLowMode",
            "BtnCheckUpdate", "UpdateStatusText",
        })
            Assert.Contains(esperado, nomes);
        string texto = File.ReadAllText(Path.Combine(Raiz, "MainWindow.xaml"));
        Assert.Contains("PREFERÊNCIAS TRANSFERÍVEIS",
            Pagina(Janela(), "PageSettings").ToString());
        Assert.Contains("BtnSettingsExport_Click", texto);
    }

    [Fact]
    public void Historico_NaoTemMaisOsAjustes()
    {
        var nomes = Nomes(Pagina(Janela(), "PageHistory"));
        Assert.DoesNotContain("ChkLowMode", nomes);
        Assert.DoesNotContain("ChkAutoUpdate", nomes);
        Assert.DoesNotContain("BtnCheckUpdate", nomes);
        // A gravação de sessão saiu do Histórico na Interface 19
        // (foi para Sensores, onde o dado nasce).
        Assert.DoesNotContain("BtnSessionStart", nomes);
    }

    [Fact]
    public void Navegacao_AjustesFixoForaDosGruposComoAVisaoGeral()
    {
        var janela = Janela();
        var nav = janela.Descendants(Xaml + "RadioButton")
            .Single(e => e.Attribute(X + "Name")?.Value == "NavSettings");
        Assert.Equal("PageSettings", nav.Attribute("Tag")!.Value);
        // Fora de qualquer painel de grupo (Grp*Items).
        Assert.DoesNotContain(nav.Ancestors(Xaml + "StackPanel"),
            p => (p.Attribute(X + "Name")?.Value ?? "").EndsWith("Items"));
    }

    [Fact]
    public void BuscaEMapas_ConhecemAPaginaDeAjustes()
    {
        var entrada = PageSearch.Catalog.Single(e => e.PageTag == "PageSettings");
        Assert.Equal("Ajustes", entrada.Title);
        Assert.Equal("NavSettings", entrada.NavName);
        Assert.Contains(PageSearch.Filter("ajustes"), e => e.PageTag == "PageSettings");
        Assert.Contains(PageSearch.Filter("preferencias"), e => e.PageTag == "PageSettings");
        Assert.Contains("PageSettings", NavigationRules.Pages);
        // No Low, Ajustes é o nome da página nova — e continua visível,
        // pois é lá que a pessoa sai do modo simples.
        Assert.Equal("Ajustes", LowMode.SimpleName("PageSettings"));
        Assert.True(LowMode.IsPageVisible("PageSettings"));
        Assert.Contains(LowMode.SearchCatalog, e => e.PageTag == "PageSettings");
    }
}
