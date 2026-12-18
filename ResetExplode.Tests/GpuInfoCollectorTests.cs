using System.Globalization;
using System.Text;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Informações da GPU: PerfCap, PCIe, PNP, VRAM nominal, banda e DirectX.
/// Não consulta hardware algum.
/// </summary>
public sealed class GpuInfoCollectorTests
{
    public GpuInfoCollectorTests() =>
        Thread.CurrentThread.CurrentCulture = CultureInfo.InvariantCulture;

    [Theory]
    [InlineData("Intel(R) UHD Graphics", "Intel UHD Graphics")]
    [InlineData("AMD Radeon(TM) Graphics", "AMD Radeon Graphics")]
    [InlineData("Intel(R) Arc(TM) Graphics", "Intel Arc Graphics")]
    [InlineData("NVIDIA GeForce RTX 4060", "NVIDIA GeForce RTX 4060")]
    public void DisplayName_SemMarcaRegistradaNomeCruIntacto(string raw, string expected)
    {
        var gpu = new GpuInfo { Name = raw };
        Assert.Equal(expected, gpu.DisplayName);
        Assert.Equal(raw, gpu.Name); // sensores casam pelo nome cru
    }

    [Theory]
    [InlineData(0UL, "Nenhum")]
    [InlineData(1UL, "Ociosa")]
    [InlineData(0x4UL, "Energia")]
    [InlineData(0x5UL, "Energia")]
    [InlineData(0x64UL, "Energia + Térmico")]
    [InlineData(0x88UL, "Redução de velocidade por hardware + Freio de energia")]
    [InlineData(0x2UL, "Ajuste de clock do aplicativo")]
    [InlineData(0x10UL, "Boost sincronizado")]
    [InlineData(0x100UL, "Ajuste de clock de display")]
    [InlineData(0x101UL, "Ajuste de clock de display")]
    [InlineData(0x200UL, "Outro limitador")]
    [InlineData(0x204UL, "Energia + Outro limitador")]
    public void PerfCap_Bitmask(ulong reasons, string expected) =>
        Assert.Equal(expected, GpuInfo.PerfCap(reasons));

    [Theory]
    [InlineData("10DE", "2204", "1458", "3FFC", "10DE 2204 · 1458 3FFC")]
    [InlineData("", "", "", "", "—")]
    [InlineData("1002", "", "", "", "1002")]
    public void PciIdText_FormatoBrutoRotulado(string ven, string dev, string subVen, string subDev, string expected) =>
        Assert.Equal(expected, GpuInfo.PciIdText(ven, dev, subVen, subDev));

    [Theory]
    [InlineData(4u, "PCIe 4.0")]
    [InlineData(1u, "PCIe 1.1")]
    [InlineData(0u, "PCIe gen 0")]
    [InlineData(7u, "PCIe gen 7")]
    public void PcieName_Geracao(uint gen, string expected) =>
        Assert.Equal(expected, GpuInfo.PcieName(gen));

    [Fact]
    public void LiveExtras_PlausibilidadeNvml()
    {
        Assert.True(GpuInfo.PercentPlausivel(0));
        Assert.True(GpuInfo.PercentPlausivel(100));
        Assert.False(GpuInfo.PercentPlausivel(101));
        Assert.False(GpuInfo.PercentPlausivel(uint.MaxValue));
        Assert.True(GpuInfo.PStatePlausivel(0));
        Assert.True(GpuInfo.PStatePlausivel(15));
        Assert.False(GpuInfo.PStatePlausivel(-1));
        Assert.False(GpuInfo.PStatePlausivel(16));
        Assert.True(GpuInfo.PciePlausivel(4, 16));
        Assert.True(GpuInfo.PciePlausivel(1, 1));
        Assert.False(GpuInfo.PciePlausivel(0, 16));
        Assert.False(GpuInfo.PciePlausivel(7, 16));
        Assert.False(GpuInfo.PciePlausivel(4, 3));
        Assert.False(GpuInfo.PciePlausivel(4, 0));
    }

    [Fact]
    public void ParsePnp_Ids()
    {
        var full = GpuInfoCollector.ParsePnp(@"PCI\VEN_10DE&DEV_2786&SUBSYS_123410DE&REV_A1\4&1");
        Assert.Equal(("10DE", "2786", "1234", "10DE", "A1"), full);
        var partial = GpuInfoCollector.ParsePnp(@"PCI\VEN_8086&DEV_9A49");
        Assert.Equal(("8086", "9A49", "", "", ""), partial);
        Assert.Equal(("", "", "", "", ""), GpuInfoCollector.ParsePnp(""));
        Assert.Equal(("", "", "", "", ""), GpuInfoCollector.ParsePnp(null));
        Assert.Equal("NVIDIA", GpuInfoCollector.VendorName("10DE"));
        Assert.Equal("AMD", GpuInfoCollector.VendorName("1002"));
        Assert.Equal("Não identificado", GpuInfoCollector.VendorName("1234"));
        Assert.Equal("Não identificado", GpuInfoCollector.VendorName("15AD"));
        Assert.Equal("Não identificado", GpuInfoCollector.VendorName(null));
        Assert.Equal("Não identificado", GpuInfoCollector.VendorName(""));
    }

    [Theory]
    [InlineData(null, "GPU não identificada")]
    [InlineData("", "GPU não identificada")]
    [InlineData("   ", "GPU não identificada")]
    [InlineData("  GeForce RTX 4060  ", "GeForce RTX 4060")]
    public void DisplayNameOrFallback_SemNomeHonesto(string? name, string expected) =>
        Assert.Equal(expected, GpuInfoCollector.DisplayNameOrFallback(name));

    [Theory]
    [InlineData(12227UL << 20, 12)]
    [InlineData(8UL << 30, 8)]
    [InlineData(16376UL << 20, 16)]
    [InlineData(0UL, 0)]
    public void NominalVramGb_ComoGpuZ(ulong bytes, double expected) =>
        Assert.Equal(expected, GpuInfoCollector.NominalVramGb(bytes));

    [Fact]
    public void BandaMemoria()
    {
        Assert.Equal(28.002, GpuInfoCollector.EffectiveGbps(14001), precision: 3);
        Assert.Equal(672.048, GpuInfoCollector.MemoryBandwidthGBs(14001, 192), precision: 3);
        Assert.Equal(0, GpuInfoCollector.MemoryBandwidthGBs(0, 192));
        // Sem estouro de uint: clock absurdo não enrola para valor pequeno.
        Assert.True(GpuInfoCollector.EffectiveGbps(uint.MaxValue) > 8_000_000);
    }

    [Fact]
    public void PlausibilidadeNvml_Bordas()
    {
        Assert.True(GpuInfo.ClockPlausivel(1));
        Assert.True(GpuInfo.ClockPlausivel(100_000));
        Assert.False(GpuInfo.ClockPlausivel(0));
        Assert.False(GpuInfo.ClockPlausivel(100_001));
        Assert.False(GpuInfo.ClockPlausivel(uint.MaxValue));
        Assert.True(GpuInfo.PowerMwPlausivel(2_000_000));
        Assert.False(GpuInfo.PowerMwPlausivel(0));
        Assert.False(GpuInfo.PowerMwPlausivel(2_000_001));
        Assert.True(GpuInfo.CoresPlausivel(18432));
        Assert.False(GpuInfo.CoresPlausivel(0));
        Assert.False(GpuInfo.CoresPlausivel(uint.MaxValue));
        Assert.True(GpuInfo.BusWidthPlausivel(192));
        Assert.True(GpuInfo.BusWidthPlausivel(512));
        Assert.False(GpuInfo.BusWidthPlausivel(0));
        Assert.False(GpuInfo.BusWidthPlausivel(100));
        Assert.False(GpuInfo.BusWidthPlausivel(16_416));
        Assert.True(GpuInfo.VramTotalPlausivel(16UL << 30));
        Assert.True(GpuInfo.VramTotalPlausivel(1UL << 40));
        Assert.False(GpuInfo.VramTotalPlausivel(0));
        Assert.False(GpuInfo.VramTotalPlausivel((1UL << 40) + 1));
        Assert.False(GpuInfo.VramTotalPlausivel(ulong.MaxValue));
    }

    [Fact]
    public void IsIntegrated_IntelSempreIntegradaDedicadaNunca()
    {
        // Intel fora do banco (sem MemType): reserva DXGI é do sistema.
        Assert.True(GpuInfo.IsIntegrated("8086", null));
        Assert.True(GpuInfo.IsIntegrated("8086", "GDDR5"));
        // APU pelo tipo de memória do banco.
        Assert.True(GpuInfo.IsIntegrated("1002", "Memória do sistema (DDR4)"));
        // Dedicadas: fabricante de placa ou tipo GDDR não viram integrada.
        Assert.False(GpuInfo.IsIntegrated("1002", "GDDR6"));
        Assert.False(GpuInfo.IsIntegrated("10DE", "GDDR6X"));
        Assert.False(GpuInfo.IsIntegrated("10DE", null));
        Assert.False(GpuInfo.IsIntegrated(null, null));
        Assert.Equal(0UL, GpuInfoCollector.EscolherVram(0, 0, 1UL << 62));
        Assert.Equal(8UL << 30, GpuInfoCollector.EscolherVram(0, ulong.MaxValue, 8UL << 30));
        Assert.Equal(16UL << 30, GpuInfoCollector.EscolherVram(16UL << 30, 8UL << 30, 4UL << 30));
    }

    [Theory]
    [InlineData("12_2", "DirectX 12 Ultimate (12_2)")]
    [InlineData("12_1", "DirectX 12 (12.1)")]
    [InlineData("12_0", "DirectX 12 (12.0)")]
    [InlineData("11_1", "DirectX 11 (11.1)")]
    [InlineData("11_0", "DirectX 11 (11.0)")]
    [InlineData("10_0", "DirectX 10 (10.0)")]
    [InlineData(null, "—")]
    [InlineData("", "—")]
    public void DirectXName_FeatureLevel(string? fl, string expected) =>
        Assert.Equal(expected, GpuInfoCollector.DirectXName(fl));

    [Theory]
    [InlineData("Intel(R) HD Graphics 2000", "DirectX 10.1 (referência)")]
    [InlineData("Intel(R) HD Graphics 3000", "DirectX 10.1 (referência)")]
    [InlineData("Intel(R) HD Graphics 4000", "DirectX 11 (referência)")]
    [InlineData("Intel(R) HD Graphics 4600", "DirectX 11.1 (referência)")]
    [InlineData("Intel(R) HD Graphics 530", null)]
    [InlineData("AMD Radeon RX 570", null)]
    [InlineData(null, null)]
    [InlineData("", null)]
    public void ReferenceDirectXName_IgpuLegadaConhecida(
        string? name, string? expected) =>
        Assert.Equal(expected, GpuInfoCollector.ReferenceDirectXName(name));

    [Theory]
    [InlineData("Intel(R) HD Graphics", "8086", "0102", "DirectX 10.1 (referência)")]
    [InlineData("Intel(R) HD Graphics", "8086", "0112", "DirectX 10.1 (referência)")]
    [InlineData("Intel(R) HD Graphics", "8086", "0116", "DirectX 10.1 (referência)")]
    [InlineData("Intel(R) HD Graphics", "8086", "0126", "DirectX 10.1 (referência)")]
    [InlineData(null, "8086", "010A", "DirectX 10.1 (referência)")]
    [InlineData("Intel(R) HD Graphics", "8086", "0152", null)]
    [InlineData("Intel(R) HD Graphics", "1002", "0102", null)]
    [InlineData("Intel(R) HD Graphics 4000", "8086", "0162", "DirectX 11 (referência)")]
    public void ReferenceDirectXName_IdPciSandyBridge(
        string? name, string? ven, string? dev, string? expected) =>
        Assert.Equal(expected, GpuInfoCollector.ReferenceDirectXName(name, ven, dev));

    [Fact]
    public void RegStringEConversoes_Tolerantes()
    {
        byte[] utf16 = Encoding.Unicode.GetBytes("BIOS 1.0\0\0");
        Assert.Equal("BIOS 1.0", GpuInfoCollector.RegStringValue(utf16));
        Assert.Equal("texto", GpuInfoCollector.RegStringValue(" texto "));
        Assert.Null(GpuInfoCollector.RegStringValue(null));
        Assert.Null(GpuInfoCollector.RegStringValue("   "));
        Assert.Equal(4u, GpuInfoCollector.AsUInt(4));
        Assert.Null(GpuInfoCollector.AsUInt("abc"));
        Assert.Null(GpuInfoCollector.AsUInt(-1));
        Assert.Null(GpuInfoCollector.AsULong("abc"));
        Assert.Equal("—", GpuInfoCollector.Bytes(0));
        Assert.Equal("12 GB", GpuInfoCollector.Bytes(12UL << 30));
    }

    [Fact]
    public void WqlLiteral_EscapaBarraEAspa()
    {
        Assert.Equal(@"PCI\\VEN_10DE", GpuInfoCollector.WqlLiteral(@"PCI\VEN_10DE"));
        Assert.Equal(@"a\'b", GpuInfoCollector.WqlLiteral("a'b"));
        Assert.Equal("", GpuInfoCollector.WqlLiteral(null));
    }

    [Theory]
    [InlineData(@"{4d36e968-e325-11ce-bfc1-08002be10318}\0000", true)]
    [InlineData(@"{4D36E968-E325-11CE-BFC1-08002BE10318}\0012", true)]
    [InlineData(@"..\..\Services", false)]
    [InlineData(@"{4d36e968-e325-11ce-bfc1-08002be10318}", false)]
    [InlineData(@"{4d36e968-e325-11ce-bfc1-08002be10318}\000", false)]
    [InlineData(@"{4d36e968-e325-11ce-bfc1-08002be10318}\0000\extra", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void IsDriverClassKey_SoFormatoEsperado(string? key, bool expected) =>
        Assert.Equal(expected, GpuInfoCollector.IsDriverClassKey(key));

    [Theory]
    [InlineData("PCI bus 1, device 0, function 0", "Barramento PCI 1, dispositivo 0, função 0")]
    [InlineData("PCI bus 3, device 0, function 1", "Barramento PCI 3, dispositivo 0, função 1")]
    [InlineData("pci bus 0, device 2, function 0", "Barramento PCI 0, dispositivo 2, função 0")]
    [InlineData("Slot 2", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void LocationText_SoFormatoEsperadoTraduzido(string? loc, string? expected) =>
        Assert.Equal(expected, GpuInfoCollector.LocationText(loc));


    [Theory]
    [InlineData("A1", "A1 (código PCI, técnico)")]
    [InlineData("", "—")]
    [InlineData(null, "—")]
    public void RevisionText_HexComRotuloTecnico(string? rev, string expected) =>
        Assert.Equal(expected, GpuInfoCollector.RevisionText(rev));

    [Fact]
    public void PickDxgiAdapter_UnicoCasaDuplicadoAmbiguidadeHonesta()
    {
        var a1 = new Dxgi.Adapter("GPU A", 0x10DE, 0x2786, 8UL << 30, 0, 0, "12_0");
        var a2 = new Dxgi.Adapter("GPU B", 0x10DE, 0x2786, 12UL << 30, 0, 0, "12_0");
        var amd = new Dxgi.Adapter("GPU C", 0x1002, 0x73FF, 16UL << 30, 0, 0, "12_0");
        Assert.Same(a1, GpuInfoCollector.PickDxgiAdapter(new() { a1, amd }, "10DE", "2786"));
        // Duas GPUs iguais: nunca as duas fichas com a VRAM da primeira.
        Assert.Null(GpuInfoCollector.PickDxgiAdapter(new() { a1, a2 }, "10DE", "2786"));
        Assert.Null(GpuInfoCollector.PickDxgiAdapter(new() { amd }, "10DE", "2786"));
        Assert.Null(GpuInfoCollector.PickDxgiAdapter(new(), "10DE", "2786"));
        Assert.Null(GpuInfoCollector.PickDxgiAdapter(new() { a1 }, null, null));
    }

    [Fact]
    public void PickNvmlHandle_UnicoCasaDuplicadoAmbiguidadeHonesta()
    {
        var d1 = ((IntPtr)111, new Nvml.PciInfo { PciDeviceId = 0x278610DE });
        var d2 = ((IntPtr)222, new Nvml.PciInfo { PciDeviceId = 0x278610DE });
        var other = ((IntPtr)333, new Nvml.PciInfo { PciDeviceId = 0x220410DE });
        var list = new List<(IntPtr, Nvml.PciInfo)> { d1, other };
        Assert.Equal((IntPtr)111, GpuInfoCollector.PickNvmlHandle(list, 0x278610DE));
        Assert.Equal(IntPtr.Zero, GpuInfoCollector.PickNvmlHandle(
            new List<(IntPtr, Nvml.PciInfo)> { d1, d2 }, 0x278610DE));
        Assert.Equal(IntPtr.Zero, GpuInfoCollector.PickNvmlHandle(list, 0x999910DE));
        Assert.Equal(IntPtr.Zero, GpuInfoCollector.PickNvmlHandle(new(), 0x278610DE));
    }

}


