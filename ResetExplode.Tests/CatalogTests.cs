using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Integridade dos catálogos embutidos: uma chave duplicada no overlay quebra a
/// preferência salva do usuário, e um desempate errado no banco de GPUs mostra
/// a especificação da placa errada.
/// </summary>
public sealed class OverlayMetricsTests
{
    [Fact]
    public void All_ChavesUnicasEGruposConhecidos()
    {
        var keys = OverlayMetrics.All.Select(m => m.Key).ToArray();
        Assert.Equal(keys.Length, keys.Distinct().Count());
        Assert.All(OverlayMetrics.All, m =>
        {
            Assert.False(string.IsNullOrWhiteSpace(m.Key));
            Assert.False(string.IsNullOrWhiteSpace(m.Label));
            Assert.Contains(m.Group, new[] { "FPS", "GPU", "VRAM", "CPU", "RAM", "Outros" });
        });
    }

    [Fact]
    public void All_GruposAparecemEmBlocosContinuos()
    {
        // A tela de escolha e o overlay percorrem o catálogo em ordem:
        // um grupo que volta depois de outro quebraria o agrupamento visual.
        var seen = new HashSet<string>();
        string? current = null;
        foreach (var metric in OverlayMetrics.All)
        {
            if (metric.Group == current) continue;
            Assert.True(seen.Add(metric.Group), $"Grupo {metric.Group} aparece em dois blocos.");
            current = metric.Group;
        }
    }

    [Fact]
    public void Defaults_SaoSubconjuntoDoCatalogoEIncluemOFps()
    {
        var defaults = OverlayMetrics.Defaults();
        Assert.Contains("fps", defaults);
        Assert.All(defaults, key => Assert.Contains(OverlayMetrics.All, m => m.Key == key && m.Default));
        Assert.Equal(OverlayMetrics.All.Count(m => m.Default), defaults.Count);
    }
}

public sealed class GpuSpecDbTests
{
    [Fact]
    public void Find_PlacaConhecida_IgnoraCaixaDosIds()
    {
        var spec = GpuSpecDb.Find("10de", "2b85", "NVIDIA GeForce RTX 5090");
        Assert.NotNull(spec);
        Assert.Equal("GB202", spec!.Chip);
        Assert.Equal("Blackwell", spec.Arch);
    }

    [Fact]
    public void Find_PlacaDesconhecida_RetornaNull()
    {
        Assert.Null(GpuSpecDb.Find("10DE", "FFFF", "Placa inventada"));
        Assert.Null(GpuSpecDb.Find("", "", ""));
    }

    [Theory]
    [InlineData("AMD Radeon RX 9070 XT", 4096)]
    [InlineData("AMD Radeon RX 9070", 3584)]
    [InlineData("AMD Radeon RX 7900 XTX", 6144)]
    [InlineData("AMD Radeon RX 7900 XT", 5376)]
    public void Find_MesmoIdComVariantes_DesempataPeloNome(string name, int shaders)
    {
        string device = name.Contains("9070", StringComparison.Ordinal) ? "7550" : "744C";
        var spec = GpuSpecDb.Find("1002", device, name);
        Assert.NotNull(spec);
        Assert.Equal(shaders, spec!.Shaders);
    }

    [Fact]
    public void Find_NomeAusenteComVariantes_NaoChutaModelo()
    {
        // Mesmo Device ID com variantes: sem nome que confirme o modelo,
        // melhor "fora do banco" do que especificação de outra placa.
        Assert.Null(GpuSpecDb.Find("1002", "7550", null));
        Assert.Null(GpuSpecDb.Find("1002", "67DF", "AMD Radeon Graphics"));
        Assert.Null(GpuSpecDb.Find("1002", "67DF", null));
    }

    [Theory]
    [InlineData("AMD Radeon RX 570", 2048, "Polaris 20")]
    [InlineData("Radeon RX 580 Series", 2304, "Polaris 20")]
    [InlineData("AMD Radeon RX 590", 2304, "Polaris 30")]
    [InlineData("AMD Radeon RX 480", 2304, "Polaris 10")]
    [InlineData("AMD Radeon RX 470", 2048, "Polaris 10")]
    public void Find_PolarisMesmoId_DesempataPeloModelo(string name, int shaders, string chip)
    {
        var spec = GpuSpecDb.Find("1002", "67DF", name);
        Assert.NotNull(spec);
        Assert.Equal(shaders, spec!.Shaders);
        Assert.Equal(chip, spec.Chip);
        Assert.Equal("GDDR5", spec.MemType);
    }

    [Fact]
    public void Find_ModeloPorTokenInteiro_570NaoCasaCom5700()
    {
        // "570" dentro de "5700" não pode casar: são placas de gerações distintas.
        Assert.Null(GpuSpecDb.Find("1002", "67DF", "AMD Radeon RX 5700 XT"));
        var xt = GpuSpecDb.Find("1002", "731F", "AMD Radeon RX 5700 XT");
        Assert.NotNull(xt);
        Assert.Equal(2560, xt!.Shaders);
        var comum = GpuSpecDb.Find("1002", "731F", "AMD Radeon RX 5700");
        Assert.NotNull(comum);
        Assert.Equal(2304, comum!.Shaders);
    }

    [Theory]
    [InlineData("687F", "Radeon RX Vega 64", 4096)]
    [InlineData("687F", "Radeon RX Vega 56", 3584)]
    [InlineData("73BF", "AMD Radeon RX 6900 XT", 5120)]
    [InlineData("73BF", "AMD Radeon RX 6800 XT", 4608)]
    [InlineData("73BF", "AMD Radeon RX 6800", 3840)]
    [InlineData("73FF", "AMD Radeon RX 6600 XT", 2048)]
    [InlineData("73FF", "AMD Radeon RX 6600", 1792)]
    [InlineData("7480", "AMD Radeon RX 7600 XT", 2048)]
    [InlineData("67FF", "AMD Radeon RX 560", 1024)]
    [InlineData("67EF", "AMD Radeon RX 460", 896)]
    public void Find_AmdAntigasEVariantes(string device, string name, int shaders)
    {
        var spec = GpuSpecDb.Find("1002", device, name);
        Assert.NotNull(spec);
        Assert.Equal(shaders, spec!.Shaders);
    }

    [Fact]
    public void ArchFeatures_CobreAsArquiteturasDoBanco()
    {
        foreach (var arch in new[] { "Blackwell", "Ada Lovelace", "Ampere", "Turing", "Pascal", "Maxwell", "Alchemist", "RDNA 4", "RDNA 3", "RDNA 2", "RDNA", "GCN 5", "GCN 4" })
        {
            Assert.True(GpuSpecDb.ArchFeatures.TryGetValue(arch, out var features), arch);
            Assert.False(string.IsNullOrWhiteSpace(features));
        }
    }

    [Theory]
    [InlineData("10DE", "13C2", "NVIDIA GeForce GTX 970", 1664)]
    [InlineData("10DE", "1B81", "NVIDIA GeForce GTX 1070", 1920)]
    [InlineData("10DE", "1C82", "NVIDIA GeForce GTX 1050 Ti", 768)]
    [InlineData("10DE", "2182", "NVIDIA GeForce GTX 1660 Ti", 1536)]
    [InlineData("10DE", "1F08", "NVIDIA GeForce RTX 2060", 1920)]
    [InlineData("10DE", "2584", "NVIDIA GeForce RTX 3050", 2560)]
    [InlineData("8086", "56A0", "Intel Arc A770", 4096)]
    [InlineData("8086", "56A5", "Intel Arc A380", 1024)]
    public void Find_NvidiaEIntelAntigas(string vendor, string device, string name, int shaders)
    {
        var spec = GpuSpecDb.Find(vendor, device, name);
        Assert.NotNull(spec);
        Assert.Equal(shaders, spec!.Shaders);
    }

    [Fact]
    public void Find_Rx5802048Sp_NaoCasaCom580Comum()
    {
        // Variante de 2048 shaders com o mesmo Device ID: exibir a spec
        // da 580 comum (2304) seria especificação errada.
        Assert.Null(GpuSpecDb.Find("1002", "67DF", "Radeon RX 580 2048SP"));
        Assert.NotNull(GpuSpecDb.Find("1002", "67DF", "Radeon RX 580 Series"));
    }

    [Fact]
    public void Banco_SemChaveDuplicada()
    {
        // Chave repetida no inicializador sobrescreve em silêncio
        // (aconteceu com 10DE:2204): guarda de fonte contra regressão.
        string fonte = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "GpuSpecDb.cs"));
        var chaves = System.Text.RegularExpressions.Regex
            .Matches(fonte, "\\[\"(?<k>[0-9A-F]{4}:[0-9A-F]{4})\"\\]")
            .Select(m => m.Groups["k"].Value).ToList();
        Assert.Equal(chaves.Count, chaves.Distinct().Count());
    }

    [Theory]
    [InlineData("1043", "ASUS")]
    [InlineData("1462", "MSI")]
    [InlineData("1da2", "Sapphire")]
    [InlineData("1558", "Clevo")] // base de notebooks vendidos no Brasil (Avell e montadoras)
    [InlineData("9999", "Desconhecido")] // sem o codigo hex na tela
    public void SubvendorName_ConhecidosEDesconhecido(string id, string expected)
    {
        Assert.Equal(expected, GpuSpecDb.SubvendorName(id));
    }
}
