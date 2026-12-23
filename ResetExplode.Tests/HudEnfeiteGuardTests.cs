using System.Windows.Media;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// MF-HUD-ENFEITE (rodízio 2026-12-22, 23:57 — decisão de Gabriel:
/// quadradinhos em preto translúcido 60% uniforme, com liberdade para
/// enfeitar a HUD sem redesenhar o layout):
/// 1) o fundo dos quadradinhos dos programas (Biblioteca, Inicialização
///    e Aplicativos, via LauncherPresentation.MonogramBrush) é UM
///    SolidColorBrush preto a 60% (#99000000) para todo nome — sem
///    degradê por nome; a cor vive no ícone real e nas iniciais;
/// 2) o trilho dos segmentados (SegTrack) nasce abraçando o conteúdo
///    (HorizontalAlignment Left na base), sem esticar além das pílulas
///    com vazio à direita em grade de largura cheia;
/// 3) a barra de rolagem ganha trilho visível (GlassLine) atrás do
///    polegar nos dois sentidos — o polegar não flutua mais como um
///    segmento solto afastado do conteúdo.
/// </summary>
public sealed class HudEnfeiteGuardTests
{
    private static string Ler(string arquivo) =>
        File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), arquivo));

    private static string Recorte(string fonte, string inicio, string fim)
    {
        int i = fonte.IndexOf(inicio, StringComparison.Ordinal);
        Assert.True(i >= 0, inicio);
        int j = fonte.IndexOf(fim, i, StringComparison.Ordinal);
        Assert.True(j > i, fim);
        return fonte[i..j];
    }

    [Fact]
    public void Monograma_FundoUniformePreto60ParaTodoNome()
    {
        var a = Assert.IsType<SolidColorBrush>(LauncherPresentation.MonogramBrush("Firefox"));
        var b = Assert.IsType<SolidColorBrush>(LauncherPresentation.MonogramBrush("Elden Ring"));
        Assert.Same(a, b);
        Assert.Equal(0x99, a.Color.A);
        Assert.Equal(0, a.Color.R);
        Assert.Equal(0, a.Color.G);
        Assert.Equal(0, a.Color.B);
        Assert.Same(a, LauncherPresentation.MonogramBrush(null));
        Assert.Same(a, LauncherPresentation.MonogramBrush(""));
    }

    [Fact]
    public void Monograma_FonteSemDegradePorNome()
    {
        string fonte = Ler("LauncherPresentation.cs");
        Assert.Contains("#99000000", fonte);
        Assert.Contains("MonogramBrush(string? name) => MonogramUniformBrush", fonte);
        Assert.DoesNotContain("MonogramBrushes[MonogramIndex(name)]", fonte);
    }

    [Fact]
    public void SegTrack_NasceAbracandoOConteudo()
    {
        string tema = Ler("Theme.xaml");
        string trilho = Recorte(tema, "x:Key=\"SegTrack\"", "</Style>");
        Assert.Contains(
            "<Setter Property=\"HorizontalAlignment\" Value=\"Left\"/>", trilho);
        Assert.Contains(
            "<Setter Property=\"Background\" Value=\"{DynamicResource SegTrackBrush}\"/>", trilho);
    }

    [Fact]
    public void BarraDeRolagem_TrilhoVisivelNosDoisSentidos()
    {
        string tema = Ler("Theme.xaml");
        string barra = Recorte(tema, "<Style TargetType=\"ScrollBar\">", "<!-- ===== ListBox ===== -->");
        int trilhos = barra.Split("x:Name=\"trilho\"").Length - 1;
        Assert.Equal(2, trilhos);
        Assert.Contains("Background=\"{DynamicResource GlassLine}\"", barra);
        Assert.Contains("PART_Track", barra);
    }
}
