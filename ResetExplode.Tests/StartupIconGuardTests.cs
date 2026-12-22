using System.Xml.Linq;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Frente #31 da S11 (nomeada fora da S11 na especificação e na
/// auditoria das nomeadas de 2026-12-22): tile de ícone REAL do
/// programa na linha da Inicialização — 36×36, raio 10, antes do
/// interruptor; monograma da casa só como reserva quando não há
/// ícone. Guardas estruturais/de fiação: compilam contra a main e
/// falham por asserção (ou pela ausência do arquivo novo) sem a
/// frente; o comportamento do extrator é coberto por
/// StartupIconTests na entrega.
/// </summary>
public sealed class StartupIconGuardTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2006/xaml";

    private static XDocument Janela() =>
        XDocument.Load(Path.Combine(Raiz, "MainWindow.xaml"));

    private static XElement Pagina() =>
        Janela().Descendants(Xaml + "ScrollViewer")
            .Single(e => e.Attribute(X + "Name")?.Value == "PageStartup");

    private static string Fonte(string rel) =>
        File.ReadAllText(Path.Combine(Raiz, rel)).Replace("\r\n", "\n");

    private static XElement GradeDaLinha()
    {
        var lista = Pagina().Descendants(Xaml + "ItemsControl")
            .Single(e => e.Attribute(X + "Name")?.Value == "StartupList");
        // A grade direta do DataTemplate (a interna do título tem 2 colunas).
        return lista.Descendants(Xaml + "Grid")
            .First(g => g.Elements(Xaml + "Grid.ColumnDefinitions")
                .Elements(Xaml + "ColumnDefinition").Count() >= 3);
    }

    [Fact]
    public void Tile_36Raio10NaColunaZero_ComIconeRealEMonogramaDeReserva()
    {
        var grade = GradeDaLinha();
        var colunas = grade.Element(Xaml + "Grid.ColumnDefinitions")!
            .Elements(Xaml + "ColumnDefinition").ToList();
        Assert.Equal(4, colunas.Count);
        var tile = grade.Elements(Xaml + "Border")
            .Single(b => (string?)b.Attribute("Grid.Column") == "0");
        Assert.Equal("36", (string?)tile.Attribute("Width"));
        Assert.Equal("36", (string?)tile.Attribute("Height"));
        Assert.Equal("10", (string?)tile.Attribute("CornerRadius"));
        Assert.Contains("MonogramBrush", (string?)tile.Attribute("Background"), StringComparison.Ordinal);
        var reserva = tile.Descendants(Xaml + "TextBlock").Single();
        Assert.Contains("Initials", (string?)reserva.Attribute("Text"), StringComparison.Ordinal);
        var imagem = tile.Descendants(Xaml + "Image").Single();
        Assert.Contains("Icon", (string?)imagem.Attribute("Source"), StringComparison.Ordinal);
        var interruptor = grade.Elements(Xaml + "CheckBox").Single();
        Assert.Equal("1", (string?)interruptor.Attribute("Grid.Column"));
        var textos = grade.Elements(Xaml + "StackPanel")
            .Single(sp => (string?)sp.Attribute("Grid.Column") == "2");
        Assert.NotNull(textos);
        var remover = grade.Elements(Xaml + "Button").Single();
        Assert.Equal("3", (string?)remover.Attribute("Grid.Column"));
    }

    [Fact]
    public void Modelo_CarregaIconeIniciaisEMonogramaDaCasa()
    {
        string fonte = Fonte("StartupManager.cs");
        Assert.Contains("public System.Windows.Media.ImageSource? Icon { get; init; }", fonte, StringComparison.Ordinal);
        Assert.Contains("LauncherPresentation.Initials(FriendlyName)", fonte, StringComparison.Ordinal);
        Assert.Contains("LauncherPresentation.MonogramBrush(FriendlyName)", fonte, StringComparison.Ordinal);
    }

    [Fact]
    public void Lista_PopulaIconeNasDuasFontes()
    {
        string fonte = Fonte("StartupManager.cs");
        int populado = fonte.Split("Icon = StartupIcon.Load(exe)").Length - 1;
        Assert.Equal(2, populado);
    }

    [Fact]
    public void Extrator_UsaShell_CongelaEDescartaOHandle()
    {
        string fonte = Fonte("StartupIcon.cs");
        Assert.Contains("SHGetFileInfo", fonte, StringComparison.Ordinal);
        Assert.Contains("CreateBitmapSourceFromHIcon", fonte, StringComparison.Ordinal);
        Assert.Contains("Freeze()", fonte, StringComparison.Ordinal);
        Assert.Contains("DestroyIcon", fonte, StringComparison.Ordinal);
    }
}
