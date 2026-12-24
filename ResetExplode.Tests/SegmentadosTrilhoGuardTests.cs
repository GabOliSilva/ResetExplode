using System.Xml.Linq;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Rodízio de 2026-12-23, defeito 1 (segmentados sobrepostos):
/// nas capturas do Gabriel, os grupos segmentados nasciam
/// deformados — no Benchmark, seletores cortados na borda do
/// cartão ("Vários núcleos × Um núcleo só"); na Visão geral, os
/// dois grupos do gráfico amontoados numa cápsula só. Três
/// causas vigiadas:
///  1) o trilho SegTrack usava RadiusPill (999), raio muito
///     maior que a metade da altura real do trilho (~36 =
///     item ~30 + Padding 3+3): no Border largo e sem espessura
///     o raio total deforma a geometria (a "lente" das
///     capturas — o mesmo fenômeno já corrigido na busca do
///     topo, ver MacSkinGuardTests). O trilho passa a usar
///     RadiusSegTrack (18, metade da altura); a pílula total
///     fica só nos itens, que têm BorderThickness=1;
///  2) os itens moravam em StackPanel horizontal, que nunca
///     quebra linha nem encolhe: grupo mais largo que o espaço
///     útil nascia cortado (BenchModePanel ≈ 320px num cartão
///     de 262px úteis). O hospedeiro passa a ser WrapPanel —
///     a gramática que os painéis dinâmicos de chips já usavam
///     (CategoryChips, GpuChips, OcClockPanel, DiskDrivePanel);
///  3) os trilhos do gráfico da Visão geral eram Borders
///     escritos à mão (sem o estilo SegTrack e sem o
///     HorizontalAlignment do estilo): dentro do StackPanel
///     alinhado à direita, o trilho mais estreito esticava até
///     a largura do mais largo e as pílulas amontoavam à
///     esquerda de uma cápsula longa demais.
/// </summary>
public sealed class SegmentadosTrilhoGuardTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2006/xaml";

    private static readonly string[] EstilosDeItem =
        { "{StaticResource SegItem}", "{StaticResource DashSegChip}", "{StaticResource Chip}" };

    private static string Tema() =>
        File.ReadAllText(Path.Combine(Raiz, "Theme.xaml"));

    private static XDocument Janela() =>
        XDocument.Load(Path.Combine(Raiz, "MainWindow.xaml"));

    private static string BlocoDoTrilho(string tema)
    {
        int i = tema.IndexOf("x:Key=\"SegTrack\"", StringComparison.Ordinal);
        Assert.True(i >= 0, "estilo SegTrack não encontrado no tema");
        int fim = tema.IndexOf("</Style>", i, StringComparison.Ordinal);
        return tema[i..fim];
    }

    private static bool TrilhoConfere(string bloco) =>
        bloco.Contains("{StaticResource RadiusSegTrack}", StringComparison.Ordinal)
        && !bloco.Contains("RadiusPill", StringComparison.Ordinal);

    private static bool EhGrupoSegmentado(XElement elemento) =>
        elemento.Elements(Xaml + "RadioButton").Any(rb =>
            EstilosDeItem.Contains(rb.Attribute("Style")?.Value));

    private static List<XElement> GruposSegmentados(XDocument janela) =>
        janela.Descendants()
            .Where(e => e.Name.Namespace == Xaml && EhGrupoSegmentado(e))
            .ToList();

    private static bool HospedeiroConfere(XElement grupo) =>
        grupo.Name.LocalName == "WrapPanel"
        && grupo.Attribute("Orientation")?.Value is null or "Horizontal";

    [Fact]
    public void Tema_ExpoeRadiusSegTrack18_EspelhoDoToken()
    {
        Assert.Contains("<CornerRadius x:Key=\"RadiusSegTrack\">18</CornerRadius>", Tema());
        // Espelho DesignTokens conferido como texto: a guarda
        // precisa compilar e reprovar por asserção já na main
        // sem o token (prova guarda-primeiro), não por erro de
        // compilação.
        string espelho = File.ReadAllText(Path.Combine(Raiz, "DesignTokens.cs"));
        Assert.Contains("RadiusSegTrack = 18", espelho);
    }

    [Fact]
    public void Trilho_RaioEhMetadeDaAltura_NuncaPilulaTotal()
    {
        string bloco = BlocoDoTrilho(Tema());
        Assert.True(TrilhoConfere(bloco),
            "SegTrack precisa usar RadiusSegTrack (18) e nunca RadiusPill (999)");
    }

    [Fact]
    public void TodoGrupoSegmentado_MoraEmWrapPanelQuebravel()
    {
        var grupos = GruposSegmentados(Janela());
        // Piso de sanidade: a varredura precisa enxergar o parque
        // real de grupos (32 na main do rodízio); abaixo disso a
        // guarda estaria vazia sem perceber.
        Assert.True(grupos.Count >= 30, $"só {grupos.Count} grupos segmentados encontrados");
        foreach (var grupo in grupos)
        {
            string nome = grupo.Attribute(X + "Name")?.Value ?? "(sem nome)";
            Assert.True(HospedeiroConfere(grupo),
                $"grupo {nome} mora em {grupo.Name.LocalName}: StackPanel horizontal " +
                "não quebra linha e corta o grupo na borda; o hospedeiro é WrapPanel");
        }
    }

    [Fact]
    public void TrilhoDeGrupoSegmentado_UsaOEstiloSegTrack_SemPinturaManual()
    {
        foreach (var grupo in GruposSegmentados(Janela()))
        {
            if (grupo.Parent is not { } pai || pai.Name.LocalName != "Border")
                continue;
            string nome = grupo.Attribute(X + "Name")?.Value ?? "(sem nome)";
            Assert.Equal("{StaticResource SegTrack}", pai.Attribute("Style")?.Value);
            Assert.True(pai.Attribute("CornerRadius") is null,
                $"trilho de {nome} repete CornerRadius à mão em vez do estilo");
            Assert.True(pai.Attribute("Background") is null,
                $"trilho de {nome} repete Background à mão em vez do estilo");
            Assert.True(pai.Attribute("Padding") is null,
                $"trilho de {nome} repete Padding à mão em vez do estilo");
        }
    }

    // ---------- Plantados: a guarda nasce vermelha na regressão ----------

    [Fact]
    public void Guarda_ReprovaPlantados()
    {
        string bloco = BlocoDoTrilho(Tema());
        Assert.True(TrilhoConfere(bloco), "trilho real precisa nascer verde");
        string pilula = bloco.Replace("RadiusSegTrack", "RadiusPill");
        Assert.False(TrilhoConfere(pilula),
            "trilho de volta ao RadiusPill precisa reprovar");

        var empilhado = XDocument.Parse(
            "<StackPanel xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" " +
            "Orientation=\"Horizontal\">" +
            "<RadioButton Style=\"{StaticResource SegItem}\"/></StackPanel>");
        Assert.False(HospedeiroConfere(empilhado.Root!),
            "StackPanel hospedando item segmentado precisa reprovar");

        var quebrável = XDocument.Parse(
            "<WrapPanel xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" " +
            "Orientation=\"Horizontal\">" +
            "<RadioButton Style=\"{StaticResource SegItem}\"/></WrapPanel>");
        Assert.True(HospedeiroConfere(quebrável.Root!),
            "WrapPanel horizontal precisa passar");
    }
}
