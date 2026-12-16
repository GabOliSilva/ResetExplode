using System.Globalization;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>Posicionamento e estado do overlay/toast.</summary>
public sealed class OverlayPlacementTests
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    [Fact]
    public void Corner_QuatroCantosEInvalido()
    {
        // Monitor 1920x1080 em (0,0), janela 300x200, margem 12.
        Assert.Equal((12, 12), OverlayPlacement.Corner("TL", 0, 0, 1920, 1080, 300, 200, 12));
        Assert.Equal((1608, 12), OverlayPlacement.Corner("TR", 0, 0, 1920, 1080, 300, 200, 12));
        Assert.Equal((12, 868), OverlayPlacement.Corner("BL", 0, 0, 1920, 1080, 300, 200, 12));
        Assert.Equal((1608, 868), OverlayPlacement.Corner("BR", 0, 0, 1920, 1080, 300, 200, 12));
        Assert.Equal((12, 12), OverlayPlacement.Corner("XX", 0, 0, 1920, 1080, 300, 200, 12));
        Assert.Equal((12, 12), OverlayPlacement.Corner(null, 0, 0, 1920, 1080, 300, 200, 12));
        // Monitor secundário à esquerda (coordenadas negativas).
        Assert.Equal((-1908, 12), OverlayPlacement.Corner("TL", -1920, 0, 0, 1080, 300, 200, 12));
        Assert.Equal(12, OverlayPlacement.Margin(1.0));
        Assert.Equal(18, OverlayPlacement.Margin(1.5));
    }

    [Fact]
    public void ToastERastreio()
    {
        Assert.Equal((1604.0, 864.0), OverlayPlacement.Toast(1920, 1080, 300, 200));
        Assert.False(OverlayPlacement.ShouldTrack(false, 10, 20));
        Assert.False(OverlayPlacement.ShouldTrack(true, 20, 20));
        Assert.True(OverlayPlacement.ShouldTrack(true, 10, 20));
    }

    [Fact]
    public void BuildView_ComJogo()
    {
        var f = new FrameStats(1, "jogo.exe", 120.4, 8.33, 90.2, Array.Empty<double>());
        var show = new HashSet<string> { "fps", "frametime", "low1", "graph", "game" };
        var v = OverlayPlacement.BuildView(f, 3, show, "14:05", Inv);
        Assert.True(v.FpsRow && v.Fps && v.FrameTime && v.Low && v.Graph);
        Assert.Equal(12, v.FrameTimeMarginLeft);
        Assert.Equal("120", v.FpsText);
        Assert.Equal("8.3 ms", v.FrameTimeText);
        Assert.Equal("1% low (10 s) 90", v.LowText);
        Assert.Equal("jogo.exe  ·  14:05", v.Footer);
        Assert.True(v.FooterVisible && v.RowsVisible);
    }

    [Fact]
    public void BuildView_SemJogoEPlaceholders()
    {
        var comFps = OverlayPlacement.BuildView(null, 0,
            new HashSet<string> { "fps", "game" }, null, Inv);
        Assert.Equal("—", comFps.FpsText);
        Assert.Equal("", comFps.FrameTimeText);
        Assert.Equal("aguardando jogo", comFps.LowText);
        Assert.False(comFps.FooterVisible);
        Assert.False(comFps.RowsVisible);
        var soFt = OverlayPlacement.BuildView(null, 0,
            new HashSet<string> { "frametime" }, null, Inv);
        Assert.True(soFt.FpsRow);
        Assert.False(soFt.Fps);
        Assert.Equal("— ms", soFt.FrameTimeText);
        Assert.Equal(0, soFt.FrameTimeMarginLeft);
    }

    [Fact]
    public void BuildView_ZeradoMostraSemLeitura()
    {
        var f = new FrameStats(1, "jogo.exe", 0, 0, 0, Array.Empty<double>());
        var v = OverlayPlacement.BuildView(f, 1,
            new HashSet<string> { "fps", "frametime", "low1" }, null, Inv);
        Assert.Equal("—", v.FpsText);
        Assert.Equal("— ms", v.FrameTimeText);
        Assert.Equal("1% low (10 s) —", v.LowText);
    }
}
