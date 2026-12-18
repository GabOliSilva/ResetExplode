using System.IO;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Identidade do adaptador de rede físico (Win32_NetworkAdapter):
/// nome e fabricante pela régua de placeholder, tipo/velocidade/
/// estado/driver só nos valores documentados e chave de
/// deduplicação que mantém Wi-Fi e cabo coexistindo. Sem WMI.
/// </summary>
public sealed class NetAdapterInfoTests
{
    [Fact]
    public void DisplayName_NomeRealPassaLimpo()
    {
        Assert.Equal("Realtek PCIe GbE Family Controller",
            NetAdapterInfo.DisplayName("Realtek PCIe GbE Family Controller", "Realtek Semiconductor Corp."));
        Assert.Equal("Intel(R) Wireless-AC 9560",
            NetAdapterInfo.DisplayName("Intel(R) Wireless-AC 9560", "Intel Corporation"));
    }

    [Fact]
    public void DisplayName_SemNomeUsaFabricanteEPlaceholderViraAusencia()
    {
        Assert.Equal("Realtek",
            NetAdapterInfo.DisplayName(null, "Realtek Semiconductor Corp."));
        Assert.Null(NetAdapterInfo.DisplayName("Unknown", "Unknown"));
        Assert.Null(NetAdapterInfo.DisplayName(null, null));
    }

    [Fact]
    public void MakerLine_RedundanteQuandoNomeJaComecaComAMarca()
    {
        Assert.Null(NetAdapterInfo.MakerLine(
            "Realtek PCIe GbE Family Controller", "Realtek Semiconductor Corp."));
        Assert.Equal("Intel", NetAdapterInfo.MakerLine(
            "Wireless-AC 9560", "Intel Corporation"));
        Assert.Null(NetAdapterInfo.MakerLine("Wireless-AC 9560", null));
    }

    [Fact]
    public void ShouldInclude_SoAdaptadorFisicoProvado()
    {
        Assert.True(NetAdapterInfo.ShouldInclude(true));
        Assert.False(NetAdapterInfo.ShouldInclude(false));
        Assert.False(NetAdapterInfo.ShouldInclude(null));
        Assert.False(NetAdapterInfo.ShouldInclude("Sim"));
    }

    [Theory]
    [InlineData(0, "Ethernet (cabo)")]
    [InlineData(9, "Wi-Fi")]
    public void KindText_TiposDocumentados(int id, string esperado)
    {
        Assert.Equal(esperado, NetAdapterInfo.KindText(id));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(8)]
    [InlineData(-1)]
    [InlineData(99)]
    public void KindText_ForaDoMapaViraAusencia(int id)
    {
        Assert.Null(NetAdapterInfo.KindText(id));
    }

    [Theory]
    [InlineData(1_000_000_000UL, "1 Gbps")]
    [InlineData(2_500_000_000UL, "2.5 Gbps")]
    [InlineData(866_700_000UL, "866.7 Mbps")]
    [InlineData(100_000_000UL, "100 Mbps")]
    [InlineData(54_000_000UL, "54 Mbps")]
    public void SpeedText_VelocidadesReais(ulong bps, string esperado)
    {
        Assert.Equal(esperado, NetAdapterInfo.SpeedText(bps));
    }

    [Fact]
    public void SpeedText_ZeroViraAusenciaNuncaZeroMbps()
    {
        Assert.Null(NetAdapterInfo.SpeedText(0));
    }

    [Theory]
    [InlineData(2, "Conectado")]
    [InlineData(0, "Desconectado")]
    [InlineData(7, "Desconectado")]
    public void ConnectionText_EstadosDocumentados(int status, string esperado)
    {
        Assert.Equal(esperado, NetAdapterInfo.ConnectionText(status));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    [InlineData(99)]
    public void ConnectionText_TransitorioOuDesconhecidoViraAusencia(int status)
    {
        Assert.Null(NetAdapterInfo.ConnectionText(status));
    }

    [Theory]
    [InlineData("12.19.1.37", "12.19.1.37")]
    [InlineData(" 22.250.1.2 ", "22.250.1.2")]
    public void DriverVersionText_VersaoNumericaPassa(string? v, string esperado)
    {
        Assert.Equal(esperado, NetAdapterInfo.DriverVersionText(v));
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
        Assert.Null(NetAdapterInfo.DriverVersionText(v));
    }

    [Fact]
    public void DedupeKey_PnpDistingueWifiDoCabo()
    {
        string? wifi = NetAdapterInfo.DedupeKey(
            @"PCI\VEN_8086&DEV_02F0", "Intel(R) Wireless-AC 9560");
        string? cabo = NetAdapterInfo.DedupeKey(
            @"PCI\VEN_10EC&DEV_8168", "Realtek PCIe GbE Family Controller");
        Assert.NotNull(wifi);
        Assert.NotNull(cabo);
        Assert.NotEqual(wifi, cabo);
    }

    [Fact]
    public void DedupeKey_MesmoPnpRepeteESemNadaViraNula()
    {
        Assert.Equal(
            NetAdapterInfo.DedupeKey(@"pci\ven_8086&dev_02f0", "Wi-Fi"),
            NetAdapterInfo.DedupeKey(@"PCI\VEN_8086&DEV_02F0", "Outro nome"));
        Assert.Null(NetAdapterInfo.DedupeKey(null, null));
        Assert.Null(NetAdapterInfo.DedupeKey("Unknown", "Unknown"));
    }

    [Fact]
    public void SecaoRede_ColetaPeloWmiSemMacEDegradaParaAusenciaSemErro()
    {
        string raiz = GuardasContencaoTests.RaizPublica();
        string cs = File.ReadAllText(Path.Combine(raiz, "SystemInfoCollector.cs"));
        Assert.Contains("Win32_NetworkAdapter", cs);
        Assert.Contains("Win32_PnPSignedDriver", cs);
        Assert.Contains("NetAdapterInfo.ShouldShowAbsence(collected)", cs);
        Assert.Contains("n.Add(NetAdapterInfo.AbsenceText)", cs);
        Assert.DoesNotContain("MACAddress", cs);
    }

    [Fact]
    public void Ausencia_SoQuandoNadaColetado()
    {
        Assert.True(NetAdapterInfo.ShouldShowAbsence(0));
        Assert.True(NetAdapterInfo.ShouldShowAbsence(-1));
        Assert.False(NetAdapterInfo.ShouldShowAbsence(1));
        Assert.Equal("Não identificado", NetAdapterInfo.AbsenceText);
    }
}
