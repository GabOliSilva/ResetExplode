using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Periféricos (restante do I-13, Win32_PnPEntity por classe):
/// teclado/mouse pela classe com virtuais de VM/acesso remoto/
/// streaming fora, touchpad só com prova no nome, impressora só
/// na classe Printer com as virtuais de software fora, código 45
/// (não conectado) fora e genérico de composto sem modelo
/// chutado. Sem WMI.
/// </summary>
public sealed class PeripheralInfoTests
{
    [Theory]
    [InlineData("Keyboard", true)]
    [InlineData(" keyboard ", true)]
    [InlineData("Mouse", false)]
    [InlineData(null, false)]
    public void IsKeyboardClass_SoKeyboard(string? pnpClass, bool esperado)
    {
        Assert.Equal(esperado, PeripheralInfo.IsKeyboardClass(pnpClass));
    }

    [Theory]
    [InlineData("Printer", true)]
    [InlineData("printer", true)]
    [InlineData("PrintQueue", false)]
    [InlineData("Image", false)]
    [InlineData(null, false)]
    public void IsPrinterClass_SoPrinterPrintQueueFora(string? pnpClass, bool esperado)
    {
        Assert.Equal(esperado, PeripheralInfo.IsPrinterClass(pnpClass));
    }

    [Fact]
    public void KindText_TecladoEMouseReaisEntram()
    {
        Assert.Equal("Teclado", PeripheralInfo.KindText(
            "Keyboard", @"ACPI\PNP0303\0", "Standard PS/2 Keyboard", "i8042prt"));
        Assert.Equal("Teclado", PeripheralInfo.KindText(
            "Keyboard", @"USB\VID_046D&PID_C31C\0", "Logitech USB Keyboard", "kbdhid"));
        Assert.Equal("Mouse", PeripheralInfo.KindText(
            "Mouse", @"USB\VID_046D&PID_C077\0", "Logitech USB Optical Mouse", "mouhid"));
    }

    [Fact]
    public void KindText_PerifericoBluetoothEntra()
    {
        // Diferença deliberada para o rádio do I-12: a ficha é do
        // periférico, não do rádio — sem fio entra.
        Assert.Equal("Mouse", PeripheralInfo.KindText(
            "Mouse", @"HID\BTHENUM\{00001124}\0", "MX Master 3", "mouhid"));
    }

    [Theory]
    [InlineData("Keyboard", @"VMBUS\{0000}\0", "Microsoft Hyper-V Virtual Keyboard", null)]
    [InlineData("Keyboard", @"ROOT\RDP_KBD\0000", "Terminal Server Keyboard Driver", null)]
    [InlineData("Mouse", @"USB\VID_0000\0", "Parsec Virtual Mouse", "mouhid")]
    [InlineData("Mouse", @"USB\VID_0000\0", "TeamViewer Mouse", "mouhid")]
    [InlineData("Mouse", @"PCI\VEN_15AD\0", "VMware Pointing Device", "mouclass")]
    [InlineData("Mouse", @"SWD\VHID\0", "HID-compliant mouse", "mouhid")]
    public void KindText_VirtuaisDeVmERemotoFicamFora(
        string pnpClass, string deviceId, string name, string? service)
    {
        Assert.Null(PeripheralInfo.KindText(pnpClass, deviceId, name, service));
    }

    [Fact]
    public void KindText_ServicoForaDaListaBarraComNomeInocente()
    {
        Assert.Null(PeripheralInfo.KindText(
            "Keyboard", @"USB\VID_1234\0", "USB Keyboard", "servicodesconhecido"));
        Assert.Null(PeripheralInfo.KindText(
            "Mouse", @"USB\VID_1234\0", "USB Mouse", "kbdhid"));
        // Serviço ausente não barra: o Windows às vezes não expõe.
        Assert.Equal("Teclado", PeripheralInfo.KindText(
            "Keyboard", @"USB\VID_1234\0", "USB Keyboard", null));
    }

    [Theory]
    [InlineData("Mouse", "Synaptics TouchPad", "Touchpad")]
    [InlineData("Mouse", "ELAN Input Device", "Touchpad")]
    [InlineData("HIDClass", "HID-compliant touch pad", "Touchpad")]
    [InlineData("HIDClass", "Synaptics SMBus TouchPad", "Touchpad")]
    public void KindText_TouchpadSoComProvaNoNome(
        string pnpClass, string name, string esperado)
    {
        Assert.Equal(esperado, PeripheralInfo.KindText(
            pnpClass, @"USB\VID_0000\0", name, null));
    }

    [Fact]
    public void KindText_SemProvaDeTouchpadNaoInventa()
    {
        // Precision Touchpad I2C genérico: ausência honesta.
        Assert.Null(PeripheralInfo.KindText(
            "HIDClass", @"ACPI\SYNA2B60\0", "I2C HID Device", null));
        Assert.Null(PeripheralInfo.KindText(
            "HIDClass", @"USB\VID_0000\0", "USB Input Device", null));
    }

    [Theory]
    [InlineData(@"USBPRINT\HP_LaserJet\0", "HP LaserJet Pro M404", "Impressora")]
    [InlineData(@"WSD\PRINTER\0", "EPSON ET-2850 Series", "Impressora")]
    public void KindText_ImpressoraFisicaERedeEntram(
        string deviceId, string name, string esperado)
    {
        Assert.Equal(esperado, PeripheralInfo.KindText(
            "Printer", deviceId, name, null));
    }

    [Theory]
    [InlineData("Printer", @"SWD\PRINTENUM\{0000}", "Microsoft Print to PDF")]
    [InlineData("Printer", @"SWD\PRINTENUM\{0000}", "Microsoft XPS Document Writer")]
    [InlineData("Printer", @"SWD\PRINTENUM\{0000}", "Send to OneNote 16")]
    [InlineData("Printer", @"SWD\PRINTENUM\{0000}", "Fax")]
    [InlineData("PrintQueue", @"USBPRINT\HP\0", "HP LaserJet Pro M404")]
    [InlineData("PrintQueue", @"SWD\PRINTENUM\{0000}", "Microsoft Print to PDF")]
    [InlineData("Printer", @"SWD\PRINTENUM\{0000}", "Impressora de Modelo Inventado")]
    public void KindText_ImpressorasVirtuaisEFilaFicamFora(
        string pnpClass, string deviceId, string name)
    {
        Assert.Null(PeripheralInfo.KindText(pnpClass, deviceId, name, null));
    }

    [Fact]
    public void KindText_SemNomeFicaFora()
    {
        Assert.Null(PeripheralInfo.KindText("Keyboard", @"USB\VID_1\0", null, "kbdhid"));
        Assert.Null(PeripheralInfo.KindText("Keyboard", @"USB\VID_1\0", "Unknown", "kbdhid"));
        Assert.Null(PeripheralInfo.KindText("Camera", @"USB\VID_1\0", "Webcam", null));
    }

    [Fact]
    public void IsDisconnected_SoCodigo45()
    {
        Assert.True(PeripheralInfo.IsDisconnected(45));
        Assert.False(PeripheralInfo.IsDisconnected(0));
        Assert.False(PeripheralInfo.IsDisconnected(22));
        Assert.False(PeripheralInfo.IsDisconnected(-1));
    }

    [Fact]
    public void GenericoEPai_FantasmaDeComposto()
    {
        Assert.True(PeripheralInfo.IsGenericName("HID Keyboard Device"));
        Assert.True(PeripheralInfo.IsGenericName("HID-compliant mouse"));
        Assert.False(PeripheralInfo.IsGenericName("Logitech USB Keyboard"));
        Assert.False(PeripheralInfo.IsGenericName(null));
        Assert.Equal(@"pai:USB\VID_046D&PID_C52B\6&123&0",
            PeripheralInfo.ParentKey(@"USB\VID_046D&PID_C52B\6&123&0&1"));
        // Irmãos do mesmo composto só diferem no último trecho.
        Assert.Equal(
            PeripheralInfo.ParentKey(@"USB\VID_046D&PID_C52B\6&123&0&1"),
            PeripheralInfo.ParentKey(@"USB\VID_046D&PID_C52B\6&123&0&2"));
        Assert.Null(PeripheralInfo.ParentKey(null));
        Assert.Null(PeripheralInfo.ParentKey("USB"));
    }

    [Theory]
    [InlineData(@"HID\BTHENUM\{00001124}\0", true)]
    [InlineData(@"BTHLE\DEV_001122334455\0", true)]
    [InlineData(@"USB\VID_046D&PID_C077\0", false)]
    [InlineData(@"ACPI\PNP0303\0", false)]
    [InlineData(null, false)]
    public void IsBluetoothBus_SoBarramentoBluetooth(string? deviceId, bool esperado)
    {
        Assert.Equal(esperado, PeripheralInfo.IsBluetoothBus(deviceId));
    }

    [Fact]
    public void SecaoPerifericos_ColetaPeloPnpSemCamposDeImpressoraIdentificadores()
    {
        string raiz = GuardasContencaoTests.RaizPublica();
        string cs = System.IO.File.ReadAllText(
            System.IO.Path.Combine(raiz, "SystemInfoCollector.cs"));
        Assert.Contains("PNPClass = 'Keyboard'", cs);
        Assert.Contains("PNPClass = 'Mouse'", cs);
        Assert.Contains("PNPClass = 'HIDClass'", cs);
        Assert.Contains("PNPClass = 'Printer'", cs);
        Assert.DoesNotContain("PrintQueue", cs);
        Assert.Contains("PeripheralInfo.KindText", cs);
        Assert.Contains("PeripheralInfo.IsDisconnected", cs);
        Assert.Contains("SignedPeripheralDriverVersions", cs);
        Assert.Contains("PeripheralInfo.ShouldShowAbsence(collected)", cs);
        // Campos de impressora que identificam a pessoa/casa não
        // são selecionados em consulta nenhuma da seção.
        Assert.DoesNotContain("ServerName", cs);
        Assert.DoesNotContain("ShareName", cs);
        Assert.DoesNotContain("PortName", cs);
    }

    [Fact]
    public void RegrasGenericasHerdadasDoI12()
    {
        Assert.Equal("Funcionando", PeripheralInfo.StatusText(0));
        Assert.Equal("Desativado no Windows", PeripheralInfo.StatusText(22));
        Assert.Null(PeripheralInfo.StatusText(-1));
        Assert.Equal("10.0.0.1", PeripheralInfo.DriverVersionText("10.0.0.1"));
        Assert.Null(PeripheralInfo.DriverVersionText("0.0.0.0"));
        Assert.Null(PeripheralInfo.DriverVersionText("texto"));
        Assert.Equal("Não identificado", PeripheralInfo.AbsenceText);
        Assert.True(PeripheralInfo.ShouldShowAbsence(0));
        Assert.False(PeripheralInfo.ShouldShowAbsence(1));
    }
}
