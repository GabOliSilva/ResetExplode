using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Limpeza USB: leitura de "COMn", fabricante por VID e a codificação de bits
/// do ComDB (reservas de número COM). Não enumera dispositivos nem grava o registro.
/// </summary>
public sealed class UsbCleanerTests
{
    [Theory]
    [InlineData("COM1", 1)]
    [InlineData("COM12", 12)]
    [InlineData("com3", 3)]
    [InlineData(" COM7 ", 7)]
    public void ParseCom_LeNumero(string text, int expected) =>
        Assert.Equal(expected, UsbCleaner.ParseCom(text));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("COM")]
    [InlineData("COM0")]
    [InlineData("COM-1")]
    [InlineData("LPT1")]
    [InlineData("COM3A")]
    public void ParseCom_InvalidoRetornaNulo(string? text) =>
        Assert.Null(UsbCleaner.ParseCom(text));

    [Theory]
    [InlineData("2341", "Arduino")]
    [InlineData("1a86", "CH340/CH341")]
    [InlineData("303A", "Espressif (ESP32)")]
    [InlineData(" 0403 ", "FTDI")]
    public void VendorName_Conhecidos(string vid, string name) =>
        Assert.Equal(name, UsbCleaner.VendorName(vid));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("FFFF")]
    public void VendorName_DesconhecidoRetornaNulo(string? vid) =>
        Assert.Null(UsbCleaner.VendorName(vid));

    [Fact]
    public void ComDb_IdaEVoltaPreservaPortas()
    {
        var ports = new[] { 1, 3, 4, 9, 20, 256 };
        var db = UsbCleaner.BuildComDb(ports, 32);
        Assert.Equal(32, db.Length);
        Assert.Equal(ports, UsbCleaner.ReservedPorts(db));
    }

    [Fact]
    public void ComDb_BitsNasPosicoesCertas()
    {
        // COM1 = bit 0 do byte 0; COM9 = bit 0 do byte 1.
        var db = UsbCleaner.BuildComDb(new[] { 1, 9 }, 32);
        Assert.Equal(0b0000_0001, db[0]);
        Assert.Equal(0b0000_0001, db[1]);
        Assert.All(db.Skip(2), b => Assert.Equal(0, b));
    }

    [Fact]
    public void ComDb_ForaDaFaixaIgnoradoETamanhoMinimo()
    {
        var db = UsbCleaner.BuildComDb(new[] { 0, -5, 257, 10000 }, 4);
        Assert.Equal(32, db.Length); // mínimo do Windows
        Assert.Empty(UsbCleaner.ReservedPorts(db));
        Assert.Empty(UsbCleaner.ReservedPorts(null));
        Assert.Empty(UsbCleaner.ReservedPorts(Array.Empty<byte>()));
    }

    [Fact]
    public void UsbDevice_DetalheJuntaCamposPresentes()
    {
        var device = new UsbDevice { Port = "COM5", Maker = "Arduino", Class = "Ports" };
        Assert.Equal("COM5 · Arduino · Portas seriais", device.Detail);
        Assert.Equal("", new UsbDevice().Detail);
    }

    [Theory]
    [InlineData("USB Serial Device", null, "USB Serial Device")]
    [InlineData(null, "CH340", "CH340")]
    [InlineData("  ", "  ", "Dispositivo sem nome identificado")]
    [InlineData(null, null, "Dispositivo sem nome identificado")]
    public void DisplayName_SemNomeNuncaMostraInstanceId(string? friendly, string? desc, string expected) =>
        Assert.Equal(expected, UsbCleaner.DisplayName(friendly, desc));

    [Theory]
    [InlineData("Ports", "Portas seriais")]
    [InlineData("USBDevice", "Dispositivo USB")]
    [InlineData("libusbK devices", "Dispositivo USB (libusbK)")]
    [InlineData("ClasseInventada", null)]
    [InlineData(null, null)]
    [InlineData("", null)]
    public void ClassText_TraduzEOmitDesconhecida(string? cls, string? expected) =>
        Assert.Equal(expected, UsbCleaner.ClassText(cls));

    [Fact]
    public void TetosDeVarreduraExistem()
    {
        Assert.Equal(100_000, UsbCleaner.MaxDeviceScan);
        Assert.Equal(16, MakerDrivers.MaxCatScan);
    }
}
