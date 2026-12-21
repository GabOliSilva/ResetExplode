using System.Globalization;
using System.Xml.Linq;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Escala tipográfica da repaginação "Azul Sinal" (design system aprovado
/// por Gabriel em 2026-12-18, files/design-elite/02-design-system.md §1.4):
/// corpo 14, secundário 13, rótulo 12 — nada de texto abaixo de 12 px nos
/// estilos do tema. Tamanhos inline das telas entram nas frentes por tela;
/// esta guarda cobre a fundação (Theme.xaml), que todas as telas herdam.
/// A única exceção é glifo de fonte de ícones (CaptionButton usa a fonte
/// Icons: o número é tamanho de desenho, não de texto).
/// </summary>
public sealed class TypographyScaleTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2006/xaml";

    private static XDocument Tema() => XDocument.Load(Path.Combine(Raiz, "Theme.xaml"));

    private static XElement Estilo(XDocument tema, string chave) =>
        tema.Descendants(Xaml + "Style")
            .Single(e => e.Attribute(X + "Key")?.Value == chave);

    private static XElement EstiloPadrao(XDocument tema, string tipo) =>
        tema.Descendants(Xaml + "Style")
            .Single(e => e.Attribute(X + "Key") is null
                      && e.Attribute("TargetType")?.Value == tipo);

    private static double Fonte(XElement estilo) =>
        double.Parse(
            estilo.Elements(Xaml + "Setter")
                .Single(e => e.Attribute("Property")?.Value == "FontSize")
                .Attribute("Value")!.Value,
            CultureInfo.InvariantCulture);

    [Theory]
    [InlineData("Body", 14)]          // corpo
    [InlineData("Sub", 13)]           // secundário
    [InlineData("Label", 12)]         // rótulo
    [InlineData("Eyebrow", 12)]
    [InlineData("Caption", 12)]
    [InlineData("StatusOk", 12)]
    [InlineData("StatusWarning", 12)]
    [InlineData("NavHeader", 12)]
    [InlineData("NavGroup", 12)]
    [InlineData("Chip", 12)]
    [InlineData("PrimaryButton", 13.5)] // Frente 0 (fila D4 §4.3): primário em 13,5/550, exceção exata amarrada no Frente0FundacaoTests
    [InlineData("NavItem", 14)]
    [InlineData("TopTab", 14)]
    public void EstiloDeTexto_RespeitaAEscalaAprovada(string chave, double minimo)
    {
        Assert.True(Fonte(Estilo(Tema(), chave)) >= minimo, chave);
    }

    [Theory]
    [InlineData("CheckBox")]
    [InlineData("DataGrid")]
    public void EstiloPadraoDeTexto_TemTamanhoDeCorpo(string tipo)
    {
        Assert.True(Fonte(EstiloPadrao(Tema(), tipo)) >= 14, tipo);
    }

    [Theory]
    [InlineData("TextBox")]
    [InlineData("PasswordBox")]
    public void EstiloPadraoDeCampo_TemFonte13e5DaGramaticaDeCampo(string tipo)
    {
        // Frente 0 (fila D4 §4.8, Onda Excelência Visual): campo de
        // texto mede 13,5 na referência — exceção EXATA e nomeada ao
        // piso de corpo, amarrada por igualdade (forma mais forte
        // que o >= 14 antigo neste ponto: descer ou subir reprova).
        // O piso genérico de leitura e o mínimo de 12 não mudam.
        Assert.Equal(13.5, Fonte(EstiloPadrao(Tema(), tipo)));
    }

    [Fact]
    public void CabecalhoDeTabela_RespeitaOPisoDeRotulo()
    {
        Assert.True(Fonte(EstiloPadrao(Tema(), "DataGridColumnHeader")) >= 12);
    }

    [Fact]
    public void NenhumEstiloDeTexto_FicaAbaixoDe12()
    {
        foreach (XElement estilo in Tema().Descendants(Xaml + "Style"))
        {
            bool ehGlifoDeIcone = estilo.Elements(Xaml + "Setter")
                .Any(e => e.Attribute("Property")?.Value == "FontFamily"
                       && (e.Attribute("Value")?.Value.Contains("Icons") ?? false));
            if (ehGlifoDeIcone) continue;
            foreach (XElement setter in estilo.Elements(Xaml + "Setter")
                         .Where(e => e.Attribute("Property")?.Value == "FontSize"))
            {
                double valor = double.Parse(setter.Attribute("Value")!.Value, CultureInfo.InvariantCulture);
                Assert.True(valor >= 12,
                    $"FontSize {valor} no estilo {estilo.Attribute(X + "Key")?.Value ?? estilo.Attribute("TargetType")?.Value}");
            }
        }
    }

    [Fact]
    public void CartaoPadrao_SemTextoAbaixoDe12()
    {
        XElement cartao = Tema().Descendants(Xaml + "DataTemplate")
            .Single(e => e.Attribute(X + "Key")?.Value == "CardTemplate");
        foreach (XElement bloco in cartao.Descendants(Xaml + "TextBlock"))
        {
            string? fonte = bloco.Attribute("FontSize")?.Value;
            if (fonte is null) continue; // herda o corpo da janela
            double valor = double.Parse(fonte, CultureInfo.InvariantCulture);
            Assert.True(valor >= 12, $"TextBlock do cartão com FontSize {valor}");
        }
    }
}
