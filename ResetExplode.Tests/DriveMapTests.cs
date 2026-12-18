using System.Globalization;
using System.IO;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Cartão de unidade e classificação do DriveMap: ocupação, tamanhos, tipo
/// (fixo em USB é externo) e o parse das referências WMI que ligam letra ao
/// disco físico. Cultura fixada porque os tamanhos usam separador decimal.
/// </summary>
public sealed class DriveMapTests : IDisposable
{
    private readonly CultureInfo _previous = CultureInfo.CurrentCulture;

    public DriveMapTests() => CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

    public void Dispose() => CultureInfo.CurrentCulture = _previous;

    private static DriveCard Card(long total, long free, string label = "", string kind = "",
        string fs = "", string disk = "") => new()
    {
        Letter = "C:", Label = label, Kind = kind, FileSystem = fs, Disk = disk,
        Total = total, Free = free,
    };

    [Theory]
    [InlineData(0, "0 B")]
    [InlineData(512, "512 B")]
    [InlineData(1023, "1023 B")]
    [InlineData(1024, "1 KB")]
    [InlineData(1536, "1.5 KB")]
    [InlineData(1048576, "1 MB")]
    [InlineData(1073741824, "1 GB")]
    [InlineData(2199023255552, "2 TB")]
    public void Fmt_EscalaBinaria(long bytes, string expected) =>
        Assert.Equal(expected, DriveCard.Fmt(bytes));

    [Fact]
    public void Ocupacao_FracaoPercentualETamanhos()
    {
        DriveCard card = Card(total: 4L << 30, free: 1L << 30);
        Assert.Equal(0.75, card.UsedFraction);
        Assert.Equal("75 %", card.UsedPercent);
        Assert.Equal("3 GB usados · 1 GB livres de 4 GB", card.Sizes);
    }

    [Fact]
    public void Ocupacao_SemTotalOuDadosInconsistentes_NaoPassaDosLimites()
    {
        Assert.Equal(0, Card(0, 0).UsedFraction);
        Assert.Equal(0, Card(100, 150).UsedFraction);   // livre maior que o total
        Assert.Equal(1, Card(100, -10).UsedFraction);   // livre negativo
    }

    [Fact]
    public void TituloEMeta_OmitemPartesVazias()
    {
        Assert.Equal("C:", Card(1, 0).Title);
        Assert.Equal("C:  Sistema", Card(1, 0, label: "Sistema").Title);
        Assert.Equal("C:", Card(1, 0, label: "   ").Title);
        Assert.Equal("Interno · NTFS · SSD X",
            Card(1, 0, kind: "Interno", fs: "NTFS", disk: "SSD X").Meta);
        Assert.Equal("NTFS", Card(1, 0, fs: "NTFS").Meta);
        Assert.Equal("", Card(1, 0).Meta);
    }

    [Fact]
    public void Arco_VazioSemUsoEDesenhaComUso()
    {
        Assert.True(Card(100, 100).UsedArc.IsEmpty());
        var bounds = Card(100, 50).UsedArc.Bounds;
        Assert.True(bounds.Width > 30 && bounds.Height > 60, bounds.ToString());
    }

    [Theory]
    [InlineData(DriveType.Removable, false, "Removível")]
    [InlineData(DriveType.Removable, true, "Removível")]
    [InlineData(DriveType.Fixed, true, "Externo (USB)")]
    [InlineData(DriveType.Fixed, false, "Interno")]
    [InlineData(DriveType.Network, false, "Rede")]
    [InlineData(DriveType.CDRom, false, "Óptico")]
    [InlineData(DriveType.Ram, false, "Disco RAM")]
    [InlineData(DriveType.Unknown, false, "Tipo não identificado")]
    [InlineData(DriveType.NoRootDirectory, false, "Tipo não identificado")]
    public void KindFor_ClassificaTipoEBarramento(DriveType type, bool usb, string expected) =>
        Assert.Equal(expected, DriveMap.KindFor(type, usb));

    [Theory]
    [InlineData("USB", true)]
    [InlineData("usb", true)]
    [InlineData("SCSI", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void IsUsbBus_SoUsbSemDependerDeCaixa(string? bus, bool expected) =>
        Assert.Equal(expected, DriveMap.IsUsbBus(bus));

    [Fact]
    public void RefId_ExtraiDeviceIdDasReferenciasWmi()
    {
        Assert.Equal(@"\.\PHYSICALDRIVE0",
            DriveMap.RefId(@"\\PC\root\cimv2:Win32_DiskDrive.DeviceID=""\\.\PHYSICALDRIVE0"""));
        Assert.Equal("Disk #0, Partition #1",
            DriveMap.RefId(@"Win32_DiskPartition.DeviceID=""Disk #0, Partition #1"""));
        Assert.Equal("C:", DriveMap.RefId(@"Win32_LogicalDisk.DeviceID=""C:"""));
        Assert.Null(DriveMap.RefId("sem device id"));
        Assert.Null(DriveMap.RefId(null));
        Assert.Null(DriveMap.RefId(""));
    }

    [Fact]
    public void Cartao_ModeloDoDiscoSemSufixoDoWindows()
    {
        string raiz = GuardasContencaoTests.RaizPublica();
        string fonte = File.ReadAllText(Path.Combine(raiz, "DriveMap.cs"));
        Assert.Contains("DiskHealth.DiskDisplayName(disk.Model)", fonte);
    }

    [Fact]
    public void Sizes_LeituraIncoerenteNaoMostraUsadoNegativo()
    {
        // Livre maior que o total: usado 0, livre exibido preso ao total.
        Assert.Equal("0 B usados · 100 B livres de 100 B", Card(100, 150).Sizes);
        Assert.Equal(0L, Card(100, 150).UsedBytes);
        // Livre negativo: usado é o total inteiro.
        Assert.Equal("100 B usados · 0 B livres de 100 B", Card(100, -10).Sizes);
        Assert.Equal(100L, Card(100, -10).UsedBytes);
        // Sem total não há medição: "—", nunca "0 B usados".
        Assert.Equal("—", Card(0, 0).Sizes);
        Assert.Null(Card(0, 0).UsedBytes);
    }

    [Fact]
    public void UsedPercent_SemLeituraEhTracoNaoZero()
    {
        Assert.Equal("—", Card(0, 0).UsedPercent);
        Assert.Contains("50", Card(100, 50).UsedPercent);
        Assert.NotEqual("—", Card(100, 50).UsedPercent);
    }
}
