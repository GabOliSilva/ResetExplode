using System.IO;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Chipset e controladoras (ControllerInfo): chipset só casa
/// código da lista fechada como trecho do nome da placa-mãe
/// (com "(referência)"), controladora com nome/fabricante pela
/// régua de placeholder, estado/driver só nos valores
/// documentados e chave de deduplicação que mantém SATA, NVMe
/// e USB coexistindo e a mesma controladora em duas consultas
/// entrando uma vez só. Sem WMI.
/// </summary>
public sealed class ControllerInfoTests
{
    [Theory]
    [InlineData("PRIME A320M-K/BR", "A320 (referência)")]
    [InlineData("B75M-D3H", "B75 (referência)")]
    [InlineData("TUF GAMING B550M-PLUS", "B550 (referência)")]
    [InlineData("GA-H110M-H", "H110 (referência)")]
    [InlineData("ROG STRIX Z790-E GAMING WIFI", "Z790 (referência)")]
    [InlineData("B650 AORUS ELITE AX", "B650 (referência)")]
    [InlineData("prime a320m-k", "A320 (referência)")]
    public void ChipsetText_CodigoDoModeloViraReferencia(string? modelo, string esperado)
    {
        Assert.Equal(esperado, ControllerInfo.ChipsetText(modelo));
    }

    [Theory]
    [InlineData("H610M", "H610 (referência)")] // não casa com H61: o resto "0M" tem dígito
    [InlineData("X570S", "X570 (referência)")]
    public void ChipsetText_CodigoMaisLongoVencePrefixoCurto(string? modelo, string esperado)
    {
        Assert.Equal(esperado, ControllerInfo.ChipsetText(modelo));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Unknown")]
    [InlineData("To be filled by O.E.M.")]
    [InlineData("AN515-57")] // notebook: modelo comercial sem código de chipset
    [InlineData("A3200")] // dígito depois do código não é sufixo de formato
    [InlineData("0K2F4G")] // código interno de fabricante, sem chipset no nome
    [InlineData("MS-7D22")] // código interno MSI sem o nome comercial do chipset
    public void ChipsetText_SemCasamentoProvadoViraAusencia(string? modelo)
    {
        Assert.Null(ControllerInfo.ChipsetText(modelo));
    }

    [Fact]
    public void DisplayName_NomeRealPassaLimpo()
    {
        Assert.Equal("Standard SATA AHCI Controller",
            ControllerInfo.DisplayName("Standard SATA AHCI Controller", "Standard SATA AHCI Controller"));
        Assert.Equal("Standard NVM Express Controller",
            ControllerInfo.DisplayName("Standard NVM Express Controller", "(Standard NVM Express Controller)"));
    }

    [Fact]
    public void DisplayName_SemNomeUsaFabricanteEPlaceholderViraAusencia()
    {
        Assert.Equal("Intel",
            ControllerInfo.DisplayName(null, "Intel Corporation"));
        Assert.Null(ControllerInfo.DisplayName("Unknown", "Unknown"));
        Assert.Null(ControllerInfo.DisplayName(null, null));
    }

    [Fact]
    public void MakerLine_RedundanteQuandoNomeJaComecaComAMarca()
    {
        Assert.Null(ControllerInfo.MakerLine(
            "Intel(R) Chipset SATA/PCIe RST Premium Controller", "Intel Corporation"));
        Assert.Equal("Realtek", ControllerInfo.MakerLine(
            "SATA Controller", "Realtek Semiconductor Corp."));
        Assert.Null(ControllerInfo.MakerLine("SATA Controller", null));
    }

    [Theory]
    [InlineData("OK", "Funcionando")]
    [InlineData("Error", "Com problema (o Windows relatou erro)")]
    [InlineData("Degraded", "Funcionando com limitações")]
    [InlineData("Pred Fail", "Com problema (o Windows relatou erro)")]
    public void StatusText_EstadosDocumentados(string? status, string esperado)
    {
        Assert.Equal(esperado, ControllerInfo.StatusText(status));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Unknown")]
    [InlineData("Starting")]
    public void StatusText_ForaDoMapaViraAusencia(string? status)
    {
        Assert.Null(ControllerInfo.StatusText(status));
    }

    [Theory]
    [InlineData("10.0.19041.1", "10.0.19041.1")]
    [InlineData(" 17.11.0.1000 ", "17.11.0.1000")]
    public void DriverVersionText_VersaoNumericaPassa(string? v, string esperado)
    {
        Assert.Equal(esperado, ControllerInfo.DriverVersionText(v));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("0.0")]
    [InlineData("0.0.0.0")]
    [InlineData("versao do driver")]
    [InlineData("12")]
    [InlineData("12..1")]
    public void DriverVersionText_TextoOuZeradaViraAusencia(string? v)
    {
        Assert.Null(ControllerInfo.DriverVersionText(v));
    }

    [Fact]
    public void DedupeKey_PnpDistingueSataNvmeEUsb()
    {
        string? sata = ControllerInfo.DedupeKey(
            @"PCI\VEN_8086&DEV_2922", "Standard SATA AHCI Controller");
        string? nvme = ControllerInfo.DedupeKey(
            @"PCI\VEN_144D&DEV_A808", "Standard NVM Express Controller");
        string? usb = ControllerInfo.DedupeKey(
            @"PCI\VEN_1022&DEV_43D5", "AMD USB 3.10 eXtensible Host Controller");
        Assert.NotNull(sata);
        Assert.NotNull(nvme);
        Assert.NotNull(usb);
        Assert.NotEqual(sata, nvme);
        Assert.NotEqual(sata, usb);
        Assert.NotEqual(nvme, usb);
    }

    [Fact]
    public void DedupeKey_MesmoPnpEmDuasConsultasRepeteESemNadaViraNula()
    {
        Assert.Equal(
            ControllerInfo.DedupeKey(@"pci\ven_8086&dev_2922", "IDE Controller"),
            ControllerInfo.DedupeKey(@"PCI\VEN_8086&DEV_2922", "SCSI Controller"));
        Assert.Null(ControllerInfo.DedupeKey(null, null));
        Assert.Null(ControllerInfo.DedupeKey("Unknown", "Unknown"));
    }

    [Fact]
    public void SecaoChipsetEControladoras_ColetaPeloWmiEDegradaParaAusenciaSemErro()
    {
        string raiz = GuardasContencaoTests.RaizPublica();
        string cs = File.ReadAllText(Path.Combine(raiz, "SystemInfoCollector.cs"));
        Assert.Contains("Win32_SCSIController", cs);
        Assert.Contains("Win32_IDEController", cs);
        Assert.Contains("Win32_USBController", cs);
        Assert.Contains("Win32_PnPSignedDriver", cs);
        Assert.Contains("ControllerInfo.ShouldShowAbsence(collected)", cs);
        Assert.Contains("n.Add(ControllerInfo.AbsenceText)", cs);
    }

    [Fact]
    public void Ausencia_SoQuandoNadaColetado()
    {
        Assert.True(ControllerInfo.ShouldShowAbsence(0));
        Assert.True(ControllerInfo.ShouldShowAbsence(-1));
        Assert.False(ControllerInfo.ShouldShowAbsence(1));
        Assert.Equal("Não identificado", ControllerInfo.AbsenceText);
    }
}
