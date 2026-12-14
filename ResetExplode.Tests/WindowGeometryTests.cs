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
    public void RodinhaParaBaixo_WParamNaoEstouraNemViraAtalho()
    {
        // Valor real do log pós-PR #478 (GAB-6): descer um clique põe o
        // delta assinado -120 no HIWORD e o wParam vira 0xFF880000,
        // maior que int.MaxValue. O antigo wParam.ToInt32() do hook
        // lançava OverflowException e a página nunca descia; subir
        // (delta 240, wParam 0x00F00000) cabia num int e funcionava.
        const long descer = 0xFF880000L;
        const long subir = 0x00F00000L;
        Assert.Equal((short)-120, WindowGeometry.WheelDelta(descer));
        Assert.Equal((short)240, WindowGeometry.WheelDelta(subir));
        Assert.Equal(-7864320, WindowGeometry.WParamLow32(descer));
        Assert.Equal(0x00F00000, WindowGeometry.WParamLow32(subir));
        // Em processo de 32 bits o mesmo wParam chega com sinal estendido.
        Assert.Equal(-7864320, WindowGeometry.WParamLow32(-7864320L));
        Assert.Equal((short)-120, WindowGeometry.WheelDelta(-7864320L));
        // A mensagem da rodinha não é o atalho do overlay, nos dois sentidos.
        Assert.False(WindowGeometry.IsHotkey(WindowGeometry.WmMouseWheel,
            WindowGeometry.WParamLow32(descer), 0x5245));
        Assert.False(WindowGeometry.IsHotkey(WindowGeometry.WmMouseWheel,
            WindowGeometry.WParamLow32(subir), 0x5245));
        // E o atalho continua reconhecido pelo id nos bits baixos.
        Assert.True(WindowGeometry.IsHotkey(WindowGeometry.WmHotkey,
            WindowGeometry.WParamLow32(0x5245L), 0x5245));
        Assert.False(WindowGeometry.IsHotkey(WindowGeometry.WmHotkey,
            WindowGeometry.WParamLow32(0x5246L), 0x5245));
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
