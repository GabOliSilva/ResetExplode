using System.Numerics;
using System.Runtime.InteropServices;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>Cena de jogo: terreno determinístico, ruído, árvore, trajeto da câmera e árvores plantadas.</summary>
public sealed class GpuGameBenchTests
{
    [Fact]
    public void TerrainHeight_DeterministicaEFinita()
    {
        for (float x = -400; x <= 400; x += 37)
            for (float z = -400; z <= 400; z += 41)
            {
                float h = GpuGameBench.TerrainHeight(x, z);
                Assert.True(float.IsFinite(h));
                Assert.Equal(h, GpuGameBench.TerrainHeight(x, z));
            }
    }

    [Fact]
    public void Hash_E_ValueNoise_EntreZeroEUm()
    {
        for (int x = -50; x < 50; x += 7)
            for (int z = -50; z < 50; z += 11)
            {
                Assert.InRange(GpuGameBench.Hash(x, z), 0, 1);
                Assert.InRange(GpuGameBench.ValueNoise(x * 0.37f, z * 0.37f), 0, 1);
            }
        // em ponto da grade, o ruído é o próprio hash
        Assert.Equal(GpuGameBench.Hash(3, -2), GpuGameBench.ValueNoise(3, -2));
    }

    [Fact]
    public void BuildTree_MalhaDaArvore()
    {
        var (vertices, indices) = GpuGameBench.BuildTree();
        Assert.Equal(96, vertices.Length);
        Assert.Equal(264, indices.Length);
        Assert.All(vertices, v =>
        {
            Assert.Equal(1f, v.Normal.Length(), precision: 3);
            Assert.Contains(v.Mat, new[] { 1f, 2f }); // tronco ou folhas
        });
        Assert.All(indices, i => Assert.True(i < vertices.Length));
        Assert.Equal(28, Marshal.SizeOf<GpuGameBench.Vertex>()); // pos + normal + material
    }

    [Fact]
    public void PathAt_PeriodicoE_CamHeightAcimaDaAgua()
    {
        Assert.Equal(14, GpuGameBench.BuildPath().Length);
        Assert.Equal(GpuGameBench.PathAt(0), GpuGameBench.PathAt(1));
        Assert.Equal(GpuGameBench.PathAt(0.25f), GpuGameBench.PathAt(1.25f));
        Assert.Equal(GpuGameBench.PathAt(-0.75f), GpuGameBench.PathAt(0.25f));
        for (float t = 0; t < 1; t += 0.1f)
            Assert.True(GpuGameBench.CamHeight(GpuGameBench.PathAt(t)) >= 32); // água (6) + 26
    }

    [Fact]
    public void PlaceTrees_QuantidadeEEscala()
    {
        var trees = GpuGameBench.PlaceTrees();
        Assert.Equal(40_000, trees.Length);
        Assert.All(trees, tree =>
        {
            Assert.InRange(tree.W, 0.7f, 1.6f);
            Assert.True(tree.Y > 6); // acima da água (com o enterro de 0,2)
            Assert.InRange(tree.X, -392, 392);
            Assert.InRange(tree.Z, -392, 392);
        });
    }
}
