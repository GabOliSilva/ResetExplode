using System.Xml.Linq;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Guarda da casca da refação da Visão geral (D1/D1b, spec
/// batedor-visao-geral.md) — SUBSTITUI a guarda da frente T7
/// (#1229), que vigiava o ladrilho do cabeçalho de grupo.
///
/// REGRESSÃO CONSCIENTE DA T7 (registrada no corpo da PR da casca):
/// a T7 pôs um ladrilho colorido de 18 px e um chevron no cabeçalho
/// de cada grupo da lateral (template NavGroup + cinco estilos
/// NavGroup&lt;Grupo&gt; com o degradê/glifo do item-líder). O mockup
/// Mac APROVADO da refação (visao-geral-mac.html, lei visual da onda
/// — Gabriel, 2026-12-20 13:58: a referência Mac é a lei, com
/// regressão de frentes autorizada) usa cabeçalho de grupo como
/// RÓTULO PURO: texto discreto em caixa alta, sem ladrilho e sem
/// chevron. O mockup vence a spec da auditoria que originou a T7.
///
/// A nova régua que esta guarda vigia:
/// 1. O template NavGroup é rótulo puro: ContentPresenter direto no
///    Border do template, FontSize 12 (piso da casa; o mockup usa
///    11 — desvio nomeado na spec), Foreground Faint, SEM grpTile,
///    grpGlyph ou chev em nenhum descendente, e sem trigger de
///    IsChecked (ela só existia para girar o chevron). O foco de
///    teclado segue desenhado no Border (acessibilidade não regride).
/// 2. Os cinco estilos NavGroup&lt;Grupo&gt; da T7 NÃO existem mais:
///    só existiam para alimentar o ladrilho (Background/Tag); sem
///    ele, seriam estilos órfãos. Os cabeçalhos usam o NavGroup
///    direto, com o mesmo Content de sempre.
/// 3. Os ladrilhos dos ITENS (NavTile) seguem coloridos como no
///    mockup e o DataTrigger do ativo em vidro #40FFFFFF NÃO muda;
///    a guarda irmã da T7 sobre eles segue aqui, intacta. O TAMANHO
///    do item e do ladrilho é o passo 3 do D1 (fechado em PR
///    seguinte à casca, após o achado 1 da revisão da #1234):
///    item com 36 de altura e raio 9 local, ladrilho 24×24 com o
///    raio 7 mantido (o mockup pede 6,5 — diferença sub-pixel já
///    nomeada na spec); vigiado por TamanhosDaLateralOk abaixo.
/// A mecânica de recolher é a mesma (BoolVis sobre o IsChecked);
/// quem nasce diferente é o estado inicial — expandido — vigiado
/// por NavigationGroupsTests.Grupos_NascemExpandidos.
/// </summary>
public sealed class CabecalhoGrupoTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static readonly XNamespace XamlNs =
        "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace XNs =
        "http://schemas.microsoft.com/winfx/2006/xaml";

    /// <summary>Os cinco cabeçalhos: x:Name → Content (os mesmos da
    /// arquitetura aprovada em 2026-12-18; o reagrupamento do mockup
    /// é frente própria e NÃO entra nesta casca).</summary>
    private static readonly (string Cabecalho, string Conteudo)[] Grupos =
    {
        ("GrpExplode", "MEU PC"),
        ("GrpGames", "JOGOS"),
        ("GrpPerf", "DESEMPENHO"),
        ("GrpTools", "CUIDADOS"),
        ("GrpMaker", "AVANÇADO"),
    };

    /// <summary>Os estilos por grupo da T7, removidos com o ladrilho.</summary>
    private static readonly string[] EstilosDaT7 =
    {
        "NavGroupExplode", "NavGroupGames", "NavGroupPerf",
        "NavGroupTools", "NavGroupMaker",
    };

    private static XDocument Tema() => XDocument.Load(
        Path.Combine(Raiz, "Theme.xaml"));

    private static XDocument Janela() => XDocument.Load(
        Path.Combine(Raiz, "MainWindow.xaml"));

    internal static XElement Estilo(XDocument tema, string chave) =>
        tema.Descendants(XamlNs + "Style").Single(e =>
            e.Attribute(XNs + "Key")?.Value == chave);

    /// <summary>
    /// Verdadeiro quando o template do NavGroup é o rótulo puro da
    /// régua nova: nenhum grpTile/grpGlyph/chev entre os descendentes,
    /// ContentPresenter presente, nenhuma trigger de IsChecked e os
    /// setters de rótulo (Faint, 12, SemiBold) no estilo.
    /// </summary>
    internal static bool CabecalhoPuroOk(XDocument tema)
    {
        XElement? grupo = tema.Descendants(XamlNs + "Style")
            .FirstOrDefault(e =>
                e.Attribute(XNs + "Key")?.Value == "NavGroup");
        if (grupo is null)
            return false;
        var nomes = grupo.Descendants()
            .Select(e => e.Attribute(XNs + "Name")?.Value)
            .Where(n => n is not null).ToHashSet();
        if (nomes.Contains("grpTile") || nomes.Contains("grpGlyph")
            || nomes.Contains("chev"))
            return false;
        if (!grupo.Descendants(XamlNs + "ContentPresenter").Any())
            return false;
        if (grupo.Descendants(XamlNs + "Trigger").Any(t =>
                t.Attribute("Property")?.Value == "IsChecked"))
            return false;
        var setters = grupo.Elements(XamlNs + "Setter").ToList();
        bool fonte = setters.Any(s =>
            s.Attribute("Property")?.Value == "FontSize"
            && s.Attribute("Value")?.Value == "12");
        bool cor = setters.Any(s =>
            s.Attribute("Property")?.Value == "Foreground"
            && s.Attribute("Value")?.Value == "{DynamicResource Faint}");
        return fonte && cor;
    }

    /// <summary>Verdadeiro quando nenhum estilo NavGroup&lt;Grupo&gt;
    /// da T7 sobrevive no tema (órfão sem ladrilho para alimentar).</summary>
    internal static bool SemEstilosDaT7(XDocument tema)
    {
        var chaves = tema.Descendants(XamlNs + "Style")
            .Select(e => e.Attribute(XNs + "Key")?.Value)
            .Where(k => k is not null).ToHashSet();
        return !EstilosDaT7.Any(chaves.Contains);
    }

    [Fact]
    public void TemplateNavGroup_EhRotuloPuroSemLadrilhoNemChevron()
    {
        Assert.True(CabecalhoPuroOk(Tema()),
            "O template do NavGroup precisa ser rótulo puro (mockup "
            + "aprovado): sem grpTile/grpGlyph/chev, sem trigger de "
            + "IsChecked, ContentPresenter direto, FontSize 12 e "
            + "Foreground Faint.");
    }

    [Fact]
    public void EstilosDeGrupoDaT7_ForamRemovidosComOLadrilho()
    {
        Assert.True(SemEstilosDaT7(Tema()),
            "Os estilos NavGroup<Grupo> só existiam para o ladrilho "
            + "da T7: com ele fora, estilo sobrevivente é órfão.");
    }

    [Fact]
    public void Cabecalhos_UsamONavGroupDiretoEMecanicaIntacta()
    {
        XDocument janela = Janela();
        foreach ((string nome, string conteudo) in Grupos)
        {
            XElement cabecalho = janela
                .Descendants(XamlNs + "ToggleButton").Single(e =>
                    e.Attribute(XNs + "Name")?.Value == nome);
            Assert.Equal(conteudo,
                cabecalho.Attribute("Content")?.Value);
            Assert.Equal("{StaticResource NavGroup}",
                cabecalho.Attribute("Style")?.Value);
            XElement painel = janela.Descendants(XamlNs + "StackPanel")
                .Single(e => e.Attribute(XNs + "Name")?.Value
                    == nome + "Items");
            Assert.Equal(
                $"{{Binding IsChecked, ElementName={nome}, "
                + "Converter={StaticResource BoolVis}}",
                painel.Attribute("Visibility")?.Value);
        }
        // O ladrilho é dos ITENS, nunca do cabeçalho: nenhum grpTile
        // pode nascer na janela.
        Assert.DoesNotContain(janela.Descendants(), e =>
            e.Attribute(XNs + "Name")?.Value == "grpTile");
    }

    [Fact]
    public void NavTile_SemLavagemDoItemAtivo()
    {
        // Onda 0 PR3 (Direção A): o congelamento do D1 ("o que muda
        // no ladrilho é só o tamanho") valia para aquela frente. A
        // lavagem #40FFFFFF existia para o ladrilho respirar sobre
        // a pílula em degradê azul do item marcado; com a seleção
        // por elevação de superfície, a lavagem perde a razão e
        // sai — e não volta.
        XElement navTile = Estilo(Tema(), "NavTile");
        bool trigger = navTile.Descendants(XamlNs + "DataTrigger").Any(
            t => t.Descendants(XamlNs + "SolidColorBrush").Any(b =>
                b.Attribute("Color")?.Value == "#40FFFFFF"));
        Assert.False(trigger,
            "A lavagem #40FFFFFF do NavTile ativo voltou.");
    }

    /// <summary>
    /// Verdadeiro quando os tamanhos da lateral são os do passo 3
    /// do D1 (spec §3-D1 item 3; mockup .item/.tile): o Border do
    /// template do NavItem com Height 36 e CornerRadius 9 LOCAL
    /// (não o RadiusPanel de 12, que segue valendo para o resto do
    /// tema) e o NavTile com Width/Height 24 e o CornerRadius 7 de
    /// sempre (o mockup pede 6,5 no ladrilho — diferença sub-pixel
    /// nomeada na spec: manter 7). O glifo dentro do ladrilho já é
    /// FontSize 14 na janela, o valor do mockup: nada a acompanhar.
    /// </summary>
    internal static bool TamanhosDaLateralOk(XDocument tema)
    {
        XElement item = Estilo(tema, "NavItem");
        XElement? fundo = item.Descendants(XamlNs + "Border")
            .FirstOrDefault(b =>
                b.Attribute(XNs + "Name")?.Value == "bg");
        if (fundo is null)
            return false;
        if (fundo.Attribute("Height")?.Value != "36")
            return false;
        if (fundo.Attribute("CornerRadius")?.Value != "{StaticResource RadiusPeca9}") // MF-PELE-CONSUMO-TOKENS: raio 9 local pelo recurso RadiusPeca9
            return false;
        XElement tile = Estilo(tema, "NavTile");
        var setters = tile.Elements(XamlNs + "Setter").ToList();
        string? Valor(string propriedade) => setters
            .FirstOrDefault(s =>
                s.Attribute("Property")?.Value == propriedade)
            ?.Attribute("Value")?.Value;
        return Valor("Width") == "24" && Valor("Height") == "24"
            && Valor("CornerRadius") == "{StaticResource RadiusPeca7}"; // MF-PELE-CONSUMO-TOKENS: raio 7 pelo recurso RadiusPeca7
    }

    [Fact]
    public void Lateral_TamanhosDoPasso3DoD1_BatemComOMockup()
    {
        Assert.True(TamanhosDaLateralOk(Tema()),
            "Passo 3 do D1 (spec batedor-visao-geral.md): item da "
            + "lateral com Height 36 e CornerRadius 9 local no "
            + "template do NavItem, e NavTile 24×24 com raio 7 — "
            + "os valores do mockup aprovado (visao-geral-mac.html).");
    }

    [Fact]
    public void Plantado_ItemCom40ERaioDoPainel_NaoPassa()
    {
        // Plantado em memória: o item da lateral com a altura e o
        // raio de antes do passo 3 (40 e RadiusPanel=12) tem de
        // nascer vermelho; com 36 e raio 9 local, passa.
        Assert.True(TamanhosDaLateralOk(DocumentoTamanhos(
            "36", "{StaticResource RadiusPeca9}", "24")));
        Assert.False(TamanhosDaLateralOk(DocumentoTamanhos(
            "40", "{StaticResource RadiusPeca9}", "24")));
        Assert.False(TamanhosDaLateralOk(DocumentoTamanhos(
            "36", "{StaticResource RadiusPanel}", "24")));
    }

    [Fact]
    public void Plantado_LadrilhoDe26DeVolta_NaoPassa()
    {
        // Plantado em memória: o ladrilho do item de volta a 26×26
        // tem de nascer vermelho; em 24×24, passa.
        Assert.True(TamanhosDaLateralOk(DocumentoTamanhos(
            "36", "{StaticResource RadiusPeca9}", "24")));
        Assert.False(TamanhosDaLateralOk(DocumentoTamanhos(
            "36", "{StaticResource RadiusPeca9}", "26")));
    }

    /// <summary>Molde mínimo em memória com os três tamanhos da
    /// lateral parametrizados, para os plantados do passo 3.</summary>
    private static XDocument DocumentoTamanhos(
        string alturaItem, string raioItem, string ladoLadrilho)
    {
        const string molde = """
            <ResourceDictionary xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                                xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
              <Style x:Key="NavItem" TargetType="RadioButton">
                <Setter Property="Template">
                  <Setter.Value>
                    <ControlTemplate TargetType="RadioButton">
                      <Border x:Name="bg" Background="Transparent"
                              Height="__ALTURA__" CornerRadius="__RAIO__"/>
                    </ControlTemplate>
                  </Setter.Value>
                </Setter>
              </Style>
              <Style x:Key="NavTile" TargetType="Border">
                <Setter Property="Width" Value="__LADO__"/>
                <Setter Property="Height" Value="__LADO__"/>
                <Setter Property="CornerRadius" Value="{StaticResource RadiusPeca7}"/>
              </Style>
            </ResourceDictionary>
            """;
        return XDocument.Parse(molde
            .Replace("__ALTURA__", alturaItem)
            .Replace("__RAIO__", raioItem)
            .Replace("__LADO__", ladoLadrilho));
    }


    [Fact]
    public void Plantado_LadrilhoDeGrupoDeVolta_NaoPassa()
    {
        // Plantado em memória (nunca commitado no XAML real): o
        // template da T7, com ladrilho, tem de nascer vermelho.
        const string plantado = """
            <ResourceDictionary xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                                xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
              <Style x:Key="NavGroup" TargetType="ToggleButton">
                <Setter Property="Foreground" Value="{DynamicResource Faint}"/>
                <Setter Property="FontSize" Value="12"/>
                <Setter Property="Template">
                  <Setter.Value>
                    <ControlTemplate TargetType="ToggleButton">
                      <Border x:Name="bg" Background="Transparent" Height="30">
                        <DockPanel Margin="12,0,6,0">
                          <Border x:Name="grpTile" Width="18" Height="18" CornerRadius="5"
                                  Background="{TemplateBinding Background}">
                            <TextBlock x:Name="grpGlyph" Text="{TemplateBinding Tag}"/>
                          </Border>
                          <ContentPresenter VerticalAlignment="Center"/>
                        </DockPanel>
                      </Border>
                    </ControlTemplate>
                  </Setter.Value>
                </Setter>
              </Style>
            </ResourceDictionary>
            """;
        Assert.False(CabecalhoPuroOk(XDocument.Parse(plantado)));
    }

    [Fact]
    public void Plantado_ChevronDeVolta_NaoPassa()
    {
        // Plantado em memória: chevron + trigger de IsChecked para
        // girá-lo têm de nascer vermelhos; o rótulo puro passa.
        const string molde = """
            <ResourceDictionary xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                                xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
              <Style x:Key="NavGroup" TargetType="ToggleButton">
                <Setter Property="Foreground" Value="{DynamicResource Faint}"/>
                <Setter Property="FontSize" Value="12"/>
                <Setter Property="Template">
                  <Setter.Value>
                    <ControlTemplate TargetType="ToggleButton">
                      <Border x:Name="bg" Background="Transparent" Height="30">
                        EXTRA
                        <ContentPresenter VerticalAlignment="Center"/>
                      </Border>
                      TRIGGERS
                    </ControlTemplate>
                  </Setter.Value>
                </Setter>
              </Style>
            </ResourceDictionary>
            """;
        string puro = molde.Replace("EXTRA", "").Replace("TRIGGERS", "");
        Assert.True(CabecalhoPuroOk(XDocument.Parse(puro)));
        string comChevron = molde
            .Replace("EXTRA",
                "<TextBlock x:Name=\"chev\" Text=\"&#xE70D;\"/>")
            .Replace("TRIGGERS", "");
        Assert.False(CabecalhoPuroOk(XDocument.Parse(comChevron)));
        string comTrigger = molde.Replace("EXTRA", "").Replace("TRIGGERS",
            "<ControlTemplate.Triggers>"
            + "<Trigger Property=\"IsChecked\" Value=\"True\">"
            + "<Setter Property=\"FontWeight\" Value=\"Bold\"/>"
            + "</Trigger></ControlTemplate.Triggers>");
        Assert.False(CabecalhoPuroOk(XDocument.Parse(comTrigger)));
    }

    [Fact]
    public void Plantado_EstiloDaT7DeVolta_NaoPassa()
    {
        // Plantado em memória: um estilo NavGroup<Grupo> órfão de
        // volta ao tema tem de nascer vermelho; sem ele, passa.
        const string molde = """
            <ResourceDictionary xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                                xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
              <Style x:Key="NavGroup" TargetType="ToggleButton"/>
              EXTRA
            </ResourceDictionary>
            """;
        Assert.True(SemEstilosDaT7(XDocument.Parse(
            molde.Replace("EXTRA", ""))));
        Assert.False(SemEstilosDaT7(XDocument.Parse(molde.Replace(
            "EXTRA",
            "<Style x:Key=\"NavGroupGames\" TargetType=\"ToggleButton\"/>"))));
    }
}
