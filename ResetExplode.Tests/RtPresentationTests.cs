using System.Globalization;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>Apresentação e configuração do benchmark de ray tracing.</summary>
public sealed class RtPresentationTests
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    private static readonly GpuRtResult Stable = new(
        new[] { new RtPass(60, 50, 100), new RtPass(61, 51, 100), new RtPass(60.5, 50.5, 100) },
        2560, 1440, "alta", "GPU X", 12.34);
    private static readonly GpuRtResult Unstable = new(
        new[] { new RtPass(60, 50, 100), new RtPass(40, 30, 100), new RtPass(60, 50, 100) },
        1920, 1080, "media", "GPU X", 5);

    [Fact]
    public void FromTags_PadraoRapidoENormal()
    {
        var padrao = RtPresentation.FromTags(null, null);
        Assert.Equal("alta", padrao.Preset);
        Assert.False(padrao.Quick);
        Assert.Equal(TimeSpan.FromSeconds(20), padrao.Warmup);
        Assert.Equal(TimeSpan.FromSeconds(30), padrao.PassDuration);
        Assert.Equal(3, padrao.Passes);
        var rapido = RtPresentation.FromTags("extrema", "quick");
        Assert.True(rapido.Quick);
        Assert.Equal(TimeSpan.FromSeconds(5), rapido.Warmup);
        Assert.Equal(TimeSpan.FromSeconds(10), rapido.PassDuration);
    }

    [Fact]
    public void Timer_FpsFaseEStatus()
    {
        Assert.Equal("—", RtPresentation.FpsNow(0, Inv));
        Assert.Equal("60", RtPresentation.FpsNow(60.4, Inv));
        Assert.Equal("—", RtPresentation.PhaseText(""));
        Assert.Equal("Passada 1", RtPresentation.PhaseText("Passada 1"));
        Assert.Contains("2560x1440", RtPresentation.RunningStatus(2560, 1440, "alta", 0.5, Inv));
        Assert.Contains("50", RtPresentation.RunningStatus(2560, 1440, "alta", 0.5, Inv));
    }

    [Fact]
    public void FalhaEConclusao()
    {
        Assert.Equal("Cancelado", RtPresentation.FailureText(true, "erro"));
        Assert.Equal("Falhou: erro", RtPresentation.FailureText(false, "erro"));
        Assert.Equal("Concluído · GPU X", RtPresentation.CompletedText("GPU X", ""));
        Assert.Equal("Concluído · GPU X · driver 546.01",
            RtPresentation.CompletedText("GPU X", "546.01"));
    }

    [Fact]
    public void VereditoLinhasEHistorico()
    {
        Assert.StartsWith("✔", RtPresentation.Verdict(Stable, Inv));
        Assert.StartsWith("⚠", RtPresentation.Verdict(Unstable, Inv));
        // Variação exibida decide: ~3,04% exibe 3,0% e não é confiável,
        // sem texto contradizendo a tela; passadas insuficientes têm
        // ramo próprio, sem afirmar variação acima do limite.
        var borderline = new GpuRtResult(
            new[] { new RtPass(98.48, 50, 100), new RtPass(100, 50, 100), new RtPass(101.52, 50, 100) },
            1920, 1080, "alta", "GPU X", 5);
        Assert.False(borderline.Reliable);
        Assert.Contains("3.0%", RtPresentation.Verdict(borderline, Inv));
        Assert.DoesNotContain("acima de 3%", RtPresentation.Verdict(borderline, Inv));
        var few = new GpuRtResult(
            new[] { new RtPass(60, 50, 100), new RtPass(60, 50, 100) },
            1920, 1080, "alta", "GPU X", 5);
        Assert.Contains("insuficientes", RtPresentation.Verdict(few, Inv));
        var rows = RtPresentation.Rows(Stable, Inv);
        Assert.Equal(9, rows.Count);
        Assert.Equal("Passada 3", rows[8].Key);
        Assert.Contains("2560x1440", rows[5].Value);
        Assert.Equal("rt:alta:1440", RtPresentation.HistoryKey(Stable));
        Assert.DoesNotContain("instável", RtPresentation.HistorySummary(Stable, Inv));
        Assert.EndsWith("· instável", RtPresentation.HistorySummary(Unstable, Inv));
    }

    [Fact]
    public void ValoresNaoFinitos_NaoViramTexto()
    {
        Assert.Equal("—", RtPresentation.FpsNow(double.PositiveInfinity, Inv));
        Assert.DoesNotContain("NaN",
            RtPresentation.RunningStatus(1920, 1080, "alta", double.NaN, Inv));
        Assert.Contains("100",
            RtPresentation.RunningStatus(1920, 1080, "alta", 1.5, Inv));
        var bad = new GpuRtResult(
            new[] { new RtPass(double.NaN, double.PositiveInfinity, 100) },
            1920, 1080, "alta", "GPU X", double.NaN);
        foreach (var row in RtPresentation.Rows(bad, Inv))
        {
            Assert.DoesNotContain("NaN", row.Value);
            Assert.DoesNotContain("∞", row.Value);
        }
        Assert.DoesNotContain("NaN", RtPresentation.HistorySummary(bad, Inv));
    }
}
