using System.Xml.Linq;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Guarda da frente D3a da Onda Excelência Visual (2026-12-20):
/// fundação de NITIDEZ — preservar o ClearType (Pesquisa B,
/// pesquisa-b-nitidez-dpi.md, A4/A6.2/A6.3/A6.4).
///
/// O defeito provado: DropShadowEffect sobre contêiner com texto
/// desliga o ClearType de toda a subárvore (heurística documentada
/// da Microsoft). Os três contêineres com texto que tinham sombra
/// própria — Sidebar (toda a navegação), PageSearchPanel (Ctrl+K)
/// e DashVerdictCard (veredito da Visão geral) — renderizavam em
/// antialiasing grayscale, o modo mais borrado em fonte pequena.
///
/// A correção: a sombra de cada um vive num Border IRMÃO sem
/// filhos de conteúdo (SidebarShadow, PageSearchPanelShadow e
/// DashVerdictCardShadow), com os mesmos parâmetros de sombra de
/// antes, e o contêiner com texto fica sem Effect. A raiz da
/// MainWindow fixa TextRenderingMode="ClearType" (imuniza contra
/// máquina com ClearType desligado no Windows) e
/// BitmapScalingMode="HighQuality" (ícones/imagens de UI em
/// escala fracionária); a exceção intencional da cena de
/// simulação (NearestNeighbor) segue explícita e local.
/// NÃO verificado aqui: o efeito visual real — só o rodízio de
/// Gabriel com captura em 100%/125% prova a nitidez percebida.
/// </summary>
public sealed class NitidezGuardTests
{
    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2006/xaml";

    private static XDocument Janela() =>
        XDocument.Load(Path.Combine(GuardasContencaoTests.RaizPublica(), "MainWindow.xaml"));

    private static XElement PorNome(XDocument doc, string nome) =>
        doc.Descendants().Single(e => (string?)e.Attribute(X + "Name") == nome);

    private static void AfirmaSemEffect(XContainer raiz, string nome)
    {
        XElement alvo = raiz.Descendants()
            .Single(e => (string?)e.Attribute(X + "Name") == nome);
        Assert.False(alvo.Descendants(Xaml + "Border.Effect").Any(),
            $"{nome}: Effect voltou ao contêiner com texto e desliga o ClearType (D3a)");
        Assert.False(alvo.Descendants(Xaml + "DropShadowEffect").Any(),
            $"{nome}: DropShadowEffect dentro do contêiner com texto (D3a)");
    }

    private static void AfirmaSombraIrma(XDocument doc, string nomeSombra, string blurEsperado)
    {
        XElement sombra = PorNome(doc, nomeSombra);
        Assert.Equal("Border", sombra.Name.LocalName);
        Assert.Equal("False", (string?)sombra.Attribute("IsHitTestVisible"));
        // Sem filhos de conteúdo: só o Border.Effect da sombra.
        XElement[] filhos = sombra.Elements().ToArray();
        Assert.Single(filhos);
        Assert.Equal("Border.Effect", filhos[0].Name.LocalName);
        XElement efeito = filhos[0].Elements(Xaml + "DropShadowEffect").Single();
        Assert.Equal(blurEsperado, (string?)efeito.Attribute("BlurRadius"));
    }

    [Fact]
    public void ConteineresComTexto_SemEffect()
    {
        XDocument doc = Janela();
        var raiz = new XDocument(doc);
        foreach (string nome in new[] { "Sidebar", "PageSearchPanel", "DashVerdictCard" })
            AfirmaSemEffect(raiz, nome);
    }

    [Fact]
    public void Plantado_EffectNoConteinerComTexto_EhReprovado()
    {
        // Plantado: a forma ANTIGA (sombra no próprio contêiner com
        // texto). A mesma afirmação aplicada ao XAML real TEM que
        // reprovar este trecho — se passar, a guarda ficou cega.
        const string plantado = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
              <Border x:Name="Sidebar">
                <Border.Effect>
                  <DropShadowEffect BlurRadius="28"/>
                </Border.Effect>
                <TextBlock Text="Navegação"/>
              </Border>
            </Window>
            """;
        XDocument doc = XDocument.Parse(plantado);
        Assert.ThrowsAny<Xunit.Sdk.XunitException>(() => AfirmaSemEffect(new XDocument(doc), "Sidebar"));
    }

    [Fact]
    public void Sombras_VivemEmIrmaosSemFilhosComOsMesmosParametros()
    {
        XDocument doc = Janela();
        AfirmaSombraIrma(doc, "SidebarShadow", "28");
        AfirmaSombraIrma(doc, "PageSearchPanelShadow", "48");
        AfirmaSombraIrma(doc, "DashVerdictCardShadow", "24");
    }

    [Fact]
    public void SombraDaPaleta_EspelhaPainelEAtrasDele()
    {
        XDocument doc = Janela();
        XElement sombra = PorNome(doc, "PageSearchPanelShadow");
        XElement painel = PorNome(doc, "PageSearchPanel");
        int zSombra = int.Parse((string)sombra.Attribute("Panel.ZIndex")!);
        int zPainel = int.Parse((string)painel.Attribute("Panel.ZIndex")!);
        Assert.True(zSombra < zPainel, $"sombra ({zSombra}) deve ficar atrás do painel ({zPainel})");
        Assert.Contains("ElementName=PageSearchPanel", (string?)sombra.Attribute("Visibility") ?? "");
        Assert.Contains("ElementName=PageSearchPanel", (string?)sombra.Attribute("Height") ?? "");
    }

    [Fact]
    public void Raiz_FixaClearTypeEBitmapHighQuality()
    {
        XElement raiz = Janela().Root!;
        Assert.Equal("ClearType", (string?)raiz.Attribute("TextOptions.TextRenderingMode"));
        Assert.Equal("Display", (string?)raiz.Attribute("TextOptions.TextFormattingMode"));
        Assert.Equal("HighQuality", (string?)raiz.Attribute("RenderOptions.BitmapScalingMode"));
    }

    [Fact]
    public void ExcecaoDaSimulacao_NearestNeighborSegueLocal()
    {
        XElement sim = PorNome(Janela(), "SimImage");
        Assert.Equal("NearestNeighbor", (string?)sim.Attribute("RenderOptions.BitmapScalingMode"));
    }
}
