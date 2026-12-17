using Xunit;

namespace ResetExplode.Tests;

/// <summary>Seleção conectados/fantasmas da página Maker.</summary>
public sealed class UsbScanRulesTests
{
    private static UsbDevice Dev(string name, bool present,
        string? port = null, string? maker = null) =>
        new() { Name = name, Present = present, Port = port, Maker = maker };

    private static List<UsbDevice> Sample() => new()
    {
        Dev("Arduino ligado", present: true, port: "COM3", maker: "Arduino"),
        Dev("Mouse ligado", present: true),
        Dev("CH340 fantasma", present: false, port: "COM5", maker: "CH340"),
        Dev("Teclado fantasma", present: false),
        Dev("FTDI fantasma", present: false, maker: "FTDI"),
    };

    [Fact]
    public void Padrao_SoRelevantes()
    {
        var sel = UsbScanRules.Select(Sample(), showAll: false);
        Assert.Equal(new[] { "Arduino ligado" },
            sel.Connected.Select(d => d.Name));
        Assert.Equal(new[] { "CH340 fantasma", "FTDI fantasma" },
            sel.Shown.Select(d => d.Name));
        Assert.Equal(3, sel.Ghosts);
    }

    [Fact]
    public void MostrarTodos_NaoAfetaConectados()
    {
        var sel = UsbScanRules.Select(Sample(), showAll: true);
        Assert.Equal(new[] { "Arduino ligado" },
            sel.Connected.Select(d => d.Name));
        Assert.Equal(3, sel.Shown.Count);
        Assert.Equal(3, sel.Ghosts);
    }

    [Fact]
    public void MesmasReferenciasEOrdem()
    {
        var devices = Sample();
        var sel = UsbScanRules.Select(devices, showAll: true);
        Assert.Same(devices[0], sel.Connected[0]);
        Assert.Same(devices[2], sel.Shown[0]);
        Assert.Same(devices[3], sel.Shown[1]);
        Assert.Same(devices[4], sel.Shown[2]);
    }

    [Fact]
    public void Vazio()
    {
        var sel = UsbScanRules.Select(new List<UsbDevice>(), showAll: false);
        Assert.Empty(sel.Connected);
        Assert.Empty(sel.Shown);
        Assert.Equal(0, sel.Ghosts);
    }

    [Fact]
    public void PreserveSelection_DesmarcadoNaoVoltaMarcado()
    {
        var antes = new List<UsbDevice>
        {
            new() { InstanceId = "USB\\VID_1", Selected = false },
            new() { InstanceId = "USB\\VID_2", Selected = true },
        };
        var depois = new List<UsbDevice>
        {
            new() { InstanceId = "usb\\vid_1", Selected = true },
            new() { InstanceId = "USB\\VID_2", Selected = false },
            new() { InstanceId = "USB\\VID_3", Selected = true },
        };
        UsbScanRules.PreserveSelection(antes, depois);
        Assert.False(depois[0].Selected);
        Assert.True(depois[1].Selected);
        Assert.True(depois[2].Selected); // novo: pré-marcação vale
    }
}
