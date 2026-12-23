using System.Globalization;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// MF-BENCH-REPETIBILIDADE-ROTULO: o selo de confiável do ray tracing é
/// decidido sobre a variação BRUTA (não sobre o valor arredondado que a
/// tela mostra) e o resultado carrega o rótulo de repetibilidade —
/// mediana, dispersão e número de passadas — na tabela e no histórico.
/// </summary>
public sealed class BenchRepeatabilityTests
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private static GpuRtResult Result(params double[] fps) =>
        new(fps.Select(f => new RtPass(f, f / 2, 1000)).ToList(), 1920, 1080, "alta", "GPU", 0);

    [Fact]
    public void Confiavel_DecideSobreAVariacaoBruta()
    {
        // 2,96% bruto está abaixo do limite de 3%: confiável, mesmo
        // exibindo "3,0%" com uma casa. A decisão antiga, sobre o valor
        // arredondado, reprovava esse resultado sem motivo real.
        var abaixo = Result(98.52, 100, 101.48);
        Assert.Equal(2.96, abaixo.VariationPct, precision: 10);
        Assert.True(abaixo.Reliable);
        // 3,04% bruto está acima do limite: não confiável (a prova
        // nomeada da frente), exibindo os mesmos "3,0%".
        var acima = Result(98.48, 100, 101.52);
        Assert.Equal(3.04, acima.VariationPct, precision: 10);
        Assert.False(acima.Reliable);
    }

    [Fact]
    public void Rotulo_TabelaTrazMedianaDispersaoENumeroDePassadas()
    {
        var rows = RtPresentation.Rows(Result(100, 102, 101), Inv);
        var rotulo = Assert.Single(rows, r => r.Key == "Repetibilidade");
        Assert.Contains("3 passadas", rotulo.Value);
        Assert.Contains("variação", rotulo.Value);
    }

    [Fact]
    public void Rotulo_HistoricoTrazNumeroDePassadasEVariacao()
    {
        string resumo = RtPresentation.HistorySummary(Result(100, 102, 101), Inv);
        Assert.Contains("3 passadas", resumo);
        Assert.Contains("variação", resumo);
        // Sem passada válida, o rótulo não inventa repetibilidade.
        string vazio = RtPresentation.HistorySummary(Result(), Inv);
        Assert.DoesNotContain("passadas", vazio);
    }

    [Fact]
    public void Veredito_UsaONumeroRealDePassadas()
    {
        var r = Result(100, 102, 101, 99);
        Assert.Contains("4 passadas", RtPresentation.Verdict(r, Inv));
    }
}
