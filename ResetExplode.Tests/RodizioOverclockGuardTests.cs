using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Rodízio de 2026-12-23, defeito 6 (página Overclock, captura
/// 205345 do Gabriel):
/// (a) O slider "Limite de energia" renderizava sem trilha visível —
/// só o pino solto no canto e o valor à direita. Medição de pixel na
/// captura: a faixa do trilho sai em (52,51,56) contra (42,41,46) do
/// cartão, Δ≈10 níveis. Causa: o slider nasce desabilitado (placa sem
/// NVML) e no mínimo (preenchimento de largura 0); o que resta é o
/// sliderTrack do modelo, pintado com Line (branco 8%) sob a trigger
/// de desabilitado a 0,6 — branco efetivo ~5%, imperceptível. Nos
/// demais controles o trilho lê porque o preenchimento colorido
/// ancora. Correção: sliderTrack usa LineStrong (branco 14%, o token
/// da borda do próprio pino) — desabilitado a 0,6, o trilho vazio fica
/// com o contraste do trilho habilitado; habilitado, ganha a presença
/// dos demais controles.
/// (b) A frase "Ajustes disponíveis só para placas NVIDIA (via driver
/// oficial)." renderizava com um risco atravessando o texto. Causa: o
/// selo OcGpuState usa a base StatePill com CornerRadius = RadiusPill
/// (999) e BorderThickness 0 — a mesma lente do defeito 1: raio muito
/// maior que a metade da altura (~22 = Padding 3+3 + texto 12) deforma
/// o Border largo sem espessura, com pontas afiadas e a faixa
/// horizontal cruzando o texto. Correção no precedente do
/// RadiusSegTrack (defeito 1): token RadiusStatePill = 11 (metade da
/// altura real da pílula) nos dois espelhos, e a base StatePill passa
/// a usá-lo — vale para todos os selos de estado da casa.
/// </summary>
public sealed class RodizioOverclockGuardTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static string Fonte(string rel) =>
        File.ReadAllText(Path.Combine(Raiz, rel)).Replace("\r\n", "\n");

    private static string Bloco(string fonte, string inicio)
    {
        int i = fonte.IndexOf(inicio, StringComparison.Ordinal);
        Assert.True(i >= 0, inicio);
        int fim = fonte.IndexOf("</Style>", i, StringComparison.Ordinal);
        Assert.True(fim > i, inicio);
        return fonte[i..(fim + "</Style>".Length)];
    }

    // ---------- (a) trilha do slider ----------

    [Fact]
    public void TrilhaDoSlider_UsaLineStrong()
    {
        string tema = Fonte("Theme.xaml");
        Assert.Contains(
            "<Border x:Name=\"sliderTrack\" Height=\"6\" Background=\"{DynamicResource LineStrong}\"",
            tema);
    }

    // ---------- (b) raio da pílula de estado ----------

    [Fact]
    public void PilulaDeEstado_RaioDeclaradoNosDoisEspelhos()
    {
        Assert.Equal(11, DesignTokens.RadiusStatePill);
        Assert.Contains("<CornerRadius x:Key=\"RadiusStatePill\">11</CornerRadius>",
            Fonte("Theme.xaml"));
    }

    [Fact]
    public void PilulaDeEstado_BaseUsaRaioProporcional_NuncaOPillTotal()
    {
        string bloco = Bloco(Fonte("Theme.xaml"), "<Style x:Key=\"StatePill\"");
        Assert.Contains(
            "<Setter Property=\"CornerRadius\" Value=\"{StaticResource RadiusStatePill}\"/>",
            bloco);
        Assert.DoesNotContain("RadiusPill", bloco);
    }

    [Fact]
    public void PilulaDeEstado_RaioEhMetadeDaAlturaReal()
    {
        // Altura real da pílula: Padding 10,3 (3+3) + texto de 12
        // semibold (~16 de linha) ≈ 22 → metade ≈ 11. Raio fora da
        // faixa 10–12 volta a deformar (maior) ou a achatar (menor).
        Assert.InRange(DesignTokens.RadiusStatePill, 10, 12);
    }
}
