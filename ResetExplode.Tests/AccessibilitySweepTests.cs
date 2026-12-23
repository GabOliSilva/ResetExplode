using System.Xml.Linq;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// MF-ACESSIBILIDADE-VARREDURA: a guarda de acessibilidade deixa a lista
/// fixa de nomes e passa a varrer TODOS os controles interativos do
/// MainWindow.xaml. Um controle interativo tem nome acessível quando
/// declara AutomationProperties.Name, quando o Content é texto com
/// letra/dígito (o WPF deriva o nome dele) ou quando um TextBlock
/// descendente traz esse texto. Glifo sozinho não conta como nome:
/// é o caso dos botões só com ícone, que precisam do nome explícito.
/// </summary>
public sealed class AccessibilitySweepTests
{
    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2006/xaml";

    private static readonly HashSet<string> Interactive = new(StringComparer.Ordinal)
    {
        "Button", "ToggleButton", "CheckBox", "RadioButton", "Slider",
        "TextBox", "PasswordBox", "ComboBox", "ListBox",
    };

    private static bool HasWord(string? text) =>
        !string.IsNullOrWhiteSpace(text) && text.Any(char.IsLetterOrDigit);

    /// <summary>Controles interativos sem nome acessível, identificados
    /// pelo x:Name quando existe, senão pelo tipo e posição no documento.</summary>
    internal static List<string> FindUnnamed(XDocument doc)
    {
        var unnamed = new List<string>();
        int index = 0;
        foreach (XElement element in doc.Descendants())
        {
            string kind = element.Name.LocalName;
            if (!Interactive.Contains(kind)) continue;
            index++;
            if (HasWord((string?)element.Attribute("AutomationProperties.Name"))) continue;
            if (HasWord((string?)element.Attribute("Content"))) continue;
            bool hasText = element.Descendants(Xaml + "TextBlock")
                .Any(t => HasWord((string?)t.Attribute("Text")));
            if (hasText) continue;
            string id = (string?)element.Attribute(X + "Name") ?? $"{kind}#{index}";
            unnamed.Add(id);
        }
        return unnamed;
    }

    [Fact]
    public void Varredura_MainWindow_SemControleInterativoMudo()
    {
        XDocument main = XDocument.Load(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "MainWindow.xaml"));
        Assert.True(FindUnnamed(main).Count == 0,
            "Controles interativos sem nome acessível: " +
            string.Join(", ", FindUnnamed(main)));
    }

    [Fact]
    public void Varredura_MutanteSemNomeNemTexto_EhDetectado()
    {
        const string mutant =
            "<Window xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" " +
            "xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\">" +
            "<StackPanel>" +
            "<Button x:Name=\"BtnNovoMudo\"/>" +
            "<Button x:Name=\"BtnComTexto\" Content=\"Aplicar\"/>" +
            "<Button x:Name=\"BtnSoGlifo\"><TextBlock Text=\"&#xE711;\"/></Button>" +
            "<Slider x:Name=\"SliderNomeado\" AutomationProperties.Name=\"Brilho\"/>" +
            "</StackPanel></Window>";
        var unnamed = FindUnnamed(XDocument.Parse(mutant));
        Assert.Contains("BtnNovoMudo", unnamed);
        Assert.Contains("BtnSoGlifo", unnamed);
        Assert.DoesNotContain("BtnComTexto", unnamed);
        Assert.DoesNotContain("SliderNomeado", unnamed);
    }
}
