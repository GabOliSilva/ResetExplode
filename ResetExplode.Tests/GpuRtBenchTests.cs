using System.Runtime.InteropServices;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>Cena de ray tracing: malhas, objetos determinísticos, paleta, câmera e layouts DXR.</summary>
public sealed class GpuRtBenchTests
{
    private static GpuRtBench.MeshBuilder Build(Action<GpuRtBench.MeshBuilder> add)
    {
        var b = new GpuRtBench.MeshBuilder();
        add(b);
        return b;
    }

    [Fact]
    public void Malhas_ContagensDosParametrosReais()
    {
        var plane = Build(b => GpuRtBench.Plane(b, 280, 96));
        Assert.Equal(9409, plane.V.Count);
        Assert.Equal(55296, plane.I.Count);
        var sphere = Build(b => GpuRtBench.Sphere(b, 32));
        Assert.Equal(561, sphere.V.Count);
        Assert.Equal(3072, sphere.I.Count);
        var torus = Build(b => GpuRtBench.Torus(b, 48, 24, 1, 0.35f));
        Assert.Equal(1225, torus.V.Count);
        Assert.Equal(6912, torus.I.Count);
        var column = Build(b => GpuRtBench.Column(b, 48));
        Assert.Equal(195, column.V.Count);
        Assert.Equal(432, column.I.Count);
        var box = Build(b => GpuRtBench.Box(b));
        Assert.Equal(24, box.V.Count);
        Assert.Equal(36, box.I.Count);
        foreach (var mesh in new[] { plane, sphere, torus, column, box })
        {
            Assert.Single(mesh.Meshes);
            Assert.All(mesh.I, i => Assert.True(i < mesh.V.Count));
            Assert.All(mesh.V, v => Assert.Equal(1f, v.Nrm.Length(), precision: 3));
        }
    }

    [Fact]
    public void BuildObjects_CenaDeterministica()
    {
        var objects = GpuRtBench.BuildObjects();
        Assert.Equal(4000, objects.Count);
        Assert.Equal(0, objects[0].Mesh); // chão
        Assert.Equal(7, objects.Count(o => o.Mesh == 2)); // esferas grandes do centro
        Assert.All(objects, o => Assert.InRange(o.Mesh, 0, 5));
        var again = GpuRtBench.BuildObjects();
        Assert.Equal(objects[100].Pos, again[100].Pos);
        Assert.Equal(objects[3999].Pos, again[3999].Pos);
    }

    [Fact]
    public void Palette_E_Camera()
    {
        Assert.Equal(GpuRtBench.Palette(0, 1), GpuRtBench.Palette(0.01f, 1));
        Assert.NotEqual(GpuRtBench.Palette(0, 1), GpuRtBench.Palette(0.5f, 1));
        // valores fora da faixa não derrubam nem extrapolam
        Assert.Equal(GpuRtBench.Palette(0, 0), GpuRtBench.Palette(-3, -3));
        Assert.Equal(GpuRtBench.Palette(0.99f, 1), GpuRtBench.Palette(5, 5));
        var (eye, target) = GpuRtBench.CameraAt(0);
        Assert.True(eye.Y >= 12);
        Assert.Equal(3, target.Y);
        Assert.Equal(eye, GpuRtBench.CameraAt(0).Eye); // determinística
    }

    [Fact]
    public void Layouts_CasamComDxr()
    {
        Assert.Equal(24, Marshal.SizeOf<GpuRtBench.Vtx>());
        Assert.Equal(16, Marshal.SizeOf<GpuRtBench.MeshInfo>());
        Assert.Equal(32, Marshal.SizeOf<GpuRtBench.InstMat>());
        Assert.Equal(64, Marshal.SizeOf<GpuRtBench.InstanceDesc>());
    }
}
