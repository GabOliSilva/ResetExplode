using System.Globalization;
using LibreHardwareMonitor.Hardware;
using System.IO;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>Apresentação pura da aba de integração.</summary>
public sealed class IntegPresentationTests
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    [Fact]
    public void DiagLog_Limita80Linhas()
    {
        var log = new DiagLog();
        string text = "";
        for (int i = 0; i < 85; i++)
            text = log.Add(new DateTime(2026, 12, 13, 8, 0, 0), $"linha {i}", Inv);
        Assert.Equal(80, log.Count);
        Assert.StartsWith("08:00:00  linha 5", text);
        Assert.EndsWith("linha 84", text);
    }

    [Fact]
    public void StatusDasPontes()
    {
        Assert.Equal(9, IntegPresentation.Swatches.Length);
        Assert.Contains("Nenhum dispositivo", IntegPresentation.DevicesHint(0, 0));
        Assert.Equal("2 dispositivos, 30 LEDs no total. Desmarque o que não quer controlar.",
            IntegPresentation.DevicesHint(2, 30));
        Assert.Contains("Enable SDK", IntegPresentation.CorsairConnectFailedText("erro"));
        Assert.Contains("nenhum dispositivo foi listado",
            IntegPresentation.CorsairConnectedText(0, 0));
        Assert.Equal("Conectado ao iCUE · 2 dispositivos, 30 LEDs.",
            IntegPresentation.CorsairConnectedText(2, 30));
        Assert.True(IntegPresentation.CorsairIsConnected(6));
        Assert.True(IntegPresentation.CorsairIsTerminal(3));
        Assert.False(IntegPresentation.CorsairIsTerminal(1));
        Assert.Contains("SDK Server", IntegPresentation.OpenRgbStatusText("sem servidor", false));
        Assert.Equal("OpenRGB: ok", IntegPresentation.OpenRgbStatusText("ok", true));
        Assert.Equal("ABRIR O OPENRGB", IntegPresentation.OpenRgbButtonText(true));
        Assert.Equal("BAIXAR O OPENRGB", IntegPresentation.OpenRgbButtonText(false));
        Assert.Contains("C:\\sdk", IntegPresentation.SdkInstallPrompt("C:\\sdk"));
    }

    [Fact]
    public void DiagnosticoCorsairEControle()
    {
        string diag = IntegPresentation.CorsairDeviceDiag("Teclado", "K70",
            "123456789012345678", 100, 100, 1, 5, 0.5, "lidos", Inv);
        Assert.DoesNotContain("12345678901234", diag);
        Assert.Contains("LED[0]=#5 x=0.50", diag);
        Assert.Contains("sem LEDs lidos", IntegPresentation.CorsairDeviceDiag(
            "Hub", "LINK", "abc", 0, 0, 2, null, null, "nada", Inv));
        Assert.Equal("Controlando 2 dispositivos.",
            IntegPresentation.RunHint(2, Array.Empty<string>()));
        Assert.Contains("com avisos: A: erro; B: erro",
            IntegPresentation.RunHint(2, new[] { "A: erro", "B: erro" }));
        Assert.Equal("A: erro", IntegPresentation.ProblemText("A", "erro"));
    }

    [Fact]
    public void SlidersEfeitoETick()
    {
        Assert.Equal(((byte)255, (byte)0, (byte)128),
            IntegPresentation.RgbFromSliders(255.9, 0, 128.2));
        Assert.Equal("80%", IntegPresentation.BrightnessText(80.4, Inv));
        Assert.Equal("5", IntegPresentation.SpeedText(5.4, Inv));
        Assert.Equal(70f, IntegPresentation.RawLiveValue("cpu", 70, 60, 50));
        Assert.Equal(60f, IntegPresentation.RawLiveValue("gpu", 70, 60, 50));
        Assert.Equal(50f, IntegPresentation.RawLiveValue("load", 70, 60, 50));
        Assert.Null(IntegPresentation.RawLiveValue("static", 70, 60, 50));
        Assert.True(IntegPresentation.ShouldSkipDevice(false, 10, false, true));
        Assert.True(IntegPresentation.ShouldSkipDevice(true, 0, false, true));
        Assert.True(IntegPresentation.ShouldSkipDevice(true, 10, true, false));
        Assert.False(IntegPresentation.ShouldSkipDevice(true, 10, true, true));
        Assert.True(IntegPresentation.ShouldReportError(null, 0));
        Assert.False(IntegPresentation.ShouldReportError(0, 0));
        Assert.True(IntegPresentation.ShouldReportError(0, 5));
    }

    [Fact]
    public void OpenRgb_OrdemDosCandidatos()
    {
        var dirs = IntegPresentation.OpenRgbCandidateDirs(
            @"C:\Program Files", @"C:\Program Files (x86)", @"C:\Users\x\AppData\Local",
            new List<(string, IReadOnlyList<string>)>
            {
                (@"C:\Users\x\Downloads\OpenRGB_1", new[] { @"C:\Users\x\Downloads\OpenRGB_1\bin" }),
            },
            new List<(string, IReadOnlyList<string>)>
            {
                (@"C:\Users\x\Desktop\OpenRGB", Array.Empty<string>()),
            });
        Assert.Equal(new[]
        {
            @"C:\Program Files\OpenRGB",
            @"C:\Program Files (x86)\OpenRGB",
            @"C:\Users\x\AppData\Local\Programs\OpenRGB",
            @"C:\Users\x\Downloads\OpenRGB_1",
            @"C:\Users\x\Downloads\OpenRGB_1\bin",
            @"C:\Users\x\Desktop\OpenRGB",
        }, dirs);
    }

    [Fact]
    public void GpuTemperatura_PrefereCorePositivo()
    {
        static SensorRow Row(HardwareType hw, string name, SensorType type, float? value)
        {
            var row = new SensorRow { HardwareType = hw, Name = name, Type = type };
            row.Update(value, null, null);
            return row;
        }
        var rows = new[]
        {
            Row(HardwareType.Cpu, "CPU Core", SensorType.Temperature, 90f),
            Row(HardwareType.GpuNvidia, "GPU Hot Spot", SensorType.Temperature, 80f),
            Row(HardwareType.GpuNvidia, "GPU Core", SensorType.Temperature, 0f),
            Row(HardwareType.GpuAmd, "GPU Core", SensorType.Temperature, 65f),
            Row(HardwareType.GpuIntel, "GPU Core", SensorType.Load, 99f),
        };
        Assert.Equal(65f, IntegPresentation.PickGpuTemperature(rows));
        Assert.Null(IntegPresentation.PickGpuTemperature(Array.Empty<SensorRow>()));
        Assert.Null(IntegPresentation.PickGpuTemperature(new[]
        {
            Row(HardwareType.GpuNvidia, "GPU Core", SensorType.Temperature, null),
        }));
    }

    [Fact]
    public void SelecaoAposReconstruir()
    {
        var previous = new[] { ("a", true), ("b", false), ("c", false) };
        var selected = IntegPresentation.SelectedAfterRebuild(
            previous, new[] { "a", "b", "d", "b" });
        Assert.Equal(new[] { true, false, true, false }, selected);
        Assert.Equal(new[] { true, true },
            IntegPresentation.SelectedAfterRebuild(
                Array.Empty<(string, bool)>(), new[] { "x", "y" }));
    }

    [Fact]
    public void OpenRgb_PastaPadraoNaoPedeConfirmacaoDownloadsPede()
    {
        Assert.True(IntegPresentation.IsStandardOpenRgbPath(
            @"C:\Program Files\OpenRGB\OpenRGB.exe", @"C:\Program Files", @"C:\Program Files (x86)"));
        // Programs do usuário é gravável sem administrador: confirma.
        Assert.False(IntegPresentation.IsStandardOpenRgbPath(
            @"C:\Users\x\AppData\Local\Programs\OpenRGB\OpenRGB.exe", @"C:\Program Files", @"C:\Program Files (x86)"));
        Assert.False(IntegPresentation.IsStandardOpenRgbPath(
            @"C:\Users\x\Downloads\OpenRGB\OpenRGB.exe", @"C:\Program Files", @"C:\Program Files (x86)"));
        // Prefixo parecido não conta como pasta padrão.
        Assert.False(IntegPresentation.IsStandardOpenRgbPath(
            @"C:\Program Files\OpenRGB-falso\OpenRGB.exe", @"C:\Program Files", @"C:\Program Files (x86)"));
        Assert.Contains(@"C:\Users\x\Downloads\OpenRGB\OpenRGB.exe",
            IntegPresentation.OpenRgbConfirmPrompt(@"C:\Users\x\Downloads\OpenRGB\OpenRGB.exe"));
    }
    [Fact]
    public void CurrentColorName_NomeiaAmostraOuRgb()
    {
        Assert.Equal("Cor atual: Azul, RGB 0, 80, 255",
            IntegPresentation.CurrentColorName(0, 80, 255));
        Assert.Equal("Cor atual: RGB 1, 2, 3",
            IntegPresentation.CurrentColorName(1, 2, 3));
    }
}

public sealed class DiagLogRedactionTests
{
    [Fact]
    public void DiagLog_RedigeCaminhoComUsuario()
    {
        var log = new DiagLog();
        string text = log.Add(new DateTime(2026, 12, 17, 1, 0, 0),
            @"iCUE · DLL: C:\Users\Joao Silva\AppData\Roaming\ResetExplode\iCUESDK.x64_2019.dll",
            System.Globalization.CultureInfo.InvariantCulture);
        Assert.DoesNotContain("Joao Silva", text);
    }

    [Fact]
    public void CorsairDeviceDiag_SemIdDoAparelho()
    {
        string diag = IntegPresentation.CorsairDeviceDiag(
            "Teclado", "K70", "ABCDEF1234567890XYZ", 10, 10, 1, 0, 0.5,
            "lido", System.Globalization.CultureInfo.InvariantCulture);
        Assert.DoesNotContain("ABCDEF", diag);
        Assert.DoesNotContain("id=", diag);
    }

    [Fact]
    public void Conexoes_DizemConectandoAntesDoPrimeiroAwait()
    {
        string raiz = GuardasContencaoTests.RaizPublica();
        string fonte = File.ReadAllText(Path.Combine(raiz, "MainWindow.Integ.cs"));
        int orgb = fonte.IndexOf("ConnectOrgbAsync", StringComparison.Ordinal);
        int orgbAwait = fonte.IndexOf("await Task.Run(() => _orgb.Connect", StringComparison.Ordinal);
        int orgbTexto = fonte.IndexOf("Conectando ao OpenRGB…", StringComparison.Ordinal);
        Assert.True(orgb >= 0 && orgbTexto > orgb && orgbTexto < orgbAwait);
        int razerTexto = fonte.IndexOf("Conectando ao Razer Synapse…", StringComparison.Ordinal);
        int razerAwait = fonte.IndexOf("await _razer.ConnectAsync()", StringComparison.Ordinal);
        Assert.True(razerTexto >= 0 && razerTexto < razerAwait);
    }
}
