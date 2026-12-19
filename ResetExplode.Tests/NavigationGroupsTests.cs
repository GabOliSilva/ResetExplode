using System.Xml.Linq;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Navegação nova da repaginação "Azul Sinal" (arquitetura aprovada por
/// Gabriel em 2026-12-18, files/design-elite/03-proposta-por-tela.md §1):
/// cinco grupos com nome próprio, sem repetir "RESET" (a marca já está no
/// topo da janela), cada destino no grupo da pergunta que ele responde.
/// As páginas e os destinos continuam os mesmos nesta frente — as fusões
/// de telas (24 destinos → 15) entram nas frentes seguintes, uma por PR;
/// aqui muda só o endereço na lateral.
/// </summary>
public sealed class NavigationGroupsTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2006/xaml";

    private static XDocument Janela() =>
        XDocument.Load(Path.Combine(Raiz, "MainWindow.xaml"));

    private static string Nome(XElement e) => e.Attribute(X + "Name")!.Value;

    private static Dictionary<string, List<string>> Grupos(XDocument janela)
    {
        var resultado = new Dictionary<string, List<string>>();
        foreach (var grupo in janela.Descendants(Xaml + "ToggleButton")
                     .Where(e => e.Attribute("Style")?.Value.Contains("NavGroup") == true))
        {
            string titulo = grupo.Attribute("Content")!.Value;
            string painel = Nome(grupo) + "Items";
            var itens = janela.Descendants(Xaml + "StackPanel")
                .Single(e => e.Attribute(X + "Name")?.Value == painel)
                .Elements(Xaml + "RadioButton")
                .Select(Nome)
                .ToList();
            resultado[titulo] = itens;
        }
        return resultado;
    }

    [Fact]
    public void Grupos_SaoOsCincoAprovadosSemRepetirAMarca()
    {
        var grupos = Grupos(Janela());
        Assert.Equal(
            new[] { "MEU PC", "JOGOS", "DESEMPENHO", "CUIDADOS", "AVANÇADO" },
            grupos.Keys.ToArray());
        Assert.All(grupos.Keys, g => Assert.DoesNotContain("RESET", g));
    }

    [Fact]
    public void CadaDestino_EstaNoGrupoDaSuaPergunta()
    {
        var grupos = Grupos(Janela());
        Assert.Equal(
            new[] { "NavSystem", "NavNotebook", "NavSensors", "NavGpu",
                    "NavDisks", "NavEnergy", "NavNet" },
            grupos["MEU PC"]);
        Assert.Equal(
            new[] { "NavLauncher", "NavGames", "NavBottleneck", "NavOverlay" },
            grupos["JOGOS"]);
        Assert.Equal(
            new[] { "NavBench", "NavStress", "NavOc", "NavOptimize", "NavStartup" },
            grupos["DESEMPENHO"]);
        Assert.Equal(
            new[] { "NavReport", "NavHistory", "NavDriver", "NavApps" },
            grupos["CUIDADOS"]);
        Assert.Equal(
            new[] { "NavInteg", "NavMakerPorts", "NavMakerDrv" },
            grupos["AVANÇADO"]);
    }

    [Fact]
    public void NenhumDestinoSePerdeuNoReagrupamento()
    {
        var grupos = Grupos(Janela());
        var todos = grupos.Values.SelectMany(v => v).ToList();
        Assert.Equal(23, todos.Count);
        Assert.Equal(todos.Count, todos.Distinct().Count());
        // A Visão geral continua fixa fora dos grupos, como aprovada.
        var dash = Janela().Descendants(Xaml + "RadioButton")
            .Single(e => e.Attribute(X + "Name")?.Value == "NavDash");
        Assert.Equal("PageDash", dash.Attribute("Tag")!.Value);
    }
}
