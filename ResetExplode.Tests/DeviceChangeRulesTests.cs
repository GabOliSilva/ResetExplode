using Xunit;

namespace ResetExplode.Tests;

/// <summary>Classificação do WM_DEVICECHANGE.</summary>
public sealed class DeviceChangeRulesTests
{
    [Fact]
    public void VolumeChegouESaiu()
    {
        Assert.Equal(DeviceChangeAction.VolumeArrived,
            DeviceChangeRules.Classify(0x8000, true, 2));
        Assert.Equal(DeviceChangeAction.VolumeRemoved,
            DeviceChangeRules.Classify(0x8004, true, 2));
    }

    [Fact]
    public void NaoVolumeOuSemPonteiro_Ignora()
    {
        // Chegada de interface (tipo 5) não vira aviso nem debounce.
        Assert.Equal(DeviceChangeAction.Ignore,
            DeviceChangeRules.Classify(0x8000, true, 5));
        Assert.Equal(DeviceChangeAction.Ignore,
            DeviceChangeRules.Classify(0x8000, false, null));
        Assert.Equal(DeviceChangeAction.Ignore,
            DeviceChangeRules.Classify(0x8004, true, null));
        Assert.Equal(DeviceChangeAction.Ignore,
            DeviceChangeRules.Classify(0x1234, true, 2));
    }

    [Fact]
    public void MudancaDeNos_ComparaComDebounce()
    {
        Assert.Equal(DeviceChangeAction.DevicesChanged,
            DeviceChangeRules.Classify(0x0007, false, null));
        Assert.Equal(DeviceChangeAction.DevicesChanged,
            DeviceChangeRules.Classify(0x0007, true, 2));
    }

    [Fact]
    public void LeituraDoTipo_SoChegadaRemocaoComPonteiro()
    {
        Assert.True(DeviceChangeRules.ShouldReadDeviceType(0x8000, true));
        Assert.True(DeviceChangeRules.ShouldReadDeviceType(0x8004, true));
        Assert.False(DeviceChangeRules.ShouldReadDeviceType(0x8000, false));
        Assert.False(DeviceChangeRules.ShouldReadDeviceType(0x0007, true));
    }
}
