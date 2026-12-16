using System.Runtime.InteropServices;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Stress de GPU: escolha do adaptador, MSAA efetivo, janela centrada,
/// mensagens da janela, malha do torus e layouts enviados ao shader.
/// </summary>
public sealed class GpuBurnTests
{
    private sealed record FakeAdapter(string Name, ulong Vram);

    private static readonly FakeAdapter[] Adapters =
    {
        new("GPU Integrada", 512),
        new("GPU Dedicada", 8192),
        new("GPU Dedicada Pro", 16384),
    };

    [Fact]
    public void SelectAdapter_PorNomeOuMaiorVram()
    {
        Assert.Equal("GPU Integrada",
            GpuBurn.SelectAdapter(Adapters, "integrada", a => a.Name, a => a.Vram)?.Name);
        // primeiro que contém o nome, mesmo havendo outro com mais VRAM
        Assert.Equal("GPU Dedicada",
            GpuBurn.SelectAdapter(Adapters, "Dedicada", a => a.Name, a => a.Vram)?.Name);
        Assert.Equal("GPU Dedicada Pro",
            GpuBurn.SelectAdapter(Adapters, "", a => a.Name, a => a.Vram)?.Name);
        Assert.Equal("GPU Dedicada Pro",
            GpuBurn.SelectAdapter(Adapters, null, a => a.Name, a => a.Vram)?.Name);
        Assert.Equal("GPU Dedicada Pro",
            GpuBurn.SelectAdapter(Adapters, "inexistente", a => a.Name, a => a.Vram)?.Name);
        Assert.Null(GpuBurn.SelectAdapter(Array.Empty<FakeAdapter>(), "x", a => a.Name, a => a.Vram));
    }

    [Fact]
    public void SelectAdapter_ModeloExatoVenceVizinhoETi()
    {
        var gpus = new[]
        {
            new FakeAdapter("AMD Radeon RX 5700 XT", 8192),
            new FakeAdapter("Radeon RX 570 Series", 8192),
            new FakeAdapter("NVIDIA GeForce RTX 4070 Ti", 12288),
            new FakeAdapter("NVIDIA GeForce RTX 4070", 12288),
        };
        // Antes: nome WMI não é substring de nenhuma descrição DXGI
        // (caía na maior VRAM, a Ti) e "RTX 4070" casava a Ti primeiro.
        Assert.Equal("Radeon RX 570 Series",
            GpuBurn.SelectAdapter(gpus, "AMD Radeon RX 570", a => a.Name, a => a.Vram)?.Name);
        Assert.Equal("NVIDIA GeForce RTX 4070",
            GpuBurn.SelectAdapter(gpus, "RTX 4070", a => a.Name, a => a.Vram)?.Name);
    }

    [Fact]
    public void NormalizeMsaa_CaiPelaMetadeAteAceitar()
    {
        Assert.Equal(8, GpuBurn.NormalizeMsaa(8, _ => 1));
        Assert.Equal(4, GpuBurn.NormalizeMsaa(8, m => m <= 4 ? 1u : 0u));
        Assert.Equal(1, GpuBurn.NormalizeMsaa(8, _ => 0));
        Assert.Equal(1, GpuBurn.NormalizeMsaa(1, _ => 0));
        Assert.Equal(1, GpuBurn.NormalizeMsaa(0, _ => 1)); // pedido inválido vira sem MSAA
        Assert.Equal(1, GpuBurn.NormalizeMsaa(-4, _ => 1));
    }

    [Theory]
    [InlineData(1920, 1280, 320)]
    [InlineData(1280, 1280, 0)]
    [InlineData(800, 1280, 0)] // janela maior que a tela: nunca negativo
    public void Centered_NuncaNegativo(int screen, int window, int expected) =>
        Assert.Equal(expected, GpuBurn.Centered(screen, window));

    [Fact]
    public void ClassifyMessage_MenuIgnoradoFecharEFecha()
    {
        Assert.Equal(GpuBurn.WindowMessageAction.Ignore, GpuBurn.ClassifyMessage(0x0112, (IntPtr)0xF100));
        Assert.Equal(GpuBurn.WindowMessageAction.Ignore, GpuBurn.ClassifyMessage(0x0112, (IntPtr)0xF102)); // nibble baixo ignorado
        Assert.Equal(GpuBurn.WindowMessageAction.Pass, GpuBurn.ClassifyMessage(0x0112, (IntPtr)0xF060));
        Assert.Equal(GpuBurn.WindowMessageAction.Close, GpuBurn.ClassifyMessage(0x0010, IntPtr.Zero));
        Assert.Equal(GpuBurn.WindowMessageAction.Close, GpuBurn.ClassifyMessage(0x0100, (IntPtr)0x1B)); // ESC
        Assert.Equal(GpuBurn.WindowMessageAction.Pass, GpuBurn.ClassifyMessage(0x0100, (IntPtr)0x41)); // tecla A
    }

    [Fact]
    public void BuildTorus_MalhaDeterministica()
    {
        GpuBurn.BuildTorus(out var vertices, out var indices);
        Assert.Equal(10465, vertices.Length); // 161 × 65
        Assert.Equal(61440, indices.Length);  // 160 × 64 × 6
        Assert.Equal(1.42f, vertices[0].Pos.X, precision: 5);
        Assert.Equal(0f, vertices[0].Pos.Y, precision: 5);
        Assert.Equal(1f, vertices[0].Normal.X, precision: 5);
        Assert.Equal(new uint[] { 0, 65, 1 }, indices[..3]);
        Assert.All(vertices, v => Assert.Equal(1f, v.Normal.Length(), precision: 3));
        Assert.All(indices, i => Assert.True(i < vertices.Length));
        // costura: primeira e última coluna coincidem
        Assert.Equal(vertices[0].Pos.X, vertices[160 * 65].Pos.X, precision: 4);
        Assert.Equal(vertices[0].Pos.Z, vertices[160 * 65].Pos.Z, precision: 4);
    }

    [Fact]
    public void Layouts_CasamComShader()
    {
        Assert.Equal(32, Marshal.SizeOf<GpuBurn.Vertex>());    // pos + normal + uv
        Assert.Equal(144, Marshal.SizeOf<GpuBurn.Constants>()); // 2 matrizes + 4 floats
        Assert.Equal(12, (int)Marshal.OffsetOf<GpuBurn.Vertex>(nameof(GpuBurn.Vertex.Normal)));
        Assert.Equal(24, (int)Marshal.OffsetOf<GpuBurn.Vertex>(nameof(GpuBurn.Vertex.Uv)));
    }
}
