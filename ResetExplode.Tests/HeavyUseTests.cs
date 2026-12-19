using System.Globalization;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Quem está pesando agora (item 3, parte 2, da fila de
/// Otimização): ranking de CPU/disco da amostra formatada do
/// Windows. Idle/_Total não são programas; CPU bruta soma por
/// núcleo e normaliza; leitura negativa é implausível e sai
/// daquela métrica sem contaminar as outras; sem leitura vira
/// ausência no texto, nunca zero nem acusação.
/// </summary>
public sealed class HeavyUseTests
{
    private static readonly CultureInfo Pt = CultureInfo.GetCultureInfo("pt-BR");

    private static HeavyUse.Row Row(string? name, long? cpu = null, long? io = null, long? ram = null) =>
        new(name, cpu, io, ram);

    // ---- BaseName / agrupamento ----

    [Theory]
    [InlineData("chrome#12", "chrome")]
    [InlineData("chrome#1", "chrome")]
    [InlineData("chrome", "chrome")]
    [InlineData("app#beta", "app#beta")]
    [InlineData("app#", "app#")]
    [InlineData("#1", "#1")]
    [InlineData(null, "")]
    [InlineData("  ", "")]
    public void BaseName_CortaSoSufixoNumerico(string? name, string expected) =>
        Assert.Equal(expected, HeavyUse.BaseName(name));

    [Fact]
    public void InstanciasSomamNoNomeBase()
    {
        var entries = HeavyUse.Aggregate(new[]
        {
            Row("chrome", cpu: 80, io: 1000, ram: 100),
            Row("chrome#1", cpu: 80, io: 2000, ram: 200),
        }, cores: 4);
        var e = Assert.Single(entries);
        Assert.Equal("chrome", e.Name);
        Assert.Equal(40.0, e.CpuPercent); // (80+80)/4 núcleos
        Assert.Equal(3000, e.IoBytesPerSec);
        Assert.Equal(300, e.RamBytes);
    }

    [Fact]
    public void IdleETotalFicamDeFora()
    {
        var entries = HeavyUse.Aggregate(new[]
        {
            Row("Idle", cpu: 700), Row("_Total", cpu: 800), Row("jogo", cpu: 100),
        }, cores: 8);
        var e = Assert.Single(entries);
        Assert.Equal("jogo", e.Name);
    }

    // ---- CPU ----

    [Fact]
    public void CpuNormalizaPelosNucleosELimitaEm100()
    {
        var entries = HeavyUse.Aggregate(new[] { Row("x", cpu: 1600) }, cores: 8);
        Assert.Equal(100.0, Assert.Single(entries).CpuPercent);
    }

    [Fact]
    public void SemNucleosValidos_CpuSemLeituraMasDiscoSegue()
    {
        var entries = HeavyUse.Aggregate(new[] { Row("x", cpu: 100, io: 5000) }, cores: 0);
        var e = Assert.Single(entries);
        Assert.Null(e.CpuPercent);
        Assert.Equal(5000, e.IoBytesPerSec);
    }

    [Fact]
    public void NegativoEhImplausivelESaiDaMetricaSemContaminar()
    {
        var entries = HeavyUse.Aggregate(new[]
        {
            Row("x", cpu: -50, io: -1, ram: -9),
            Row("x#1", cpu: 40, io: 2048, ram: 10),
        }, cores: 4);
        var e = Assert.Single(entries);
        Assert.Equal(10.0, e.CpuPercent);
        Assert.Equal(2048, e.IoBytesPerSec);
        Assert.Equal(10, e.RamBytes);
    }

    [Fact]
    public void SomaSaturaEmVezDeDarAVolta()
    {
        var entries = HeavyUse.Aggregate(new[]
        {
            Row("x", io: long.MaxValue - 1), Row("x#1", io: long.MaxValue - 1),
        }, cores: 2);
        Assert.Equal(long.MaxValue, Assert.Single(entries).IoBytesPerSec);
    }

    // ---- Rankings ----

    [Fact]
    public void TopCpuOrdenaDescrescenteECortaNoTopo()
    {
        var rows = Enumerable.Range(1, 7).Select(i => Row($"p{i}", cpu: i * 10)).ToList();
        var top = HeavyUse.TopByCpu(HeavyUse.Aggregate(rows, cores: 1));
        Assert.Equal(5, top.Count);
        Assert.Equal("p7", top[0].Name);
        Assert.Equal("p3", top[4].Name);
    }

    [Fact]
    public void EmpateResolvePeloNome_OrdemEstavel()
    {
        var entries = HeavyUse.Aggregate(new[]
        {
            Row("beta", cpu: 50), Row("alfa", cpu: 50),
        }, cores: 1);
        var top = HeavyUse.TopByCpu(entries);
        Assert.Equal(new[] { "alfa", "beta" }, top.Select(e => e.Name).ToArray());
    }

    [Fact]
    public void TopDiscoIgnoraSemLeituraDeDisco()
    {
        var entries = HeavyUse.Aggregate(new[]
        {
            Row("semdisco", cpu: 90), Row("comdisco", cpu: 1, io: 4096),
        }, cores: 1);
        var top = HeavyUse.TopByDisk(entries);
        Assert.Equal("comdisco", Assert.Single(top).Name);
    }

    // ---- Texto ----

    [Fact]
    public void TextoTrazOsNumerosEO_AvisoDeAmostra()
    {
        string text = HeavyUse.Text(new[]
        {
            Row("jogo", cpu: 200, io: 3 * 1048576),
            Row("fundo", cpu: 4, io: 10),
        }, cores: 4, Pt);
        Assert.Contains("jogo (50%)", text);
        Assert.Contains("jogo (3,0 MB/s)", text);
        Assert.Contains("deste momento", text);
        Assert.DoesNotContain("fundo", text); // abaixo do ruído nas duas métricas
    }

    [Fact]
    public void TextoSemNadaPesando_DizIssoSemListarZeros()
    {
        string text = HeavyUse.Text(new[] { Row("leve", cpu: 1, io: 10) }, cores: 4, Pt);
        Assert.Contains("nenhum programa pesando", text);
    }

    [Fact]
    public void TextoSemLeitura_AusenciaHonesta()
    {
        Assert.Contains("não deu para medir", HeavyUse.Text(null, 4, Pt));
        Assert.Contains("não deu para medir", HeavyUse.Text(Array.Empty<HeavyUse.Row>(), 4, Pt));
        Assert.Contains("não deu para medir", HeavyUse.Text(new[] { Row("Idle", cpu: 1) }, 4, Pt));
    }

    [Fact]
    public void TextoSemPrecoNemLink()
    {
        string text = HeavyUse.Text(new[] { Row("jogo", cpu: 400, io: 1048576) }, 4, Pt);
        Assert.DoesNotContain("http", text);
        Assert.DoesNotContain("R$", text);
    }

    [Theory]
    [InlineData(500, "0 KB/s")]
    [InlineData(2048, "2 KB/s")]
    [InlineData(1048576, "1,0 MB/s")]
    public void RateText_FormataPelaFaixa(long bytes, string expected) =>
        Assert.Equal(expected, HeavyUse.RateText(bytes, Pt));
}
