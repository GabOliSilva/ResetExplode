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
    public void Find_NomeAusente_NaoLancaEValeAPrimeiraVariante()
    {
        var spec = GpuSpecDb.Find("1002", "7550", null);
        Assert.NotNull(spec);
        Assert.Equal(4096, spec!.Shaders);
    }

    [Fact]
    public void ArchFeatures_CobreAsArquiteturasDoBanco()
    {
        foreach (var arch in new[] { "Blackwell", "Ada Lovelace", "Ampere", "RDNA 4", "RDNA 3", "RDNA 2" })
        {
            Assert.True(GpuSpecDb.ArchFeatures.TryGetValue(arch, out var features), arch);
            Assert.False(string.IsNullOrWhiteSpace(features));
        }
    }

    [Theory]
    [InlineData("1043", "ASUS")]
    [InlineData("1462", "MSI")]
    [InlineData("1da2", "Sapphire")]
    [InlineData("9999", "Desconhecido (9999)")]
    public void SubvendorName_ConhecidosEDesconhecido(string id, string expected)
    {
        Assert.Equal(expected, GpuSpecDb.SubvendorName(id));
    }
}
