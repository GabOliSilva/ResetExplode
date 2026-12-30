using System.Xml.Linq;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Onda 2, correção do rodízio de 2026-12-29: no cartão do veredito
/// da Visão geral (que a recomposição da Onda 1 deixou na coluna
/// estreita de 1*), a fileira horizontal de ações estourava a
/// largura do cartão e o botão "Ver o que falta" aparecia cortado
/// ("Ver o que f") na tela real. As ações do veredito passam a
/// empilhar na vertical, cada botão na sua largura natural.
/// </summary>
public sealed class Onda2BotaoGuardTests
{
    private static readonly XNamespace Xaml =
        "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace X =
        "http://schemas.microsoft.com/winfx/2006/xaml";

    private static XElement PainelDeAcoes()
    {
        var doc = XDocument.Load(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "MainWindow.xaml"));
        var elevar = doc.Descendants(Xaml + "Button")
            .Single(e => e.Attribute(X + "Name")?.Value == "BtnDashElevate");
        return elevar.Parent!;
    }

    [Fact]
    public void Acoes_DoVereditoEmpilhamNaVertical()
    {
        Assert.Equal("Vertical",
            PainelDeAcoes().Attribute("Orientation")?.Value);
    }

    [Fact]
    public void Botoes_NaLarguraNaturalSemCorte()
    {
        var painel = PainelDeAcoes();
        var botoes = painel.Elements(Xaml + "Button").ToList();
        Assert.Equal(2, botoes.Count);
        Assert.All(botoes, b => Assert.Equal("Left",
            b.Attribute("HorizontalAlignment")?.Value));
        Assert.Contains(botoes, b =>
            b.Attribute("Content")?.Value == "Ver o que falta");
    }
}
