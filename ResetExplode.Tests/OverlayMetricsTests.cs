using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Catálogo do overlay: chaves únicas (a seleção do usuário é guardada por
/// chave), grupos conhecidos, rótulos presentes e padrões coerentes.
/// </summary>
public sealed class OverlayCatalogTests
{
    private static readonly string[] Groups = { "FPS", "GPU", "VRAM", "CPU", "RAM", "Outros" };

    [Fact]
    public void All_ChavesUnicasSemEspacos()
    {
        var keys = OverlayMetrics.All.Select(m => m.Key).ToArray();
        Assert.Equal(keys.Length, keys.Distinct().Count());
        Assert.All(keys, k =>
        {
            Assert.False(string.IsNullOrWhiteSpace(k));
            Assert.Equal(k.Trim(), k);
            Assert.DoesNotContain(' ', k);
        });
    }

    [Fact]
    public void All_GruposConhecidosERotulosPresentes()
    {
        Assert.All(OverlayMetrics.All, m =>
        {
            Assert.Contains(m.Group, Groups);
            Assert.False(string.IsNullOrWhiteSpace(m.Label));
        });
        // Todo grupo declarado tem ao menos uma métrica (senão a UI mostra seção vazia).
        Assert.All(Groups, g => Assert.Contains(OverlayMetrics.All, m => m.Group == g));
    }

    [Fact]
    public void Defaults_SaoExatamenteAsMarcadas()
    {
        var expected = OverlayMetrics.All.Where(m => m.Default).Select(m => m.Key).ToHashSet();
        Assert.Equal(expected, OverlayMetrics.Defaults());
        Assert.NotEmpty(expected);
        // Essenciais do overlay vêm ligados de fábrica.
        Assert.Contains("fps", expected);
        Assert.Contains("gpu_load", expected);
        Assert.Contains("cpu_load", expected);
    }

    [Fact]
    public void Defaults_CopiaIndependenteACadaChamada()
    {
        var a = OverlayMetrics.Defaults();
        a.Clear();
        Assert.NotEmpty(OverlayMetrics.Defaults());
    }

    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(3, 2, 5)]
    [InlineData(1, 0, 1)]
    [InlineData(0, 4, 4)]
    public void HardwareErrors_TotalSomaWheaEGpu(int whea, int gpu, int total)
    {
        var errors = new HardwareErrors(whea, gpu, null, null);
        Assert.Equal(total, errors.Total);
    }

    [Fact]
    public void NomeAcessivel_UnicoComGrupo()
    {
        var names = OverlayMetrics.All
            .Select(OverlayMetrics.AccessibleName).ToList();
        Assert.Equal(names.Count, names.Distinct().Count());
        Assert.Contains("Temperatura (GPU do overlay)", names);
        Assert.Contains("Temperatura (CPU do overlay)", names);
    }

    [Fact]
    public void Rotulos_TempoPorQuadroEPontoMaisQuenteEmPortugues()
    {
        // O mesmo sensor já se chama "Ponto mais quente" na lista de
        // sensores; o overlay usa os mesmos nomes em português.
        var byKey = OverlayMetrics.All.ToDictionary(m => m.Key, m => m.Label);
        Assert.Equal("Tempo por quadro (ms)", byKey["frametime"]);
        Assert.Equal("Mínimos (1% low, 10 s)", byKey["low1"]);
        Assert.Equal("Gráfico do tempo por quadro", byKey["graph"]);
        Assert.Equal("Ponto mais quente", byKey["gpu_hotspot"]);
    }

    [Fact]
    public void HardwareErrors_PreservaDetalheEErro()
    {
        var errors = new HardwareErrors(1, 2, "detalhe", "falha de leitura");
        Assert.Equal("detalhe", errors.LastDetail);
        Assert.Equal("falha de leitura", errors.Error);
    }
}

