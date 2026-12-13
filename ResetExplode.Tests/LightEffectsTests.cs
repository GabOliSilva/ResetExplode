using Xunit;

namespace ResetExplode.Tests;

/// <summary>Efeitos de iluminação: HSV, matizes por sensor, respiração, brilho e suavização.</summary>
public sealed class LightEffectsTests
{
    [Theory]
    [InlineData(0, 255, 0, 0)]
    [InlineData(60, 255, 255, 0)]
    [InlineData(120, 0, 255, 0)]
    [InlineData(180, 0, 255, 255)]
    [InlineData(240, 0, 0, 255)]
    [InlineData(300, 255, 0, 255)]
    [InlineData(360, 255, 0, 0)]  // dá a volta
    [InlineData(-120, 0, 0, 255)] // negativo também
    public void Hsv_CoresPrimarias(double h, byte r, byte g, byte b) =>
        Assert.Equal((r, g, b), LightEffects.Hsv(h, 1, 1));

    [Fact]
    public void Hsv_SaturacaoValorEValorRuim()
    {
        Assert.Equal(((byte)255, (byte)255, (byte)255), LightEffects.Hsv(0, 0, 1)); // sem saturação: branco
        Assert.Equal(((byte)0, (byte)0, (byte)0), LightEffects.Hsv(0, 1, 0));
        Assert.Equal(((byte)128, (byte)128, (byte)128), LightEffects.Hsv(0, 0, 0.5));
        Assert.Equal(LightEffects.Hsv(0, 1, 1), LightEffects.Hsv(0, 2, 2)); // limitado a 1
        Assert.Equal(((byte)0, (byte)0, (byte)0), LightEffects.Hsv(double.NaN, double.NaN, double.NaN));
    }

    [Theory]
    [InlineData(0, 120)]
    [InlineData(50, 60)]
    [InlineData(100, 0)]
    [InlineData(150, 0)]
    [InlineData(-10, 120)]
    public void HueForLoad_VerdeParaVermelho(double load, double expected) =>
        Assert.Equal(expected, LightEffects.HueForLoad(load));

    [Theory]
    [InlineData(20, 240)]
    [InlineData(35, 240)]
    [InlineData(60, 120)]
    [InlineData(85, 0)]
    [InlineData(110, 0)]
    public void HueForTemperature_AzulParaVermelho(double celsius, double expected) =>
        Assert.Equal(expected, LightEffects.HueForTemperature(celsius));

    [Fact]
    public void BreathFactor_EntreQuatroECemPorCento()
    {
        Assert.Equal(0.04, LightEffects.BreathFactor(0, 1), precision: 10);
        Assert.Equal(1, LightEffects.BreathFactor(5, 1), precision: 10); // meio período de 10 s
        for (double t = 0; t < 20; t += 0.37)
            Assert.InRange(LightEffects.BreathFactor(t, 3), 0.04, 1);
    }

    [Fact]
    public void RainbowHue_E_Scale_E_Smooth()
    {
        Assert.Equal(180, LightEffects.RainbowHue(0.5, 0, 1));
        Assert.Equal(360, LightEffects.RainbowHue(0, 10, 1));
        Assert.Equal(((byte)100, (byte)50, (byte)0), LightEffects.Scale((200, 100, 0), 0.5));
        Assert.Equal(((byte)200, (byte)100, (byte)0), LightEffects.Scale((200, 100, 0), 2));
        Assert.Equal(((byte)0, (byte)0, (byte)0), LightEffects.Scale((200, 100, 0), double.NaN));
        Assert.Equal(50, LightEffects.Smooth(float.NaN, 50));
        Assert.Equal(54, LightEffects.Smooth(50, 100), precision: 4);
    }
}
