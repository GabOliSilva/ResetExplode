using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Identificação de conectores USB/USB-C: geração só pelo nome
/// declarado, USB-C só com evidência UCSI/controladora, e nenhuma
/// contagem de conector físico que o Windows não expõe.
/// </summary>
public class UsbConnectorsTests
{
    [Theory]
    [InlineData("Intel(R) USB 3.0 eXtensible Host Controller - 1.0 (Microsoft)", "USB 3.0", 5.0)]
    [InlineData("AMD USB 3.10 eXtensible Host Controller - 1.10 (Microsoft)", "USB 3.1", null)]
    [InlineData("ASMedia USB 3.1 eXtensible Host Controller", "USB 3.1", null)]
    [InlineData("USB 3.2 Gen 2x2 Host Controller", "USB 3.2 Gen 2x2", 20.0)]
    [InlineData("USB 3.2 Gen 2 Host Controller", "USB 3.2 Gen 2", 10.0)]
    [InlineData("USB 3.1 Gen 1 Host Controller", "USB 3.1 Gen 1", 5.0)]
    [InlineData("Generic SuperSpeed USB Hub", "USB 3.0", 5.0)]
    [InlineData("Generic SuperSpeedPlus USB Hub", "USB 3.1 Gen 2", 10.0)]
    [InlineData("USB Root Hub (USB 3.0)", "USB 3.0", 5.0)]
    [InlineData("Standard Enhanced PCI to USB Host Controller", "USB 2.0", 0.48)]
    [InlineData("Intel(R) 82801G (ICH7 Family) USB Universal Host Controller", null, null)]
    [InlineData("VIA USB Enhanced Host Controller", "USB 2.0", 0.48)]
    [InlineData("Standard OpenHCD USB Host Controller", null, null)]
    [InlineData("OHCI Compliant Host Controller", "USB 1.1", 0.012)]
    [InlineData("USB4 Host Router", "USB4", null)]
    [InlineData("Thunderbolt(TM) Controller", "Thunderbolt", null)]
    [InlineData("Thunderbolt 4 Controller", "Thunderbolt 4", 40.0)]
    [InlineData("eXtensible Host Controller", "USB 3.x", null)]
    [InlineData("USB Composite Device", null, null)]
    [InlineData("USB Mass Storage Device", null, null)]
    [InlineData("", null, null)]
    [InlineData(null, null, null)]
    public void Classify_GeracaoSoPeloNomeDeclarado(
        string? name, string? label, double? gbps)
    {
        (string? actualLabel, double? actualGbps) = UsbConnectors.Classify(name);
        Assert.Equal(label, actualLabel);
        Assert.Equal(gbps, actualGbps);
    }

    [Fact]
    public void PlatformEvidence_UcsiControladoraTypeCEThunderbolt()
    {
        (bool ucsi, bool typeC, bool tb) = UsbConnectors.PlatformEvidence(
            new[] { "UCM-UCSI ACPI Device" });
        Assert.True(ucsi);
        Assert.False(typeC);
        Assert.False(tb);

        (ucsi, typeC, tb) = UsbConnectors.PlatformEvidence(
            new[] { "NVIDIA USB Type-C Port Policy Controller" });
        Assert.False(ucsi);
        Assert.True(typeC);

        // Aparelho plugado com USB-C no nome não prova porta da máquina.
        (ucsi, typeC, tb) = UsbConnectors.PlatformEvidence(
            new[] { "USB-C Docking Station", "Pen drive USB-C" });
        Assert.False(ucsi);
        Assert.False(typeC);

        (_, _, tb) = UsbConnectors.PlatformEvidence(
            new[] { "Thunderbolt(TM) Controller - 15D9" });
        Assert.True(tb);
    }

    [Fact]
    public void Build_LeituraVaziaViraSecaoVazia()
    {
        Assert.Empty(UsbConnectors.Build(null).Lines);
        Assert.Empty(UsbConnectors.Build(new UsbRawReading(
            Array.Empty<string?>(), Array.Empty<UsbHubReading>(),
            Array.Empty<UsbDeviceReading>(), Array.Empty<string?>())).Lines);
    }

    [Fact]
    public void Build_UcsiAfirmaUsbCSemInventarQuantidadeNemCarga()
    {
        UsbSection section = UsbConnectors.Build(new UsbRawReading(
            new[] { "Intel(R) USB 3.1 eXtensible Host Controller" },
            new[] { new UsbHubReading("USB Root Hub (USB 3.0)", 16) },
            Array.Empty<UsbDeviceReading>(),
            new[] { "UCM-UCSI ACPI Device" }));
        string text = string.Join("\n", section.Lines);
        Assert.Contains("pelo menos uma porta USB-C", text);
        Assert.Contains("não informa quantas são", text);
        Assert.Contains("16 portas lógicas declaradas", text);
        Assert.Contains("não é conector físico", text);
        Assert.Contains("não expõe quantos conectores físicos", text);
        Assert.DoesNotContain("carrega o notebook", text);
    }

    [Fact]
    public void Build_SemUcsiNaoNegaUsbC()
    {
        UsbSection section = UsbConnectors.Build(new UsbRawReading(
            new[] { "AMD USB 3.10 eXtensible Host Controller - 1.10 (Microsoft)" },
            Array.Empty<UsbHubReading>(),
            Array.Empty<UsbDeviceReading>(),
            Array.Empty<string?>()));
        string text = string.Join("\n", section.Lines);
        Assert.Contains("nenhum gerenciador de conectores USB-C", text);
        Assert.Contains("não prova que não exista porta USB-C", text);
        Assert.Contains("Barramentos detectados: USB 3.1.", text);
    }

    [Fact]
    public void Build_ControladorasRepetidasContamSemDuplicarLinha()
    {
        UsbSection section = UsbConnectors.Build(new UsbRawReading(
            new[]
            {
                "AMD USB 3.10 eXtensible Host Controller - 1.10 (Microsoft)",
                "AMD USB 3.10 eXtensible Host Controller - 1.10 (Microsoft)",
                "Standard Enhanced PCI to USB Host Controller",
            },
            Array.Empty<UsbHubReading>(),
            Array.Empty<UsbDeviceReading>(),
            Array.Empty<string?>()));
        string text = string.Join("\n", section.Lines);
        Assert.Contains("2× AMD USB 3.10", text);
        Assert.Contains("USB 3.1, USB 2.0 (até 480 Mbps)", text);
    }

    [Fact]
    public void Build_DispositivosComBarramentoSemNomeESingularPlural()
    {
        UsbSection one = UsbConnectors.Build(new UsbRawReading(
            new[] { "Intel(R) USB 3.0 eXtensible Host Controller" },
            Array.Empty<UsbHubReading>(),
            new[] { new UsbDeviceReading("USB Receiver", "USB 3.0") },
            Array.Empty<string?>()));
        string textOne = string.Join("\n", one.Lines);
        Assert.Contains("1 dispositivo USB conectado agora", textOne);
        Assert.Contains("• USB Receiver — barramento USB 3.0", textOne);
        Assert.Contains("não declara a velocidade negociada", textOne);

        UsbSection many = UsbConnectors.Build(new UsbRawReading(
            Array.Empty<string?>(),
            Array.Empty<UsbHubReading>(),
            new[]
            {
                new UsbDeviceReading(null, null),
                new UsbDeviceReading("  ", null),
                new UsbDeviceReading("Teclado USB", null),
            },
            Array.Empty<string?>()));
        string textMany = string.Join("\n", many.Lines);
        Assert.Contains("3 dispositivos USB conectados agora", textMany);
        Assert.Contains(
            "2× Dispositivo USB sem nome informado pelo Windows", textMany);
    }

    [Fact]
    public void Build_HubExternoEPortaDeclaradaAbsurdaIgnorada()
    {
        UsbSection section = UsbConnectors.Build(new UsbRawReading(
            new[] { "Intel(R) USB 3.0 eXtensible Host Controller" },
            new[]
            {
                new UsbHubReading("USB Root Hub (USB 3.0)", 999),
                new UsbHubReading("Generic SuperSpeed USB Hub", null),
            },
            Array.Empty<UsbDeviceReading>(),
            Array.Empty<string?>()));
        string text = string.Join("\n", section.Lines);
        Assert.Contains("1 hub raiz interno (parte das controladoras", text);
        Assert.Contains("Hub conectado: Generic SuperSpeed USB Hub", text);
        Assert.DoesNotContain("999", text);
    }

    [Fact]
    public void Build_AparelhoFinalNaClasseDeHubNaoViraHubConectado()
    {
        // Validação real com hub USB de verdade ligado: Generic USB
        // Hub é hub e continua hub com contagem; G403/mass storage na
        // classe Win32_USBHub são nó composite do aparelho.
        UsbSection section = UsbConnectors.Build(new UsbRawReading(
            new[] { "Intel(R) USB 3.0 eXtensible Host Controller" },
            new[]
            {
                new UsbHubReading("Generic USB Hub", null),
                new UsbHubReading("Generic USB Hub", null),
                new UsbHubReading("G403 HERO Gaming Mouse", null),
                new UsbHubReading("USB Mass Storage Device", null),
            },
            Array.Empty<UsbDeviceReading>(),
            Array.Empty<string?>()));
        string text = string.Join("\n", section.Lines);
        Assert.Contains("Hub conectado: 2× Generic USB Hub", text);
        Assert.DoesNotContain("Hub conectado: G403", text);
        Assert.DoesNotContain("Hub conectado: USB Mass Storage", text);
        Assert.Contains("Nó hub/composite do aparelho: G403 HERO Gaming Mouse", text);
        Assert.Contains("Nó hub/composite do aparelho: USB Mass Storage Device", text);
    }

    [Fact]
    public void CleanNames_DeduplicaIgnoraVazioEPlaceholder()
    {
        var names = UsbConnectors.CleanNames(new string?[]
        {
            "Generic USB Hub", "generic usb hub", "", null, "Unknown",
        });
        Assert.Single(names);
        Assert.Equal(("Generic USB Hub", 2), names[0]);
    }
}

public sealed class UsbTruncationTests
{
    private static UsbRawReading Raw(int devices, bool devTrunc = false,
        bool platTrunc = false, string?[]? platform = null) => new(
        new string?[] { "Intel(R) USB 3.0 eXtensible Host Controller" },
        Array.Empty<UsbHubReading>(),
        Enumerable.Range(1, devices)
            .Select(i => new UsbDeviceReading($"Mouse {i}", null)).ToList(),
        platform ?? Array.Empty<string?>(),
        devTrunc, platTrunc);

    [Fact]
    public void Build_TruncadoMostraMaisEMencionaLimite()
    {
        var section = UsbConnectors.Build(Raw(64, devTrunc: true));
        string text = string.Join("\n", section.Lines);
        Assert.Contains("64+ dispositivos USB conectados agora", text);
        Assert.Contains("pode haver mais", text);
        Assert.True(section.DevicesTruncated);
    }

    [Fact]
    public void Build_Exatamente64SemFlagNaoMostraMais()
    {
        var section = UsbConnectors.Build(Raw(64));
        string text = string.Join("\n", section.Lines);
        Assert.Contains("64 dispositivos USB conectados agora", text);
        Assert.DoesNotContain("64+", text);
        Assert.False(section.DevicesTruncated);
    }

    [Fact]
    public void Build_PlataformaTruncadaAmoleceAusenciaDeUsbC()
    {
        var section = UsbConnectors.Build(Raw(1, platTrunc: true));
        string text = string.Join("\n", section.Lines);
        Assert.Contains("entre os primeiros 64 registros examinados", text);
        Assert.True(section.PlatformTruncated);
    }

    [Fact]
    public void Build_PlataformaTruncadaComUcsiSegueNormal()
    {
        var section = UsbConnectors.Build(Raw(1, platTrunc: true,
            platform: new string?[] { "UCM-UCSI ACPI Device" }));
        string text = string.Join("\n", section.Lines);
        Assert.Contains("o firmware expõe o gerenciador", text);
        Assert.DoesNotContain("primeiros 64 registros", text);
    }

    [Fact]
    public void AddCapped_SoAlemDoTetoRecusa()
    {
        var list = new List<int>();
        for (int i = 0; i < 64; i++)
            Assert.True(UsbConnectors.AddCapped(list, i, 64));
        Assert.False(UsbConnectors.AddCapped(list, 64, 64));
        Assert.Equal(64, list.Count);
    }

    [Theory]
    [InlineData("Intel(R) USB 3.20 eXtensible Host Controller - 1.20 (Microsoft)",
        "Intel USB 3.20 controladora USB")]
    [InlineData("AMD USB 3.10 eXtensible Host Controller - 1.10 (Microsoft)",
        "AMD USB 3.10 controladora USB")]
    [InlineData("ASMedia USB 3.1 eXtensible Host Controller - 1.10 (Microsoft)",
        "ASMedia USB 3.1 controladora USB")]
    [InlineData(null, null)]
    [InlineData("To be filled by O.E.M.", null)]
    public void ControllerDisplayName_NomeLimpoTraduzido(string? raw, string? expected) =>
        Assert.Equal(expected, UsbConnectors.ControllerDisplayName(raw));
}
