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
        AfirmaSombraIrma(doc, "DashVerdictCardShadow", "44"); // 44/18 da ficha 1 §2 (frente Visão geral); era 24/8, o herói "chapado" da ficha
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

    // (a) [re-escopo D3a] Todo TTF embutido tem as tabelas de hinting fpgm e cvt.
    [Fact]
    public void FontesEmbutidas_TemHintingFpgmECvt()
    {
        string pasta = Path.Combine(GuardasContencaoTests.RaizPublica(), "Fonts");
        string[] arquivos = Directory.GetFiles(pasta, "*.ttf");
        Assert.True(arquivos.Length >= 7,
            $"esperava ao menos 7 TTFs embutidos, achei {arquivos.Length}");
        foreach (string arquivo in arquivos)
        {
            byte[] b = File.ReadAllBytes(arquivo);
            var tabelas = new HashSet<string>(StringComparer.Ordinal);
            int num = (b[4] << 8) | b[5];
            for (int i = 0; i < num; i++)
            {
                int rec = 12 + i * 16;
                tabelas.Add(System.Text.Encoding.ASCII.GetString(b, rec, 4));
            }
            string nome = Path.GetFileName(arquivo);
            Assert.True(tabelas.Contains("fpgm"),
                $"{nome} sem tabela fpgm (fonte sem hinting TrueType)");
            Assert.True(tabelas.Contains("cvt "),
                $"{nome} sem tabela cvt (fonte sem hinting TrueType)");
        }
    }

    // (d) [re-escopo D3a] LineHeight nos estilos de leitura do tema.
    [Theory]
    [InlineData("Label", "16")]
    [InlineData("Sub", "20")]
    [InlineData("Chip", "18")]
    public void Tema_LineHeightNosEstilos(string estilo, string esperado)
    {
        string tema = File.ReadAllText(Path.Combine(GuardasContencaoTests.RaizPublica(), "Theme.xaml"));
        int ini = tema.IndexOf($"x:Key=\"{estilo}\"", StringComparison.Ordinal);
        Assert.True(ini >= 0, $"estilo {estilo} não encontrado");
        int fim = tema.IndexOf("</Style>", ini, StringComparison.Ordinal);
        string bloco = tema.Substring(ini, fim - ini);
        // Label/Sub miram TextBlock (LineHeight direto); o Chip mira
        // RadioButton e usa a forma anexada TextBlock.LineHeight.
        Assert.Contains("LineHeight", bloco, StringComparison.Ordinal);
        Assert.Contains($"Value=\"{esperado}\"", bloco, StringComparison.Ordinal);
    }

    // (e) [re-escopo D3a] O manifesto continua declarando PerMonitorV2 (não mexer, só guardar).
    [Fact]
    public void Manifesto_ContinuaPerMonitorV2()
    {
        string manifesto = File.ReadAllText(Path.Combine(GuardasContencaoTests.RaizPublica(), "app.manifest"));
        Assert.Contains("PerMonitorV2", manifesto, StringComparison.Ordinal);
        string csproj = File.ReadAllText(
            Path.Combine(GuardasContencaoTests.RaizPublica(), "ResetExplode.csproj"));
        Assert.Contains("ApplicationManifest", csproj, StringComparison.Ordinal);
    }
}
