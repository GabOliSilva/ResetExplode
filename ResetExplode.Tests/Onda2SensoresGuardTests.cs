using System.Xml.Linq;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Onda 2, PR1 (páginas densas: Sensores — Direção A): o cartão
/// único de sensor (SensorCardTemplate, reusado pelas Leituras ao
/// vivo de Componentes — uma anatomia só) sobe ao degrau da
/// escala: valor em 34 SemiBold na família Text (o mesmo degrau
/// dos valores-herói da Visão geral na Onda 1) e a altura do
/// cartão cresce os 8 px da linha do valor (164 → 172), com as
/// zonas reservadas (nome em 2 linhas, detalhe, rodapé) intactas.
/// </summary>
public sealed class Onda2SensoresGuardTests
{
    private static readonly XNamespace Xaml =
        "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace X =
        "http://schemas.microsoft.com/winfx/2006/xaml";

    private static XElement Cartao()
    {
        var doc = XDocument.Load(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "MainWindow.xaml"));
        return doc.Descendants(Xaml + "DataTemplate")
            .Single(e => e.Attribute(X + "Key")?.Value == "SensorCardTemplate");
    }

    [Fact]
    public void Valor_DoCartaoNoDegrau34DaDirecaoA()
    {
        var valor = Cartao().Descendants(Xaml + "TextBlock")
            .Single(e => e.Attribute("Text")?.Value == "{Binding Value}");
        Assert.Equal("34", valor.Attribute("FontSize")?.Value);
        Assert.Contains("Text", valor.Attribute("FontFamily")?.Value ?? "");
        Assert.DoesNotContain("Mono", valor.Attribute("FontFamily")?.Value ?? "");
    }

    [Fact]
    public void Cartao_Altura172ComAsZonasReservadas()
    {
        var cartao = Cartao();
        var borda = cartao.Element(Xaml + "Border")!;
        Assert.Equal("172", borda.Attribute("Height")?.Value);
        var nome = cartao.Descendants(Xaml + "TextBlock")
            .Single(e => e.Attribute("Text")?.Value == "{Binding DisplayName}");
        Assert.Equal("37", nome.Attribute("MaxHeight")?.Value);
        var rodape = cartao.Descendants(Xaml + "TextBlock")
            .Single(e => e.Attribute(X + "Name")?.Value == "RangeText");
        Assert.Equal("13", rodape.Attribute("FontSize")?.Value);
    }
}
