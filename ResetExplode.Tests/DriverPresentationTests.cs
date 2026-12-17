using System.Globalization;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>Apresentação pura da aba RESET DRIVER.</summary>
public sealed class DriverPresentationTests
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    [Fact]
    public void Progresso_LimitesEConsulta()
    {
        Assert.Equal(0, DriverPresentation.ClampFraction(double.NaN));
        Assert.Equal(0, DriverPresentation.ClampFraction(-1));
        Assert.Equal(1, DriverPresentation.ClampFraction(2));
        Assert.Equal(0.4, DriverPresentation.ScanFraction(0, 2));
        Assert.Equal(0.65, DriverPresentation.ScanFraction(1, 2));
        Assert.Equal(0.4, DriverPresentation.ScanFraction(0, 0));
    }

    [Fact]
    public void BoardText_ComESemBiosEMarca()
    {
        Assert.Equal("ASUS ROG Strix\nBIOS: 1.2\nFabricante reconhecido: ASUS",
            DriverPresentation.BoardText("ASUS", "ROG Strix", "1.2", "ASUS"));
        Assert.Equal("X Y\nBIOS: —\nFabricante não reconhecido",
            DriverPresentation.BoardText("X", "Y", "", ""));
        Assert.Contains("BIOS: —", DriverPresentation.BoardText("X", "Y", null, null));
    }

    [Fact]
    public void VendorMessage_AutomaticosEOutros()
    {
        Assert.Null(DriverPresentation.VendorMessage("NVIDIA", "546.01"));
        Assert.Null(DriverPresentation.VendorMessage("AMD", "24.10"));
        Assert.Contains("instalado: 31.0", DriverPresentation.VendorMessage("Intel", "31.0"));
        Assert.Equal("Fabricante não reconhecido.", DriverPresentation.VendorMessage("", "1"));
        Assert.Equal("Fabricante não reconhecido.", DriverPresentation.VendorMessage(null, null));
    }

    [Fact]
    public void GpuPageUrl_PrefereNaoIntel()
    {
        Assert.Equal("https://www.nvidia.com/Download/index.aspx",
            DriverPresentation.GpuPageUrl(null));
        Assert.Equal("intel", DriverPresentation.GpuPageUrl(new[] { ("Intel", "intel") }));
        Assert.Equal("amd", DriverPresentation.GpuPageUrl(
            new[] { ("Intel", "intel"), ("AMD", "amd") }));
        Assert.Equal("amd", DriverPresentation.GpuPageUrl(
            new[] { ("AMD", ""), ("AMD", "amd") }));
    }

    [Fact]
    public void InstallConfirm_TresCaminhos()
    {
        Assert.Contains("AMD Software 24.10", DriverPresentation.InstallConfirm("AMD", "24.10", "", "24.9", false));
        Assert.Contains("NVIDIA 546.01 (600 MB)",
            DriverPresentation.InstallConfirm("NVIDIA", "546.01", "600 MB", "545.00", true));
        Assert.Contains("reinstalação",
            DriverPresentation.InstallConfirm("NVIDIA", "546.01", "600 MB", "546.01", false));
    }

    [Fact]
    public void InstallConfirm_ElevadoAvisaHerancaSemUac()
    {
        string elevado = DriverPresentation.InstallConfirm(
            "AMD", "24.10", "", "24.9", false, isElevated: true);
        Assert.Contains("como administrador", elevado, StringComparison.Ordinal);
        Assert.Contains("UAC", elevado, StringComparison.Ordinal);
        string comum = DriverPresentation.InstallConfirm(
            "AMD", "24.10", "", "24.9", false, isElevated: false);
        Assert.DoesNotContain("UAC", comum, StringComparison.Ordinal);
    }

    [Fact]
    public void WindowsUpdate_ListaEResumos()
    {
        Assert.Equal("Nenhum driver novo no Windows Update.",
            DriverPresentation.WuListText(null, Inv));
        Assert.Equal("• Chipset (10 MB)\n• Rede",
            DriverPresentation.WuListText(new[] { ("Chipset", 10L * 1048576), ("Rede", 0L) }, Inv));
        Assert.Equal("2 drivers encontrados.", DriverPresentation.WuFoundText(2));
        Assert.Equal("1 driver encontrado.", DriverPresentation.WuFoundText(1));
        Assert.Contains("Instalar 2 drivers", DriverPresentation.WuInstallConfirm(2));
        Assert.Contains("Instalar 1 driver do", DriverPresentation.WuInstallConfirm(1));
    }

    [Fact]
    public void WindowsUpdate_PararHonestoPorEtapa()
    {
        // COM síncrono não para no meio: PARAR promete só o que cumpre.
        Assert.Contains("não para no meio",
            DriverPresentation.WuStopText("buscar"));
        Assert.Contains("fase seguinte não será iniciada",
            DriverPresentation.WuStopText("instalar"));
        Assert.Equal("Cancelando…", DriverPresentation.WuStopText(null));
        Assert.Equal("Busca cancelada.",
            DriverPresentation.WuCancelledText("buscar"));
        Assert.Contains("nada foi instalado",
            DriverPresentation.WuCancelledText("instalar"));
        Assert.Equal("Cancelado.", DriverPresentation.WuCancelledText(null));
    }

    [Fact]
    public void BotoesPorEstado()
    {
        var busy = DriverPresentation.Buttons(true, true, 3);
        Assert.False(busy.Scan || busy.Backup || busy.WuSearch
                     || busy.Install || busy.WuInstall);
        var idle = DriverPresentation.Buttons(false, false, 0);
        Assert.True(idle.Scan && idle.Backup && idle.WuSearch);
        Assert.False(idle.Install);
        Assert.False(idle.WuInstall);
        var ready = DriverPresentation.Buttons(false, true, 2);
        Assert.True(ready.Install);
        Assert.True(ready.WuInstall);
    }

    [Fact]
    public void DespachoPorFabricante()
    {
        Assert.Equal(DriverPresentation.VendorCheck.Nvidia,
            DriverPresentation.CheckFor("NVIDIA"));
        Assert.Equal(DriverPresentation.VendorCheck.Amd,
            DriverPresentation.CheckFor("AMD"));
        Assert.Equal(DriverPresentation.VendorCheck.Other,
            DriverPresentation.CheckFor("Intel"));
        Assert.Equal(DriverPresentation.VendorCheck.Other,
            DriverPresentation.CheckFor("nvidia"));
        Assert.Equal(DriverPresentation.VendorCheck.Other,
            DriverPresentation.CheckFor(null));
    }

    [Fact]
    public void Cancelamento_AnunciaDesfecho()
    {
        string janela = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "MainWindow.Driver.cs"));
        Assert.DoesNotContain("DrvSet(\"Cancelado.\", 0); }", janela);
    }

    [Fact]
    public void WuListText_TamanhoPeloByteSizeUnico()
    {
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        Assert.Equal("• Chipset (292.9 KB)",
            DriverPresentation.WuListText(new[] { ("Chipset", 300_000L) }, inv));
        Assert.Equal("• Rede (2 GB)",
            DriverPresentation.WuListText(new[] { ("Rede", 2L * 1024 * 1024 * 1024) }, inv));
        Assert.Equal("• Audio",
            DriverPresentation.WuListText(new[] { ("Audio", 0L) }, inv));
    }
}
