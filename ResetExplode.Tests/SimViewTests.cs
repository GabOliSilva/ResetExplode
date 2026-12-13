using System.Globalization;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>Vista de cima da simulação de jogo.</summary>
public sealed class SimViewTests
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    [Fact]
    public void Render_TimesEBorda()
    {
        var pixels = new int[10 * 10];
        float[] xs = { 0f, 999f, 500f };
        float[] ys = { 0f, 999f, 500f };
        byte[] team = { 0, 1, 0 };
        SimView.Render(pixels, 10, 1000f, xs, ys, team, 3);
        Assert.Equal(SimView.TeamA, pixels[0]);
        Assert.Equal(SimView.TeamB, pixels[9 * 10 + 9]);
        Assert.Equal(SimView.TeamA, pixels[5 * 10 + 5]);
        Assert.Equal(SimView.Background, pixels[1]);
    }

    [Fact]
    public void Render_ForaDosLimitesNaoDesenha()
    {
        var pixels = new int[10 * 10];
        float[] xs = { 1000f, -1f, 100f };
        float[] ys = { 100f, 100f, 1000f };
        byte[] team = { 0, 0, 0 };
        SimView.Render(pixels, 10, 1000f, xs, ys, team, 3);
        Assert.All(pixels, p => Assert.Equal(SimView.Background, p));
    }

    [Fact]
    public void Render_NaNCaiNoPixelZero()
    {
        // Conversão atual: (int)NaN = 0, então desenha na borda esquerda.
        // Comportamento preservado da janela; travar aqui para não mudar sem querer.
        var pixels = new int[10 * 10];
        SimView.Render(pixels, 10, 1000f,
            new[] { float.NaN }, new[] { 100f }, new byte[] { 0 }, 1);
        Assert.Equal(SimView.TeamA, pixels[1 * 10 + 0]);
    }

    [Fact]
    public void Render_SobreposicaoUltimaVence()
    {
        var pixels = new int[10 * 10];
        float[] xs = { 100f, 109f }; // mesmo pixel
        float[] ys = { 100f, 100f };
        byte[] team = { 0, 1 };
        SimView.Render(pixels, 10, 1000f, xs, ys, team, 2);
        Assert.Equal(SimView.TeamB, pixels[1 * 10 + 1]);
    }

    [Fact]
    public void TextosAoVivo()
    {
        Assert.Equal("Simulando · 42 %", SimView.RunningText(0.42, Inv));
        Assert.Equal("120 FPS", SimView.FpsText(119.6, Inv));
        Assert.Equal("", SimView.FpsText(0, Inv));
        Assert.Equal("", SimView.FpsText(-5, Inv));
    }
}
