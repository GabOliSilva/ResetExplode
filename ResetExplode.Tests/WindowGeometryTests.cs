using Xunit;

namespace ResetExplode.Tests;

/// <summary>Regras puras da casca da janela.</summary>
public sealed class WindowGeometryTests
{
    [Fact]
    public void AreaMaxima_BarraDeTarefasEmbaixo()
    {
        // Monitor 1920x1080 na origem, barra de tarefas de 40 px embaixo.
        var area = WindowGeometry.MaximizeArea(0, 0, 0, 0, 1920, 1040);
        Assert.Equal((0, 0, 1920, 1040), area);
    }

    [Fact]
    public void AreaMaxima_BarraEmCimaENaLateral()
    {
        var top = WindowGeometry.MaximizeArea(0, 0, 0, 40, 1920, 1080);
        Assert.Equal((0, 40, 1920, 1040), top);
        var left = WindowGeometry.MaximizeArea(0, 0, 64, 0, 1920, 1080);
        Assert.Equal((64, 0, 1856, 1080), left);
    }

    [Fact]
    public void AreaMaxima_SegundoMonitorDeslocado()
    {
        // Monitor à esquerda do principal: origem negativa.
        var area = WindowGeometry.MaximizeArea(-1920, 0, -1920, 0, 0, 1040);
        Assert.Equal((0, 0, 1920, 1040), area);
        // Monitor acima, com barra embaixo dele.
        var above = WindowGeometry.MaximizeArea(0, -1080, 0, -1080, 1920, -40);
        Assert.Equal((0, 0, 1920, 1040), above);
    }

    [Fact]
    public void MensagensDoHook()
    {
        Assert.True(WindowGeometry.IsHotkey(0x0312, 0x5245, 0x5245));
        Assert.False(WindowGeometry.IsHotkey(0x0312, 1, 0x5245));
        Assert.False(WindowGeometry.IsHotkey(0x0219, 0x5245, 0x5245));
        Assert.True(WindowGeometry.IsDeviceChange(0x0219));
        Assert.False(WindowGeometry.IsDeviceChange(0x0312));
        Assert.True(WindowGeometry.IsGetMinMaxInfo(0x0024));
        Assert.False(WindowGeometry.IsGetMinMaxInfo(0x0005));
    }

    [Fact]
    public void PaineisDoBench_SoOEscolhidoVisivel()
    {
        Assert.Equal(new[] { "render", "gpu", "rt", "sim", "mem", "disk" },
            WindowGeometry.BenchPanels);
        foreach (string panel in WindowGeometry.BenchPanels)
        {
            Assert.True(WindowGeometry.BenchPanelVisible(panel, panel));
            Assert.False(WindowGeometry.BenchPanelVisible("render", panel) && panel != "render");
        }
        Assert.False(WindowGeometry.BenchPanelVisible(null, "render"));
        Assert.False(WindowGeometry.BenchPanelVisible("desconhecido", "gpu"));
    }
}
