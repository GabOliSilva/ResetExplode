using System.Xml.Linq;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// G-E1 (Onda Refação, Energia — Bloco E-A): no Theme.xaml, o Border
/// do selo do CardTemplate (o que contém o TextBlock ligado a
/// VerdictText) tem, no seu Style, um DataTrigger com Binding em
/// VerdictText e Value="" cujo Setter é Visibility=Collapsed — sem
/// ele, Label="" renderiza uma pílula vazia com borda em vez de o
/// selo sumir. E o CardTemplate segue referenciado uma única vez nos
/// XAML da janela (EnergyCards), como a spec provou (D-E5).
/// </summary>
public sealed class EnergyRefacaoGuardTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static readonly XNamespace Xaml =
        "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace X =
        "http://schemas.microsoft.com/winfx/2006/xaml";

    [Fact]
    public void CardTemplate_SeloVazioColapsa()
    {
        var doc = XDocument.Load(Path.Combine(Raiz, "Theme.xaml"));
        var template = doc.Descendants(Xaml + "DataTemplate")
            .Single(t => (string?)t.Attribute(X + "Key") == "CardTemplate");
        // O Border do selo é o ancestral Border do TextBlock de VerdictText.
        var text = template.Descendants(Xaml + "TextBlock")
            .Single(tb => (string?)tb.Attribute("Text") == "{Binding VerdictText}");
        var border = text.Ancestors(Xaml + "Border").First();
        var triggers = border
            .Element(Xaml + "Border.Style")!
            .Element(Xaml + "Style")!
            .Element(Xaml + "Style.Triggers")!
            .Elements(Xaml + "DataTrigger").ToList();
        var doSelo = triggers.SingleOrDefault(tr =>
            ((string?)tr.Attribute("Binding") ?? "").Contains("VerdictText")
            && (string?)tr.Attribute("Value") == "");
        Assert.NotNull(doSelo);
        var setter = doSelo!.Elements(Xaml + "Setter").Single();
        Assert.Equal("Visibility", (string?)setter.Attribute("Property"));
        Assert.Equal("Collapsed", (string?)setter.Attribute("Value"));
    }

    [Fact]
    public void CardTemplate_ReferenciadoUmaUnicaVez()
    {
        string janela = File.ReadAllText(Path.Combine(Raiz, "MainWindow.xaml"));
        int usos = janela.Split("{StaticResource CardTemplate}").Length - 1;
        Assert.Equal(1, usos);
        Assert.Contains("x:Name=\"EnergyCards\"", janela);
    }
}
