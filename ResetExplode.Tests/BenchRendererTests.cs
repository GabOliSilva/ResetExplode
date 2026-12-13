using System.Numerics;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Renderizador do RESET BENCH: blocos do centro para fora, nota, sorteio
/// determinístico, céu, base ortonormal, câmera e tone mapping, sem renderizar.
/// </summary>
public sealed class BenchRendererTests
{
    [Fact]
    public void Buckets_CobremImagemDoCentroParaFora()
    {
        var renderer = new BenchRenderer();
        Assert.Equal(510, renderer.Buckets.Count); // 30 × 17
        Assert.Equal(BenchRenderer.Width * BenchRenderer.Height,
                     renderer.Buckets.Sum(b => b.W * b.H));
        Assert.Equal((448, 256, 32, 32), renderer.Buckets[0]);
        Assert.Contains(renderer.Buckets, b => b.H == 28); // última linha parcial (540 = 16×32 + 28)
        Assert.Equal(renderer.Buckets, BenchRenderer.BuildBuckets(960, 540, 32));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-2)]
    public void Run_SemThreadsNaoRoda(int threads)
    {
        var r = new BenchRenderer().Run(threads, TimeSpan.FromSeconds(1), CancellationToken.None);
        Assert.Equal(0, r.Passes);
        Assert.Equal(0, r.Samples);
        Assert.Equal(0, r.Score);
    }

    [Fact]
    public void Score_AmostrasPorSegundo()
    {
        Assert.Equal(2, new BenchResult(4, 2, 40_000, 1).Score);
        Assert.Equal(0, new BenchResult(4, 0, 40_000, 1).Score);
        Assert.Equal(0, new BenchResult(4, double.NaN, 40_000, 1).Score);
    }

    [Fact]
    public void Rnd_DeterministicoENaoTravaNoZero()
    {
        uint seed = 1;
        Assert.Equal(1056f / 16777216f, BenchRenderer.Rnd(ref seed));
        Assert.Equal(270369u, seed);
        uint zero = 0;
        float value = BenchRenderer.Rnd(ref zero); // semente 0 é ponto fixo do xorshift: sai do zero
        Assert.InRange(value, 0, 1);
        Assert.NotEqual(0u, zero);
        for (int i = 0; i < 1000; i++) Assert.InRange(BenchRenderer.Rnd(ref seed), 0, 1);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(0.18, 147)]
    [InlineData(1, 233)]
    [InlineData(4, 253)]
    public void ToPixel_ToneMapping(float v, int gray)
    {
        int expected = unchecked((int)0xFF000000) | (gray << 16) | (gray << 8) | gray;
        Assert.Equal(expected, BenchRenderer.ToPixel(v));
    }

    [Fact]
    public void ToPixel_ValorRuimViraPreto()
    {
        int black = unchecked((int)0xFF000000);
        Assert.Equal(black, BenchRenderer.ToPixel(-1));
        Assert.Equal(black, BenchRenderer.ToPixel(float.NaN));
        Assert.Equal(black, BenchRenderer.ToPixel(float.PositiveInfinity));
    }

    [Fact]
    public void Sky_E_Camera_E_Base()
    {
        Assert.Equal(0.06f, BenchRenderer.Sky(new Vector3(0, -1, 0)));
        Assert.Equal(0.28f, BenchRenderer.Sky(new Vector3(0, 1, 0)), precision: 5);
        var (origin, direction) = BenchRenderer.Camera.Ray(0.5f, 0.5f);
        Assert.Equal(new Vector3(0, 2.1f, -7.2f), origin);
        Assert.Equal(1f, direction.Length(), precision: 4);
        Assert.True(direction.Z > 0); // olha para a cena
        BenchRenderer.Basis(Vector3.UnitY, out var a, out var b);
        Assert.Equal(1f, a.Length(), precision: 4);
        Assert.Equal(1f, b.Length(), precision: 4);
        Assert.Equal(0f, Vector3.Dot(a, Vector3.UnitY), precision: 4);
    }

    [Fact]
    public void Amostragem_DentroDaEsferaEdoHemisferio()
    {
        uint seed = 42;
        for (int i = 0; i < 100; i++)
            Assert.True(BenchRenderer.RandomInSphere(ref seed).LengthSquared() < 1);
        var normal = Vector3.Normalize(new Vector3(1, 2, 3));
        for (int i = 0; i < 100; i++)
        {
            var v = BenchRenderer.CosineHemisphere(normal, ref seed);
            Assert.Equal(1f, v.Length(), precision: 3);
            Assert.True(Vector3.Dot(v, normal) >= 0);
        }
    }
}
