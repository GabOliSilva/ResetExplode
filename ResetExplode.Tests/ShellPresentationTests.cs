using System.Globalization;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>Apresentação pura da casca da janela.</summary>
public sealed class ShellPresentationTests
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    [Fact]
    public void Navegacao_GrupoETitulo()
    {
        Assert.Equal("Maker", ShellPresentation.GroupName("MakerItems"));
        Assert.Null(ShellPresentation.GroupName("Items"));
        Assert.Null(ShellPresentation.GroupName("Ab"));
        Assert.Null(ShellPresentation.GroupName(null));
        Assert.Null(ShellPresentation.GroupName("Maker"));
        Assert.Equal("RESET MAKER · Portas COM",
            ShellPresentation.TitleText("RESET MAKER", "Portas COM"));
        Assert.Equal("Visão geral", ShellPresentation.TitleText(null, "Visão geral"));
        Assert.Equal("", ShellPresentation.TitleText(null, null));
    }

    [Fact]
    public void SensorStatusEUnidades()
    {
        Assert.Equal("", ShellPresentation.CpuSensorWarning(SensorMonitor.CpuSensorProblem.None));
        Assert.Contains("administrador",
            ShellPresentation.CpuSensorWarning(SensorMonitor.CpuSensorProblem.NotElevated));
        Assert.Contains("PawnIO",
            ShellPresentation.CpuSensorWarning(SensorMonitor.CpuSensorProblem.PawnIOMissing));
        Assert.Contains("não respondeu",
            ShellPresentation.CpuSensorWarning(SensorMonitor.CpuSensorProblem.ReadFailed));
        Assert.Equal("42 sensores · atualizado 08:05:09", ShellPresentation.SensorsStatus(
            42, new DateTime(2026, 12, 13, 8, 5, 9), Inv));
        Assert.Equal("3 unidades · 100 GB livres de 500 GB",
            ShellPresentation.DrivesSummary(3, "100 GB", "500 GB"));
    }

    [Fact]
    public void VolumesEOverlay()
    {
        var arrived = ShellPresentation.VolumeArrived(true, "E:  USB", "10 GB", "32 GB", "SanDisk");
        Assert.Equal("Pendrive conectado", arrived.Title);
        Assert.Contains("\nSanDisk", arrived.Text);
        Assert.Equal("Unidade conectada",
            ShellPresentation.VolumeArrived(false, "D:", "1 GB", "2 GB", "").Title);
        Assert.Equal("E:  USB pode ser desconectada.",
            ShellPresentation.VolumeRemoved("E:  USB", "E:").Text);
        Assert.Equal("E: removida.", ShellPresentation.VolumeRemoved(null, "E:").Text);
        Assert.Equal("linha", ShellPresentation.FirstLine("linha\noutra"));
        Assert.Equal("", ShellPresentation.FirstLine(null));
        Assert.Contains("indisponível", ShellPresentation.OverlayStatus("erro", null, null, null, null, Inv));
        Assert.Equal("Ativa · jogo.exe: 120 FPS (8.3 ms) · 1% low 90",
            ShellPresentation.OverlayStatus(null, "jogo.exe", 120.4, 8.33, 90.2, Inv));
        Assert.Contains("aguardando", ShellPresentation.OverlayStatus(null, null, null, null, null, Inv));
        Assert.Equal(("65.5 °C", "99 %"), ShellPresentation.SideGpu(65.5f, 99, Inv));
        Assert.Equal(("—", "—"), ShellPresentation.SideGpu(null, null, Inv));
    }

    [Fact]
    public void OverlayELateral_SemNaoFinito()
    {
        string status = ShellPresentation.OverlayStatus(
            null, "jogo.exe", double.PositiveInfinity, double.NaN, 90, Inv);
        Assert.DoesNotContain("∞", status);
        Assert.Contains("aguardando", status);
        Assert.Equal(("—", "100 %"),
            ShellPresentation.SideGpu(float.NaN, 250, Inv));
    }

    [Fact]
    public void OverlayStatus_ZeroNaoEMedicao()
    {
        Assert.Contains("aguardando",
            ShellPresentation.OverlayStatus(null, "jogo.exe", 0, 0, 0, Inv));
        Assert.Contains("1% low sem leitura",
            ShellPresentation.OverlayStatus(null, "jogo.exe", 120, 8.3, 0, Inv));
    }
}
