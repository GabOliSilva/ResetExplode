using System.Runtime.InteropServices;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// NVML e DXGI: formatação de versões, tolerância a DLL ausente, escolha de
/// feature level, adaptador de software e layouts que casam com o nativo.
/// </summary>
public sealed class NvmlDxgiTests
{
    [Theory]
    [InlineData(12040, "12.4")]
    [InlineData(11000, "11.0")]
    [InlineData(13010, "13.1")]
    [InlineData(0, "0.0")]
    [InlineData(-1, "0.0")]
    public void FormatCudaVersion_PorMilhar(int v, string expected) =>
        Assert.Equal(expected, Nvml.FormatCudaVersion(v));

    [Fact]
    public void PowerCacheFresh_JanelaDeMeioSegundo()
    {
        const long freq = 10_000_000; // 1 s em ticks de Stopwatch
        // Sem leitura anterior: nunca fresco.
        Assert.False(Nvml.PowerCacheFresh(-1, 1_000_000, freq));
        // Dentro da janela (até quase meio segundo): fresco.
        Assert.True(Nvml.PowerCacheFresh(1_000_000, 1_000_000, freq));
        Assert.True(Nvml.PowerCacheFresh(1_000_000, 1_000_000 + freq / 2 - 1, freq));
        // No limite exato ou depois: consulta de novo.
        Assert.False(Nvml.PowerCacheFresh(1_000_000, 1_000_000 + freq / 2, freq));
        Assert.False(Nvml.PowerCacheFresh(1_000_000, 1_000_000 + freq * 2, freq));
        // Relógio voltando atrás: consulta de novo.
        Assert.False(Nvml.PowerCacheFresh(2_000_000, 1_000_000, freq));
    }

    [Fact]
    public void FormatComputeCapability_NuncaNegativa()
    {
        Assert.Equal("8.9", Nvml.FormatComputeCapability(8, 9));
        Assert.Equal("0.0", Nvml.FormatComputeCapability(-1, -2));
    }

    [Fact]
    public void Call_ToleraDllAusenteMasNaoErroReal()
    {
        Assert.True(Nvml.Call(() => 0));
        Assert.False(Nvml.Call(() => 3));
        Assert.False(Nvml.Call(() => throw new DllNotFoundException()));
        Assert.False(Nvml.Call(() => throw new EntryPointNotFoundException()));
        Assert.False(Nvml.Call(() => throw new BadImageFormatException()));
        Assert.Throws<InvalidOperationException>(() => Nvml.Call(() => throw new InvalidOperationException()));
    }

    [Fact]
    public void U_SucessoErroEAusente()
    {
        Assert.Equal(42u, Nvml.U(IntPtr.Zero, (IntPtr _, out uint v) => { v = 42; return 0; }));
        Assert.Null(Nvml.U(IntPtr.Zero, (IntPtr _, out uint v) => { v = 42; return 1; }));
        Assert.Null(Nvml.U(IntPtr.Zero, (IntPtr _, out uint v) => throw new DllNotFoundException()));
    }

    [Fact]
    public void LayoutsNvml_CasamComNativo()
    {
        Assert.Equal(68, Marshal.SizeOf<Nvml.PciInfo>());
        Assert.Equal(24, Marshal.SizeOf<Nvml.Memory>());
        Assert.Equal(8, Marshal.SizeOf<Nvml.Utilization>());
        Assert.Equal(16, (int)Marshal.OffsetOf<Nvml.PciInfo>(nameof(Nvml.PciInfo.Domain)));
        Assert.Equal(36, (int)Marshal.OffsetOf<Nvml.PciInfo>(nameof(Nvml.PciInfo.BusId)));
    }

    // MF-ANCORA-NVML-LIMIARES (E1-03): limiares termicos lidos da
    // propria placa via NVML — texto puro, plausibilidade e margem.
    [Theory]
    [InlineData(30u, true)]
    [InlineData(87u, true)]
    [InlineData(130u, true)]
    [InlineData(29u, false)]
    [InlineData(131u, false)]
    [InlineData(0u, false)]
    public void ThresholdPlausivel_FaixaDePlacaReal(uint c, bool expected) =>
        Assert.Equal(expected, Nvml.ThresholdPlausivel(c));

    [Fact]
    public void ThermalLimitText_SoLimiarDaPlaca()
    {
        Assert.Equal("Reduz o clock a partir de 87 °C e desliga por segurança a 95 °C (limites lidos da própria placa)",
            Nvml.ThermalLimitText(87, 95));
        Assert.Equal("Reduz o clock a partir de 87 °C (limite lido da própria placa)",
            Nvml.ThermalLimitText(87, null));
        Assert.Equal("Desliga por segurança a 95 °C (limite lido da própria placa)",
            Nvml.ThermalLimitText(null, 95));
        // Sem leitura ou leitura implausivel: ausencia honesta.
        Assert.Null(Nvml.ThermalLimitText(null, null));
        Assert.Null(Nvml.ThermalLimitText(0, null));
        Assert.Null(Nvml.ThermalLimitText(200, null));
        // Limiar implausivel de um tipo nao derruba o outro.
        Assert.Equal("Desliga por segurança a 95 °C (limite lido da própria placa)",
            Nvml.ThermalLimitText(0, 95));
        // Par incoerente (desliga antes de reduzir): ausencia.
        Assert.Null(Nvml.ThermalLimitText(95, 87));
    }

    [Fact]
    public void MarginText_MargemRealEAusencia()
    {
        Assert.Equal("Faltam 13 °C para a placa começar a reduzir o clock (limite de 87 °C lido da própria placa)",
            Nvml.MarginText(74, 87));
        // Fracao positiva nunca arredonda para zero.
        Assert.Equal("Faltam 13 °C para a placa começar a reduzir o clock (limite de 87 °C lido da própria placa)",
            Nvml.MarginText(74.4, 87));
        Assert.Equal("A placa já atingiu o limite de redução de clock (87 °C, lido da própria placa): agora 87 °C",
            Nvml.MarginText(87, 87));
        Assert.Equal("A placa já atingiu o limite de redução de clock (87 °C, lido da própria placa): agora 90 °C",
            Nvml.MarginText(90, 87));
        // Ausencias e implausiveis: sem margem inventada.
        Assert.Null(Nvml.MarginText(null, 87));
        Assert.Null(Nvml.MarginText(74, null));
        Assert.Null(Nvml.MarginText(double.NaN, 87));
        Assert.Null(Nvml.MarginText(0, 87));
        Assert.Null(Nvml.MarginText(200, 87));
        Assert.Null(Nvml.MarginText(74, 0));
        Assert.Null(Nvml.MarginText(74, 200));
    }

    [Theory]
    [InlineData(0u, false)]
    [InlineData(2u, true)]  // WARP
    [InlineData(3u, true)]
    [InlineData(1u, false)]
    public void IsSoftwareAdapter_FlagDois(uint flags, bool expected) =>
        Assert.Equal(expected, Dxgi.IsSoftwareAdapter(flags));

    [Fact]
    public void SelectFeatureLevel_MaiorAceitoPrimeiro()
    {
        Assert.Equal("12_2", Dxgi.SelectFeatureLevel(_ => true));
        Assert.Equal("11_0", Dxgi.SelectFeatureLevel(level => level == 0xb000));
        Assert.Null(Dxgi.SelectFeatureLevel(_ => false));
        var consulted = new List<int>();
        Assert.Equal("12_0", Dxgi.SelectFeatureLevel(level => { consulted.Add(level); return level <= 0xc000; }));
        Assert.Equal(new[] { 0xc200, 0xc100, 0xc000 }, consulted); // para no primeiro aceito
        Assert.Null(Dxgi.SelectFeatureLevel(_ => throw new InvalidOperationException()));
    }

    [Fact]
    public void SelectD3D11FeatureLevel_MaiorAceitoPrimeiro()
    {
        Assert.Equal("11_1", Dxgi.SelectD3D11FeatureLevel(_ => true));
        Assert.Equal("11_0", Dxgi.SelectD3D11FeatureLevel(level => level == 0xb000));
        Assert.Null(Dxgi.SelectD3D11FeatureLevel(_ => false));
        Assert.Null(Dxgi.SelectD3D11FeatureLevel(_ => throw new InvalidOperationException()));
    }

    [Fact]
    public void SelectD3D11FeatureLevel_PlacaLegadaAteh10_1()
    {
        // Caso real do C-1: iGPU Sandy Bridge (DirectX 10.1) sem
        // Direct3D 12 — a sonda D3D12 devolve null e a D3D11 mede
        // o nível real em vez da tabela de referência por nome/ID.
        var consulted = new List<int>();
        string? got = Dxgi.SelectD3D11FeatureLevel(level => { consulted.Add(level); return level <= 0xa100; });
        Assert.Equal("10_1", got);
        Assert.Equal(new[] { 0xb100, 0xb000, 0xa100 }, consulted); // para no primeiro aceito
    }

    [Theory]
    [InlineData(0x9300, "9_3")]
    [InlineData(0x9200, "9_2")]
    [InlineData(0x9100, "9_1")]
    [InlineData(0xa000, "10_0")]
    public void SelectD3D11FeatureLevel_NiveisAntigos(int only, string expected) =>
        Assert.Equal(expected, Dxgi.SelectD3D11FeatureLevel(level => level == only));

    [Fact]
    public void LayoutDxgi_CasaComNativo()
    {
        if (IntPtr.Size != 8) return; // layout descrito é o de 64 bits
        Assert.Equal(312, Marshal.SizeOf<Dxgi.AdapterDesc1>());
        Assert.Equal(304, (int)Marshal.OffsetOf<Dxgi.AdapterDesc1>(nameof(Dxgi.AdapterDesc1.Flags)));
        Assert.Equal(256, (int)Marshal.OffsetOf<Dxgi.AdapterDesc1>(nameof(Dxgi.AdapterDesc1.VendorId)));
    }
}

