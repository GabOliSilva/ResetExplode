using Xunit;

namespace ResetExplode.Tests;

/// <summary>Diff de dispositivos USB: entrou/saiu, composto, pendrive e supressão.</summary>
public sealed class UsbChangeDiffTests
{
    private static readonly DateTime Now = new(2026, 12, 13, 15, 0, 0);
    private static readonly DateTime LongAgo = Now.AddMinutes(-5);

    private static UsbDevice Dev(string id, string name, bool present = true,
                                 string? port = null, string? maker = null) =>
        new() { InstanceId = id, Name = name, Present = present, Port = port, Maker = maker };

    private static Dictionary<string, UsbDevice> Map(params UsbDevice[] devices) =>
        UsbChangeDiff.PresentMap(devices);

    [Fact]
    public void PresentMap_SoPresentesSemDuplicarCaixa()
    {
        var map = Map(Dev("USB\\VID_1", "a"), Dev("usb\\vid_1", "b"),
                      Dev("USB\\VID_2", "ausente", present: false), Dev("", "sem id"));
        var only = Assert.Single(map);
        Assert.Equal("a", only.Value.Name); // primeiro registro vence
    }

    [Theory]
    [InlineData(0, new string[0])]
    [InlineData(1, new[] { "A:" })]
    [InlineData(0b101, new[] { "A:", "C:" })]
    [InlineData(1 << 25, new[] { "Z:" })]
    public void LettersFromMask_Bits(int mask, string[] expected) =>
        Assert.Equal(expected, UsbChangeDiff.LettersFromMask(mask));

    [Fact]
    public void Diff_ConectadoComFabricante()
    {
        var r = UsbChangeDiff.Diff(Map(), new[] { Dev("1", "USB Serial", port: "COM3", maker: "CH340/CH341") },
                                   Now, LongAgo);
        Assert.Equal("Dispositivo USB conectado", r.ToastTitle);
        Assert.Equal("USB Serial · CH340/CH341", r.ToastText);
        Assert.Single(r.Present);
    }

    [Fact]
    public void Diff_FabricanteJaNoNome_NaoRepete()
    {
        var r = UsbChangeDiff.Diff(Map(), new[] { Dev("1", "arduino leonardo", maker: "Arduino") },
                                   Now, LongAgo);
        Assert.Equal("arduino leonardo", r.ToastText);
    }

    [Fact]
    public void Diff_Composto_AnunciaMaisDescritivo()
    {
        var r = UsbChangeDiff.Diff(Map(), new[]
        {
            Dev("1", "USB Composite Device"), Dev("2", "USB Hub"),
            Dev("3", "Arduino Leonardo", port: "COM5", maker: "Arduino"),
        }, Now, LongAgo);
        Assert.Equal("Arduino Leonardo", r.ToastText);
    }

    [Fact]
    public void Diff_Pendrive_NaoAnuncia()
    {
        var r = UsbChangeDiff.Diff(Map(), new[] { Dev("1", "USB Mass Storage Device") }, Now, LongAgo);
        Assert.Null(r.ToastTitle);
        var r2 = UsbChangeDiff.Diff(Map(Dev("1", "Dispositivo de Armazenamento USB")),
                                    Array.Empty<UsbDevice>(), Now, LongAgo);
        Assert.Null(r2.ToastTitle);
    }

    [Fact]
    public void Diff_Desconectado()
    {
        var r = UsbChangeDiff.Diff(Map(Dev("1", "Teclado")), Array.Empty<UsbDevice>(), Now, LongAgo);
        Assert.Equal("Dispositivo USB desconectado", r.ToastTitle);
        Assert.Equal("Teclado", r.ToastText);
        Assert.Empty(r.Present);
    }

    [Fact]
    public void Diff_EntrouESaiu_ConectadoVence()
    {
        var r = UsbChangeDiff.Diff(Map(Dev("1", "Velho")), new[] { Dev("2", "Novo") }, Now, LongAgo);
        Assert.Equal("Dispositivo USB conectado", r.ToastTitle);
        Assert.Equal("Novo", r.ToastText);
    }

    [Fact]
    public void Diff_SemMudanca_SemAviso()
    {
        var r = UsbChangeDiff.Diff(Map(Dev("USB\\A", "Mouse")), new[] { Dev("usb\\a", "Mouse") },
                                   Now, LongAgo);
        Assert.Null(r.ToastTitle);
    }

    [Fact]
    public void Diff_EventoDeVolumeRecente_Suprime()
    {
        var devices = new[] { Dev("1", "Mouse") };
        Assert.Null(UsbChangeDiff.Diff(Map(), devices, Now, Now.AddSeconds(-3)).ToastTitle);
        Assert.NotNull(UsbChangeDiff.Diff(Map(), devices, Now, Now.AddSeconds(-4)).ToastTitle);
        // Relógio retrocedendo não suprime para sempre.
        Assert.NotNull(UsbChangeDiff.Diff(Map(), devices, Now, Now.AddSeconds(30)).ToastTitle);
    }
}
