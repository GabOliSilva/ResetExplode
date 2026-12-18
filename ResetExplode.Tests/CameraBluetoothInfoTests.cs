using System.IO;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Identidade de câmera e Bluetooth (Win32_PnPEntity por classe):
/// classificação honesta (scanner não é câmera; pareado e
/// enumerador não são o rádio; serviço fora da lista fechada
/// fica fora), estado pelo código do Windows, versão de driver
/// sem virar versão da especificação e deduplicação pelo
/// DeviceID. Sem WMI.
/// </summary>
public sealed class CameraBluetoothInfoTests
{
    [Theory]
    [InlineData("Camera", true)]
    [InlineData("camera", true)]
    [InlineData("Image", true)]
    [InlineData("image", true)]
    [InlineData(" Image ", true)]
    [InlineData("MEDIA", false)]
    [InlineData("Unknown", false)]
    [InlineData(null, false)]
    [InlineData("", false)]
    public void IsCameraClass_SoCameraEImage(string? pnpClass, bool esperado)
    {
        Assert.Equal(esperado, CameraBluetoothInfo.IsCameraClass(pnpClass));
    }

    [Theory]
    [InlineData("Bluetooth", true)]
    [InlineData("bluetooth", true)]
    [InlineData(" Bluetooth ", true)]
    [InlineData("Net", false)]
    [InlineData("Unknown", false)]
    [InlineData(null, false)]
    [InlineData("", false)]
    public void IsBluetoothClass_SoBluetooth(string? pnpClass, bool esperado)
    {
        Assert.Equal(esperado, CameraBluetoothInfo.IsBluetoothClass(pnpClass));
    }

    [Fact]
    public void IsCameraName_ClasseCameraAceitaQualquerNome()
    {
        Assert.True(CameraBluetoothInfo.IsCameraName("Camera", "Integrated Webcam"));
        Assert.True(CameraBluetoothInfo.IsCameraName("Camera", "USB2.0 HD UVC WebCam"));
    }

    [Fact]
    public void IsCameraName_ClasseImageSoComProvaDeCameraNoNome()
    {
        Assert.True(CameraBluetoothInfo.IsCameraName("Image", "Logitech HD Webcam C920"));
        Assert.True(CameraBluetoothInfo.IsCameraName("Image", "USB Video Device"));
        Assert.True(CameraBluetoothInfo.IsCameraName("Image", "Integrated Camera"));
    }

    [Theory]
    [InlineData("EPSON Scanner DS-530")]
    [InlineData("Fujitsu ScanSnap iX1600")]
    [InlineData("Canon imageFORMULA DR-C240")]
    [InlineData("EPSON DS-530")]
    [InlineData("HP OfficeJet Pro 9020")]
    [InlineData("Dispositivo de imagem generico")]
    public void IsCameraName_ClasseImageScannerEMultifuncionalFicamFora(string nome)
    {
        Assert.False(CameraBluetoothInfo.IsCameraName("Image", nome));
    }

    [Fact]
    public void IsCameraName_SemNomeFicaForaNasDuasClasses()
    {
        Assert.False(CameraBluetoothInfo.IsCameraName("Image", null));
        Assert.False(CameraBluetoothInfo.IsCameraName("Camera", null));
        Assert.False(CameraBluetoothInfo.IsCameraName("Camera", "Unknown"));
    }

    [Fact]
    public void IsBluetoothRadio_RadioUsbEPciReaisEntram()
    {
        Assert.True(CameraBluetoothInfo.IsBluetoothRadio(
            @"USB\VID_8087&PID_0AAA\5&1234", "Intel(R) Wireless Bluetooth(R)", "BTHUSB"));
        Assert.True(CameraBluetoothInfo.IsBluetoothRadio(
            @"USB\VID_0BDA&PID_B00C\00E04C000001", "Realtek Bluetooth Adapter", "BTHUSB"));
        Assert.True(CameraBluetoothInfo.IsBluetoothRadio(
            @"PCI\VEN_8086&DEV_2723\4&555", "Intel(R) Wireless Bluetooth(R)", "BthHci"));
        // Sem serviço exposto, barramento físico + nome bastam.
        Assert.True(CameraBluetoothInfo.IsBluetoothRadio(
            @"USB\VID_8087&PID_0AAA\5&1234", "Intel(R) Wireless Bluetooth(R)", null));
    }

    [Fact]
    public void IsBluetoothRadio_PareadoFicaForaPeloBarramentoVirtual()
    {
        Assert.False(CameraBluetoothInfo.IsBluetoothRadio(
            @"BTHLE\DEV_001122334455\7&999", "Meu Celular", "BthLEEnum"));
        Assert.False(CameraBluetoothInfo.IsBluetoothRadio(
            @"BTH\MS_BTHBRB\6&111", "Bluetooth Device", "BthEnum"));
    }

    [Theory]
    [InlineData("BthEnum")]
    [InlineData("BthLEEnum")]
    [InlineData("BthPan")]
    [InlineData("ServicoVirtualQualquer")]
    public void IsBluetoothRadio_ServicoForaDaListaFechaMesmoComNomeInocente(string servico)
    {
        // Isolado: barramento físico e nome inocente — só o serviço barra.
        Assert.False(CameraBluetoothInfo.IsBluetoothRadio(
            @"USB\VID_8087&PID_0AAA\5&1234", "Adaptador Sem Fio Generico", servico));
    }

    [Fact]
    public void IsBluetoothRadio_NomeDeServicoOuEnumeradorFicaFora()
    {
        Assert.False(CameraBluetoothInfo.IsBluetoothRadio(
            @"USB\VID_8087&PID_0AAA\5&1234", "Microsoft Bluetooth Enumerator", "BTHUSB"));
        Assert.False(CameraBluetoothInfo.IsBluetoothRadio(
            @"USB\VID_8087&PID_0AAA\5&1234", "Bluetooth Device (RFCOMM Protocol TDI)", "BTHUSB"));
        Assert.False(CameraBluetoothInfo.IsBluetoothRadio(
            @"USB\VID_8087&PID_0AAA\5&1234", "Bluetooth Personal Area Network", "BTHUSB"));
        Assert.False(CameraBluetoothInfo.IsBluetoothRadio(null, "Intel Bluetooth", "BTHUSB"));
        Assert.False(CameraBluetoothInfo.IsBluetoothRadio(
            @"USB\VID_8087&PID_0AAA\5&1234", null, "BTHUSB"));
    }

    [Fact]
    public void DisplayName_NomeRealPassaLimpoESemNomeUsaFabricante()
    {
        Assert.Equal("Integrated Webcam",
            CameraBluetoothInfo.DisplayName("Integrated Webcam", "Realtek"));
        Assert.Equal("Realtek",
            CameraBluetoothInfo.DisplayName(null, "Realtek Semiconductor Corp."));
        Assert.Null(CameraBluetoothInfo.DisplayName("Unknown", "Unknown"));
        Assert.Null(CameraBluetoothInfo.DisplayName(null, null));
    }

    [Fact]
    public void MakerLine_RedundanteNulaESemFabricante()
    {
        Assert.Null(CameraBluetoothInfo.MakerLine(
            "Realtek Bluetooth Adapter", "Realtek Semiconductor Corp."));
        Assert.Equal("Logitech", CameraBluetoothInfo.MakerLine(
            "HD Pro Webcam C920", "Logitech Inc."));
        Assert.Null(CameraBluetoothInfo.MakerLine("HD Pro Webcam C920", null));
        Assert.Equal("Logitech", CameraBluetoothInfo.MakerLine(null, "Logitech Inc."));
    }

    [Theory]
    [InlineData(0, "Funcionando")]
    [InlineData(22, "Desativado no Windows")]
    [InlineData(28, "Com problema (código 28 relatado pelo Windows)")]
    [InlineData(43, "Com problema (código 43 relatado pelo Windows)")]
    public void StatusText_CodigosDocumentadosESemTraducaoInventada(int code, string esperado)
    {
        Assert.Equal(esperado, CameraBluetoothInfo.StatusText(code));
    }

    [Fact]
    public void StatusText_CodigoAusenteViraAusencia()
    {
        Assert.Null(CameraBluetoothInfo.StatusText(-1));
    }

    [Fact]
    public void DriverVersionText_VersaoRealPassaELixoViraAusencia()
    {
        Assert.Equal("10.0.22621.1", CameraBluetoothInfo.DriverVersionText("10.0.22621.1"));
        Assert.Equal("1234567890.1234567890.1234567890.1234567",
            CameraBluetoothInfo.DriverVersionText("1234567890.1234567890.1234567890.1234567"));
        Assert.Null(CameraBluetoothInfo.DriverVersionText("1234567890.1234567890.1234567890.12345678"));
        Assert.Null(CameraBluetoothInfo.DriverVersionText("0.0.0.0"));
        Assert.Null(CameraBluetoothInfo.DriverVersionText("10"));
        Assert.Null(CameraBluetoothInfo.DriverVersionText(null));
        Assert.Null(CameraBluetoothInfo.DriverVersionText("Unknown"));
    }

    [Fact]
    public void DedupeKey_MesmoDeviceIdRepeteMesmoComCaixaENomeDiferentes()
    {
        Assert.Equal(
            CameraBluetoothInfo.DedupeKey(@"USB\VID_04F2&PID_B6B0\0001", "Integrated Webcam"),
            CameraBluetoothInfo.DedupeKey(@"usb\vid_04f2&pid_b6b0\0001", "Outro nome"));
    }

    [Fact]
    public void DedupeKey_WebcamInternaECameraUsbCoexistem()
    {
        string? interna = CameraBluetoothInfo.DedupeKey(
            @"USB\VID_04F2&PID_B6B0\0001", "Integrated Webcam");
        string? externa = CameraBluetoothInfo.DedupeKey(
            @"USB\VID_046D&PID_082D\0002", "Logitech HD Pro Webcam C920");
        Assert.NotNull(interna);
        Assert.NotNull(externa);
        Assert.NotEqual(interna, externa);
    }

    [Fact]
    public void DedupeKey_SemDeviceIdUsaNomeESemNadaViraNula()
    {
        Assert.Equal(
            CameraBluetoothInfo.DedupeKey(null, "Integrated Webcam"),
            CameraBluetoothInfo.DedupeKey("", "integrated webcam"));
        Assert.Null(CameraBluetoothInfo.DedupeKey(null, null));
        Assert.Null(CameraBluetoothInfo.DedupeKey("Unknown", "Unknown"));
    }

    [Fact]
    public void SecaoCameraBluetooth_ColetaPeloPnpFiltraEDegradaParaAusenciaSemErro()
    {
        string raiz = GuardasContencaoTests.RaizPublica();
        string cs = File.ReadAllText(Path.Combine(raiz, "SystemInfoCollector.cs"));
        Assert.Contains("Win32_PnPEntity", cs);
        Assert.Contains("PNPClass = 'Camera'", cs);
        Assert.Contains("PNPClass = 'Bluetooth'", cs);
        Assert.Contains("CameraBluetoothInfo.IsCameraName", cs);
        Assert.Contains("CameraBluetoothInfo.IsBluetoothRadio", cs);
        Assert.Contains("SignedCameraBluetoothDriverVersions", cs);
        Assert.Contains("DeviceClass = '{deviceClass}'", cs);
        Assert.Contains("CameraBluetoothInfo.ShouldShowAbsence(collected)", cs);
        Assert.Contains("n.Add(CameraBluetoothInfo.AbsenceText)", cs);
    }

    [Fact]
    public void Ausencia_SoQuandoNadaColetado()
    {
        Assert.True(CameraBluetoothInfo.ShouldShowAbsence(0));
        Assert.True(CameraBluetoothInfo.ShouldShowAbsence(-1));
        Assert.False(CameraBluetoothInfo.ShouldShowAbsence(1));
        Assert.Equal("Não identificado", CameraBluetoothInfo.AbsenceText);
    }
}
