using Xunit;

namespace ResetExplode.Tests;

/// <summary>Quadro de iluminação: cor por efeito, cor ao vivo e política de reenvio.</summary>
public sealed class LightFrameTests
{
    private static readonly (byte R, byte G, byte B) Base = (200, 100, 50);

    private static (byte R, byte G, byte B) Color(
        string? effect, (byte, byte, byte)? live = null,
        double ledX = 0, double t = 0, double speed = 1, double bright = 1) =>
        LightFrame.ColorFor(effect, Base, live, ledX, t, speed, bright);

    [Fact]
    public void ColorFor_EstaticoEDesconhecido()
    {
        Assert.Equal(Base, Color("static"));
        Assert.Equal(Base, Color("desconhecido"));
        Assert.Equal(Base, Color(null));
        Assert.Equal(Base, Color("CPU")); // ordinal: caixa diferente é estático
        Assert.Equal(((byte)100, (byte)50, (byte)25), Color("static", bright: 0.5));
        Assert.Equal(((byte)0, (byte)0, (byte)0), Color("static", bright: 0));
    }

    [Fact]
    public void ColorFor_OffApagaMesmoComBrilho()
    {
        Assert.Equal(((byte)0, (byte)0, (byte)0), Color("off", bright: 1));
    }

    [Fact]
    public void ColorFor_AoVivoUsaCorDoSensor()
    {
        (byte, byte, byte) live = (10, 20, 30);
        Assert.Equal(live, Color("cpu", live));
        Assert.Equal(live, Color("gpu", live));
        Assert.Equal(live, Color("load", live));
        Assert.Equal(((byte)0, (byte)0, (byte)0), Color("cpu", live: null));
    }

    [Fact]
    public void ColorFor_BreathERainbow()
    {
        // t=0: respiração no mínimo (4% da cor base, truncado por Scale).
        Assert.Equal(LightEffects.Scale(Base, LightEffects.BreathFactor(0, 1)), Color("breath"));
        // LED na posição 0, t=0: matiz 0 = vermelho puro.
        Assert.Equal(((byte)255, (byte)0, (byte)0), Color("rainbow", ledX: 0));
        // Meio do dispositivo: matiz 180 = ciano.
        Assert.Equal(((byte)0, (byte)255, (byte)255), Color("rainbow", ledX: 0.5));
    }

    [Fact]
    public void Live_SensorIndisponivelETextos()
    {
        var (color, text) = LightFrame.Live("cpu", null);
        Assert.Equal(((byte)0, (byte)0, (byte)40), color);
        Assert.Equal("Sensor indisponível.", text);
        Assert.Equal("CPU 72 °C", LightFrame.Live("cpu", 72).Text);
        Assert.Equal("GPU 65 °C", LightFrame.Live("gpu", 65).Text);
        Assert.Equal("CPU 40% de carga", LightFrame.Live("load", 40).Text);
        // 85 °C ou mais: vermelho; sem carga: verde.
        Assert.Equal(((byte)255, (byte)0, (byte)0), LightFrame.Live("gpu", 90).Color);
        Assert.Equal(((byte)0, (byte)255, (byte)0), LightFrame.Live("load", 0).Color);
    }

    [Theory]
    [InlineData("cpu", true)]
    [InlineData("gpu", true)]
    [InlineData("load", true)]
    [InlineData("static", false)]
    [InlineData(null, false)]
    public void IsLiveEffect_Efeitos(string? effect, bool expected) =>
        Assert.Equal(expected, LightFrame.IsLiveEffect(effect));

    [Fact]
    public void PoliticaDeReenvio_Fronteiras()
    {
        Assert.False(LightFrame.IsThrottled(haveLast: false, elapsedMs: 0, minIntervalMs: 100));
        Assert.True(LightFrame.IsThrottled(haveLast: true, elapsedMs: 99, minIntervalMs: 100));
        Assert.False(LightFrame.IsThrottled(haveLast: true, elapsedMs: 100, minIntervalMs: 100));

        Assert.False(LightFrame.IsDuplicateWithinWindow(false, 0, colorsEqual: true));
        Assert.True(LightFrame.IsDuplicateWithinWindow(true, 1999, colorsEqual: true));
        Assert.False(LightFrame.IsDuplicateWithinWindow(true, 2000, colorsEqual: true));
        Assert.False(LightFrame.IsDuplicateWithinWindow(true, 100, colorsEqual: false));
    }
}
