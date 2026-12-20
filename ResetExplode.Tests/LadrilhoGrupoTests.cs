using System.Xml.Linq;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Guarda do pacote transversal T7 (auditoria visual 2026-12-20, com as
/// decisões da Coordenação da Onda Força Total, que prevalecem sobre a
/// leitura literal da spec): o cabeçalho de cada grupo da lateral ganha
/// um ladrilho colorido SEMPRE visível — recolhido ou expandido — porque
/// os grupos nascem recolhidos e a primeira vista da lateral era uma
/// lista de textos cinza, sem âncora visual.
///
/// DECISÃO DA COORDENAÇÃO (substitui as cores de mockup da spec, que a
/// conferência confere-t6-t7.md provou não baterem com nenhum item de
/// dois grupos): a cor do ladrilho de cada grupo é o degradê do
/// ITEM-LÍDER do grupo — o primeiro destino dele na lateral, com o seu
/// NavTile real — e o glifo é o glifo desse mesmo destino, lido do XAML
/// real. Nenhuma cor nova, nenhum glifo inventado: a cor do cabeçalho
/// corresponde sempre a um destino real do grupo. A tabela desta guarda
/// é o espelho da tabela registrada no corpo da PR da frente:
///
///   MEU PC     (GrpExplode) → Minha máquina (NavTileSystem)  #5E5CE6→#3634C9  U+E7F8
///   JOGOS      (GrpGames)   → Biblioteca    (NavTileLauncher) #BF5AF2→#8E2DE2  U+E8F1
///   DESEMPENHO (GrpPerf)    → Benchmark     (NavTileBench)    #FFD60A→#E0A800  U+E8B9
///   CUIDADOS   (GrpTools)   → Relatório     (NavTileReport)   #AC8E68→#7D5F36  U+E8A5
///   AVANÇADO   (GrpMaker)   → Integração    (NavTileInteg)    #4FE3C1→#0E9F87  U+E790
///
/// Construção: o ladrilho mora no TEMPLATE do NavGroup (Border 18×18,
/// raio 5, glifo branco em fonte Icons) — é do cabeçalho, não do painel
/// de itens, então nenhum estado de recolhimento o esconde. O degradê e
/// o glifo chegam ao template pelo Background/Tag do ToggleButton,
/// declarados nos cinco estilos nomeados NavGroup&lt;Grupo&gt;, BasedOn
/// no NavGroup — o mesmo padrão de família do NavTile/NavTile&lt;Destino&gt;.
/// A mecânica não muda: chevron, texto, IsChecked e a visibilidade dos
/// painéis Grp…Items seguem exatamente como estavam, e o DataTrigger do
/// NavTile ativo (#40FFFFFF, que reproduz o mockup aprovado) NÃO é
/// tocado. No modo Low os cabeçalhos seguem escondidos pelo código —
/// nada muda lá.
/// </summary>
public sealed class LadrilhoGrupoTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static readonly XNamespace XamlNs =
        "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace XNs =
        "http://schemas.microsoft.com/winfx/2006/xaml";

    /// <summary>
    /// Tabela da frente: cabeçalho (x:Name e Content), estilo de grupo,
    /// estilo NavTile do item-líder, as duas cores do degradê e o glifo.
    /// </summary>
    private static readonly (string Cabecalho, string Conteudo,
        string EstiloGrupo, string EstiloLider, string Cor0, string Cor1,
        string Glifo)[] Grupos =
    {
        ("GrpExplode", "MEU PC", "NavGroupExplode", "NavTileSystem",
            "#5E5CE6", "#3634C9", "\uE7F8"),
        ("GrpGames", "JOGOS", "NavGroupGames", "NavTileLauncher",
            "#BF5AF2", "#8E2DE2", "\uE8F1"),
        ("GrpPerf", "DESEMPENHO", "NavGroupPerf", "NavTileBench",
            "#FFD60A", "#E0A800", "\uE8B9"),
        ("GrpTools", "CUIDADOS", "NavGroupTools", "NavTileReport",
            "#AC8E68", "#7D5F36", "\uE8A5"),
        ("GrpMaker", "AVANÇADO", "NavGroupMaker", "NavTileInteg",
            "#4FE3C1", "#0E9F87", "\uE790"),
    };

    private static XDocument Tema() => XDocument.Load(
        Path.Combine(Raiz, "Theme.xaml"));

    private static XDocument Janela() => XDocument.Load(
        Path.Combine(Raiz, "MainWindow.xaml"));

    internal static XElement Estilo(XDocument tema, string chave) =>
        tema.Descendants(XamlNs + "Style").Single(e =>
            e.Attribute(XNs + "Key")?.Value == chave);

    /// <summary>As duas cores do degradê declarado no Background do estilo.</summary>
    internal static List<string> CoresDoDegrade(XElement estilo) =>
        estilo.Descendants(XamlNs + "GradientStop")
            .Select(g => g.Attribute("Color")?.Value ?? "")
            .ToList();

    internal static XElement? LadrilhoDoTemplate(XDocument tema)
    {
        XElement grupo = Estilo(tema, "NavGroup");
        return grupo.Descendants(XamlNs + "Border").FirstOrDefault(b =>
            b.Attribute(XNs + "Name")?.Value == "grpTile");
    }

    /// <summary>
    /// Verdadeiro quando o template do NavGroup contém o ladrilho do
    /// cabeçalho nas medidas e ligações da frente, FORA de qualquer
    /// painel recolhível: o ladrilho é descendente direto do DockPanel
    /// do template (ao lado do ContentPresenter), sem Visibility própria
    /// nem de ancestral dentro do template — recolher o grupo esconde o
    /// painel de itens da janela, nunca o template do cabeçalho.
    /// </summary>
    internal static bool LadrilhoDoCabecalhoOk(XDocument tema)
    {
        XElement? ladrilho = LadrilhoDoTemplate(tema);
        if (ladrilho is null)
            return false;
        if (ladrilho.Attribute("Width")?.Value != "18"
            || ladrilho.Attribute("Height")?.Value != "18"
            || ladrilho.Attribute("CornerRadius")?.Value != "5"
            || ladrilho.Attribute("Background")?.Value
                != "{TemplateBinding Background}")
            return false;
        // Fora de painel recolhível: nenhum ancestral dentro do
        // template declara Visibility, e o pai é o DockPanel do
        // cabeçalho (o mesmo do ContentPresenter do texto do grupo).
        if (ladrilho.Ancestors().Any(a =>
                a.Attribute("Visibility") is not null))
            return false;
        XElement? painel = ladrilho.Parent;
        if (painel is null || painel.Name != XamlNs + "DockPanel")
            return false;
        if (!painel.Elements(XamlNs + "ContentPresenter").Any())
            return false;
        XElement? glifo = ladrilho.Elements(XamlNs + "TextBlock")
            .FirstOrDefault(e =>
                e.Attribute(XNs + "Name")?.Value == "grpGlyph");
        return glifo is not null
            && glifo.Attribute("Text")?.Value == "{TemplateBinding Tag}"
            && glifo.Attribute("FontFamily")?.Value
                == "{StaticResource Icons}"
            && glifo.Attribute("Foreground")?.Value == "#FFFFFF";
    }

    /// <summary>
    /// Verdadeiro quando o estilo de grupo nomeado existe, é BasedOn no
    /// NavGroup e carrega o degradê e o glifo esperados da tabela.
    /// </summary>
    internal static bool EstiloDeGrupoOk(XDocument tema,
        (string Cabecalho, string Conteudo, string EstiloGrupo,
            string EstiloLider, string Cor0, string Cor1, string Glifo)
            grupo)
    {
        XElement? estilo = tema.Descendants(XamlNs + "Style")
            .FirstOrDefault(e =>
                e.Attribute(XNs + "Key")?.Value == grupo.EstiloGrupo);
        if (estilo is null)
            return false;
        if (estilo.Attribute("BasedOn")?.Value
                != "{StaticResource NavGroup}")
            return false;
        if (!CoresDoDegrade(estilo)
                .SequenceEqual(new[] { grupo.Cor0, grupo.Cor1 }))
            return false;
        XElement? tag = estilo.Elements(XamlNs + "Setter").FirstOrDefault(
            s => s.Attribute("Property")?.Value == "Tag");
        return tag?.Attribute("Value")?.Value == grupo.Glifo;
    }

    [Fact]
    public void TemplateNavGroup_ContemLadrilhoDoCabecalho()
    {
        Assert.True(LadrilhoDoCabecalhoOk(Tema()),
            "O template do NavGroup precisa do ladrilho do cabeçalho "
            + "(Border grpTile 18×18, raio 5, Background por "
            + "TemplateBinding, glifo grpGlyph branco em Icons por "
            + "TemplateBinding Tag), fora de qualquer painel recolhível.");
    }

    [Fact]
    public void CincoEstilosDeGrupo_CarregamDegradeEGlifoDaTabela()
    {
        XDocument tema = Tema();
        var falhos = Grupos.Where(g => !EstiloDeGrupoOk(tema, g))
            .Select(g => g.EstiloGrupo).ToList();
        Assert.True(falhos.Count == 0,
            "Estilos de grupo fora da tabela (ausente, sem BasedOn no "
            + "NavGroup, degradê ou glifo divergente): "
            + string.Join(", ", falhos));
    }

    [Fact]
    public void DegradeEGlifoDeCadaGrupo_BatemComOItemLiderReal()
    {
        // A tabela não é decorativa: ela é conferida contra o código
        // real — o primeiro destino de cada painel Grp…Items na janela
        // (o item-líder), o NavTile dele no tema e o glifo dele na
        // lateral. Se um dia trocarem a ordem dos itens ou a cor de um
        // NavTile, esta guarda acusa e a tabela se atualiza junto.
        XDocument tema = Tema();
        XDocument janela = Janela();
        foreach (var grupo in Grupos)
        {
            XElement painel = janela.Descendants(XamlNs + "StackPanel")
                .Single(e => e.Attribute(XNs + "Name")?.Value
                    == grupo.Cabecalho + "Items");
            XElement lider = painel.Elements(XamlNs + "RadioButton")
                .First();
            XElement borda = lider.Descendants(XamlNs + "Border")
                .First();
            Assert.Equal($"{{StaticResource {grupo.EstiloLider}}}",
                borda.Attribute("Style")?.Value);
            XElement glifoLider = borda.Elements(XamlNs + "TextBlock")
                .First();
            Assert.Equal(grupo.Glifo,
                glifoLider.Attribute("Text")?.Value);
            Assert.Equal(new[] { grupo.Cor0, grupo.Cor1 },
                CoresDoDegrade(Estilo(tema, grupo.EstiloLider)));
        }
    }

    [Fact]
    public void Cabecalhos_UsamOEstiloDoGrupoEMecanicaIntacta()
    {
        XDocument janela = Janela();
        foreach (var grupo in Grupos)
        {
            XElement cabecalho = janela
                .Descendants(XamlNs + "ToggleButton").Single(e =>
                    e.Attribute(XNs + "Name")?.Value == grupo.Cabecalho);
            Assert.Equal(grupo.Conteudo,
                cabecalho.Attribute("Content")?.Value);
            Assert.Equal($"{{StaticResource {grupo.EstiloGrupo}}}",
                cabecalho.Attribute("Style")?.Value);
            // Sem IsChecked declarado: os grupos seguem nascendo
            // recolhidos, como hoje — quem muda é a âncora visual.
            Assert.Null(cabecalho.Attribute("IsChecked"));
            XElement painel = janela.Descendants(XamlNs + "StackPanel")
                .Single(e => e.Attribute(XNs + "Name")?.Value
                    == grupo.Cabecalho + "Items");
            Assert.Equal(
                $"{{Binding IsChecked, ElementName={grupo.Cabecalho}, "
                + "Converter={StaticResource BoolVis}}",
                painel.Attribute("Visibility")?.Value);
        }
        // O ladrilho mora no tema (template), não na janela: nenhum
        // grpTile pode nascer dentro dos painéis recolhíveis.
        Assert.DoesNotContain(janela.Descendants(), e =>
            e.Attribute(XNs + "Name")?.Value == "grpTile");
    }

    [Fact]
    public void TemplateNavGroup_ChevronETriggerDeRecolherIntactos()
    {
        XElement grupo = Estilo(Tema(), "NavGroup");
        XElement chev = grupo.Descendants(XamlNs + "TextBlock").Single(
            e => e.Attribute(XNs + "Name")?.Value == "chev");
        Assert.Equal("\uE70D", chev.Attribute("Text")?.Value);
        XElement trigger = grupo.Descendants(XamlNs + "Trigger").Single(
            t => t.Attribute("Property")?.Value == "IsChecked"
                && t.Attribute("Value")?.Value == "True");
        Assert.Contains(trigger.Descendants(XamlNs + "Setter"), s =>
            s.Attribute("TargetName")?.Value == "chev");
    }

    [Fact]
    public void NavTile_TriggerDoItemAtivoNaoFoiTocado()
    {
        // Registro da spec e da conferência: o DataTrigger que troca o
        // degradê do item ativo por vidro #40FFFFFF reproduz o mockup
        // aprovado — não é defeito e esta frente não o toca.
        XElement navTile = Estilo(Tema(), "NavTile");
        bool trigger = navTile.Descendants(XamlNs + "DataTrigger").Any(
            t => t.Descendants(XamlNs + "SolidColorBrush").Any(b =>
                b.Attribute("Color")?.Value == "#40FFFFFF"));
        Assert.True(trigger,
            "O DataTrigger do NavTile ativo (#40FFFFFF) sumiu ou mudou.");
    }

    [Fact]
    public void Plantado_TemplateSemLadrilho_NaoPassa()
    {
        // Plantado em memória (nunca commitado no XAML real): o
        // template antigo, sem ladrilho, tem de nascer vermelho.
        const string plantado = """
            <ResourceDictionary xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                                xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
              <Style x:Key="NavGroup" TargetType="ToggleButton">
                <Setter Property="Template">
                  <Setter.Value>
                    <ControlTemplate TargetType="ToggleButton">
                      <Border x:Name="bg" Background="Transparent" Height="30">
                        <DockPanel Margin="12,0,6,0">
                          <TextBlock x:Name="chev" DockPanel.Dock="Right" Text="&#xE70D;"/>
                          <ContentPresenter VerticalAlignment="Center"/>
                        </DockPanel>
                      </Border>
                    </ControlTemplate>
                  </Setter.Value>
                </Setter>
              </Style>
            </ResourceDictionary>
            """;
        Assert.False(LadrilhoDoCabecalhoOk(XDocument.Parse(plantado)));
    }

    [Fact]
    public void Plantado_EstiloDeGrupoComCorOuGlifoTrocado_NaoPassa()
    {
        // Plantados em memória: degradê que não é o do líder e glifo
        // trocado têm de nascer vermelhos; o par certo passa.
        const string molde = """
            <ResourceDictionary xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                                xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
              <Style x:Key="NavGroupExplode" TargetType="ToggleButton" BasedOn="{StaticResource NavGroup}">
                <Setter Property="Background">
                  <Setter.Value>
                    <LinearGradientBrush StartPoint="0,0" EndPoint="1,1">
                      <GradientStop Color="COR0" Offset="0"/>
                      <GradientStop Color="COR1" Offset="1"/>
                    </LinearGradientBrush>
                  </Setter.Value>
                </Setter>
                <Setter Property="Tag" Value="GLIFO"/>
              </Style>
            </ResourceDictionary>
            """;
        var grupo = Grupos[0];
        string certo = molde.Replace("COR0", grupo.Cor0)
            .Replace("COR1", grupo.Cor1).Replace("GLIFO", grupo.Glifo);
        Assert.True(EstiloDeGrupoOk(XDocument.Parse(certo), grupo));
        string corTrocada = molde.Replace("COR0", "#30D158")
            .Replace("COR1", grupo.Cor1).Replace("GLIFO", grupo.Glifo);
        Assert.False(EstiloDeGrupoOk(
            XDocument.Parse(corTrocada), grupo));
        string glifoTrocado = molde.Replace("COR0", grupo.Cor0)
            .Replace("COR1", grupo.Cor1).Replace("GLIFO", "\uE713");
        Assert.False(EstiloDeGrupoOk(
            XDocument.Parse(glifoTrocado), grupo));
    }
}
