using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Estimativa local de FPS e índices de hardware: a chave mais longa vence
/// (5070 Ti não é 5070), cada fator mexe só no teto certo e nome ausente
/// vira "desconhecido", não exceção. Complementa GameCatalogTests.
/// </summary>
public sealed class HardwareIndexTests
{
    [Theory]
    [InlineData("NVIDIA GeForce RTX 5070 Ti", 150)]
    [InlineData("NVIDIA GeForce RTX 5070", 118)]
    [InlineData("NVIDIA GeForce RTX 4070 Ti SUPER", 136)]
    [InlineData("NVIDIA GeForce RTX 4070 SUPER", 116)]
    [InlineData("NVIDIA GeForce RTX 4070", 100)]
    [InlineData("AMD Radeon RX 7900 XTX", 170)]
    [InlineData("AMD Radeon RX 7900 XT", 150)]
    [InlineData("Intel(R) Arc(TM) B580 Graphics", 80)]
    [InlineData("amd radeon rx 9070 xt", 160)]
    public void GpuPerf_ChaveMaisLongaVence(string name, double expected) =>
        Assert.Equal(expected, GameCatalog.GpuPerf(name));

    [Theory]
    [InlineData("AMD Ryzen 7 7800X3D 8-Core Processor", 128)]
    [InlineData("AMD Ryzen 9 9950X3D", 138)]
    [InlineData("AMD Ryzen 5 5600X", 76)]
    [InlineData("AMD Ryzen 5 5600", 73)]
    [InlineData("Intel(R) Core(TM) i7-13700K", 108)]
    public void CpuPerf_ChaveMaisLongaVence(string name, double expected) =>
        Assert.Equal(expected, GameCatalog.CpuPerf(name));

    [Fact]
    public void Perf_DesconhecidoOuAusente_RetornaNull()
    {
        Assert.Null(GameCatalog.GpuPerf("Placa inventada 9000"));
        Assert.Null(GameCatalog.CpuPerf("Processador inventado"));
        Assert.Null(GameCatalog.GpuPerf(null));
        Assert.Null(GameCatalog.GpuPerf("  "));
        Assert.Null(GameCatalog.CpuPerf(null));
        Assert.Equal("", GameCatalog.ShortGpuName(null));
        Assert.Equal("", GameCatalog.ShortCpuName(null));
    }

    [Theory]
    [InlineData("AMD Radeon RX 9070 XT", "RX 9070 XT")]
    [InlineData("Intel Arc B580 Graphics", "Arc B580")]
    [InlineData("AMD Radeon(TM) Graphics", "Radeon Graphics")]
    [InlineData("NVIDIA GeForce RTX 4070 SUPER", "RTX 4070 SUPER")]
    public void ShortGpuName_Variantes(string name, string expected) =>
        Assert.Equal(expected, GameCatalog.ShortGpuName(name));

    [Theory]
    [InlineData("Intel(R) Core(TM) i7-13700K CPU @ 3.40GHz", "Core i7-13700K")]
    [InlineData("13th Gen Intel(R) Core(TM) i5-13400", "Core i5-13400")]
    [InlineData("AMD Ryzen 5 5600 6-Core Processor", "Ryzen 5 5600")]
    public void ShortCpuName_Variantes(string name, string expected) =>
        Assert.Equal(expected, GameCatalog.ShortCpuName(name));

    [Fact]
    public void Catalogo_JogosUnicosEValoresPositivos()
    {
        string[] names = GameCatalog.Games.Select(g => g.Name).ToArray();
        Assert.Equal(names.Length, names.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.All(GameCatalog.Games, g =>
        {
            Assert.False(string.IsNullOrWhiteSpace(g.Genre));
            Assert.True(g.GpuRef > 0 && g.CpuCap > 0 && g.EngineCap >= 0, g.Name);
        });
    }
}

public sealed class FpsEstimateTests
{
    private static FpsEstimate Estimate(double gpuRef = 100, double cpuCap = 1000, double engineCap = 0,
        double gpu = 100, double cpu = 100, string res = "1920x1080", string preset = "Alto",
        string upscaling = "Off") =>
        GameCatalog.Estimate(new GameInfo("Teste", "FPS", gpuRef, cpuCap, engineCap),
            gpu, cpu, res, preset, upscaling);

    [Fact]
    public void Fatores_TabelasEDesconhecidoNeutro()
    {
        Assert.Equal(1.0, GameCatalog.ResolutionFactor("1920x1080"));
        Assert.Equal(0.72, GameCatalog.ResolutionFactor("2560x1440"));
        Assert.Equal(0.42, GameCatalog.ResolutionFactor("3840x2160"));
        Assert.Equal(1.0, GameCatalog.ResolutionFactor("outra"));
        Assert.Equal(1.6, GameCatalog.PresetFactor("Baixo"));
        Assert.Equal(1.3, GameCatalog.PresetFactor("Médio"));
        Assert.Equal(1.0, GameCatalog.PresetFactor("Alto"));
        Assert.Equal(0.82, GameCatalog.PresetFactor("Ultra"));
        Assert.Equal(1.25, GameCatalog.UpscalingFactor("Quality", "1920x1080"));
        Assert.Equal(1.4, GameCatalog.UpscalingFactor("Quality", "2560x1440"));
        Assert.Equal(1.45, GameCatalog.UpscalingFactor("Performance", "1920x1080"));
        Assert.Equal(1.75, GameCatalog.UpscalingFactor("Performance", "3840x2160"));
        Assert.Equal(1.0, GameCatalog.UpscalingFactor("Off", "1920x1080"));
    }

    [Fact]
    public void Estimate_LimitadoPelaGpu_ComLowDe75PorCento()
    {
        FpsEstimate e = Estimate(gpu: 50);
        Assert.Equal(50, e.Avg);
        Assert.Equal(38, e.Low1);
        Assert.Equal(Bottleneck.Gpu, e.Limiter);
    }

    [Fact]
    public void Estimate_LimitadoPelaCpu()
    {
        FpsEstimate e = Estimate(gpuRef: 1000, cpuCap: 100, cpu: 50);
        Assert.Equal(50, e.Avg);
        Assert.Equal(Bottleneck.Cpu, e.Limiter);
    }

    [Fact]
    public void Estimate_PresetMexePoucoNoTetoDaCpu()
    {
        Assert.Equal(110, Estimate(gpuRef: 1000, cpuCap: 100, preset: "Baixo").Avg);
        Assert.Equal(95, Estimate(gpuRef: 1000, cpuCap: 100, preset: "Ultra").Avg);
    }

    [Fact]
    public void Estimate_ResolucaoEUpscalingSoNaGpu()
    {
        Assert.Equal(42, Estimate(res: "3840x2160").Avg);
        FpsEstimate e = Estimate(res: "2560x1440", upscaling: "Quality");
        Assert.Equal(101, e.Avg);
        Assert.Equal(76, e.Low1);
    }

    [Fact]
    public void Estimate_TravaDaEngineAcimaDoFpsNaoLimita_EmpateEhGpu()
    {
        FpsEstimate e = Estimate(engineCap: 144);
        Assert.Equal(100, e.Avg);
        Assert.Equal(Bottleneck.Gpu, e.Limiter);
        Assert.Equal(Bottleneck.Gpu, Estimate(gpuRef: 100, cpuCap: 100).Limiter);
    }

    [Fact]
    public void Perf_HardwarePopularAntigoTemIndice()
    {
        // Hardware de validação e o mais comum no Brasil: sem índice, a
        // estimativa local simplesmente não existia para essas máquinas.
        Assert.NotNull(GameCatalog.CpuPerf("AMD Ryzen 5 3600 6-Core Processor"));
        Assert.NotNull(GameCatalog.GpuPerf("Radeon RX 570 Series"));
        Assert.NotNull(GameCatalog.GpuPerf("NVIDIA GeForce GTX 1050 Ti"));
        Assert.True(GameCatalog.GpuPerf("Radeon RX 580") > GameCatalog.GpuPerf("Radeon RX 570"));
    }

    [Fact]
    public void Perf_FronteiraDeTokenNaoConfundeApuNemModeloMaior()
    {
        Assert.True(GameCatalog.CpuPerf("AMD Ryzen 5 5600G") < GameCatalog.CpuPerf("AMD Ryzen 5 5600"));
        Assert.True(GameCatalog.GpuPerf("Radeon RX 5700 XT") > GameCatalog.GpuPerf("Radeon RX 570") * 2);
        Assert.Null(GameCatalog.CpuPerf("AMD Ryzen 5 5600GT"));
    }

    [Fact]
    public void Estimate_IndiceInvalidoViraZero()
    {
        var game = new GameInfo("Teste", "FPS", 100, 100);
        Assert.Equal(0, GameCatalog.Estimate(game, double.NaN, 100, "1920x1080", "Alto", "Off").Avg);
        Assert.Equal(0, GameCatalog.Estimate(game, 100, double.PositiveInfinity, "1920x1080", "Alto", "Off").Avg);
        Assert.Equal(0, GameCatalog.Estimate(game, -50, 100, "1920x1080", "Alto", "Off").Avg);
    }

    [Fact]
    [Theory]
    [InlineData("AMD Radeon(TM) Graphics", "AMD Radeon Graphics")]
    [InlineData("Intel(R) UHD Graphics 630", "Intel UHD Graphics 630")]
    [InlineData("NVIDIA GeForce RTX 4060", "NVIDIA GeForce RTX 4060")] // marca fica
    [InlineData("Radeon  RX  570", "Radeon RX 570")]
    [InlineData(null, "")]
    [InlineData("", "")]
    public void DisplayGpuName_SoTiraMarcaRegistrada(string? name, string expected) =>
        Assert.Equal(expected, GameCatalog.DisplayGpuName(name));

    [Fact]
    public void ShortCpuName_SemEspacoAntesDoCoreNaoLanca()
    {
        Assert.Equal("7700X8", GameCatalog.ShortCpuName("7700X8-Core Processor"));
    }
}
