using System.Globalization;
using System.Xml.Linq;
using LibreHardwareMonitor.Hardware;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Rodízio de 2026-12-23, defeito 2 (espaço espúrio antes da
/// vírgula decimal): nas capturas do Gabriel, os valores de
/// carga dos cartões de sensor saíam "7 ,9%", "10 ,2%",
/// "20 ,3%", enquanto o rodapé do mesmo cartão saía certo
/// ("26,4"). A investigação separou as camadas:
///  - a STRING sempre esteve certa: SensorRow.Format monta
///    "7,9%" em pt-BR, sem espaço (fato 2, verde antes e
///    depois — trava contra "corrigir" a string);
///  - o espaço nasce na RENDERIZAÇÃO: o valor-herói do
///    SensorCardTemplate (modelo único das páginas Sensores e
///    Componentes) usa a fonte Mono (JetBrains Mono embutida),
///    em que TODOS os glifos têm o mesmo avanço (600/1000 em)
///    e a tinta da vírgula ocupa só o meio da célula
///    (xMin 200–xMax 380): a vírgula flutua destacada entre
///    dois vazios e lê-se um espaço antes dela. Na fonte
///    Text (Inter), a vírgula tem avanço proporcional
///    (0,319 em) e tinta encostada no dígito — como no rodapé
///    do próprio cartão, que sempre saiu certo.
/// A guarda mora na camada do defeito: o XAML do cartão.
/// </summary>
public sealed class RodizioFonteValorGuardTests : IDisposable
{
    private readonly CultureInfo _previous = CultureInfo.CurrentCulture;

    public RodizioFonteValorGuardTests() =>
        CultureInfo.CurrentCulture = new CultureInfo("pt-BR");

    public void Dispose() => CultureInfo.CurrentCulture = _previous;

    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static readonly XNamespace Xaml =
        "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace X =
        "http://schemas.microsoft.com/winfx/2006/xaml";

    private static XElement CartaoDeSensor()
    {
        var janela = XDocument.Load(Path.Combine(Raiz, "MainWindow.xaml"));
        return janela.Descendants(Xaml + "DataTemplate")
            .Single(e => e.Attribute(X + "Key")?.Value
                == "SensorCardTemplate");
    }

    [Fact]
    public void ValorHeroiDoCartaoDeSensor_NaoUsaFonteMono()
    {
        var valor = CartaoDeSensor()
            .Descendants(Xaml + "TextBlock")
            .Single(e => e.Attribute("Text")?.Value == "{Binding Value}");
        string fonte = valor.Attribute("FontFamily")?.Value ?? "";
        Assert.Contains("Text", fonte);
        Assert.DoesNotContain("Mono", fonte);
        // O degrau era 28 neste rodízio; a Onda 2 (páginas
        // densas) subiu o valor ao degrau 34 da Direção A. A
        // guarda aqui é da família: Text, nunca Mono.
        Assert.Equal("34", valor.Attribute("FontSize")?.Value);
    }

    [Fact]
    public void StringDoValor_PtBrSemEspacoAntesDaVirgula()
    {
        var row = new SensorRow { Type = SensorType.Load };
        row.Update(7.9f, 0f, 26.4f);
        Assert.Equal("7,9%", row.Value);
        Assert.Equal("7,9", SensorRow.FormatRange(7.9f, SensorType.Load));
    }
}
