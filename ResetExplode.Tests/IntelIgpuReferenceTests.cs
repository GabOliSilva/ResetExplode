using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Item I-11 da auditoria de hardware: a integrada Intel das
/// máquinas antigas ganhava modelo só nas Arc. A régua é prova,
/// não chute: ID PCI que identifica a geração, ou o modelo exato
/// do processador Sandy/Ivy na lista fechada. Nome genérico sem
/// prova continua sem modelo, e nenhum número de especificação
/// é inventado (die/TDP de integrada são do processador).
/// </summary>
public sealed class IntelIgpuReferenceTests
{
    [Theory]
    [InlineData("0162", "HD Graphics 4000 (referência)")]
    [InlineData("0412", "HD Graphics 4600 (referência)")]
    [InlineData("0A16", "HD Graphics 4400 (referência)")]
    [InlineData("1622", "Iris Pro Graphics 6200 (referência)")]
    [InlineData("1912", "HD Graphics 530 (referência)")]
    [InlineData("1916", "HD Graphics 520 (referência)")]
    [InlineData("5916", "HD Graphics 620 (referência)")]
    [InlineData("5912", "HD Graphics 630 (referência)")]
    [InlineData("8A52", "Iris Plus Graphics G7 (referência)")]
    [InlineData("9A49", "Iris Xe Graphics (referência)")]
    public void Label_NomeGenericoComIdPciConhecido_DevolveModelo(string dev, string esperado)
    {
        Assert.Equal(esperado,
            IntelIgpuReference.Label("Intel(R) HD Graphics", "8086", dev, null));
    }

    [Theory]
    [InlineData("3E92")]
    [InlineData("9BC8")]
    public void Label_NomeGenericoUhdComIdPci_DevolveUhd630(string dev)
    {
        Assert.Equal("UHD Graphics 630 (referência)",
            IntelIgpuReference.Label("Intel(R) UHD Graphics", "8086", dev, null));
    }

    [Theory]
    [InlineData("Intel(R) Core(TM) i5-2500 CPU @ 3.30GHz", "HD Graphics 2000 (referência)")]
    [InlineData("Intel(R) Core(TM) i5-2500K CPU @ 3.30GHz", "HD Graphics 3000 (referência)")]
    [InlineData("Intel(R) Core(TM) i7-2600 CPU @ 3.40GHz", "HD Graphics 2000 (referência)")]
    [InlineData("Intel(R) Core(TM) i7-2600K CPU @ 3.40GHz", "HD Graphics 3000 (referência)")]
    [InlineData("Intel(R) Core(TM) i3-2100 CPU @ 3.10GHz", "HD Graphics 2000 (referência)")]
    [InlineData("Intel(R) Core(TM) i3-2125 CPU @ 3.30GHz", "HD Graphics 3000 (referência)")]
    public void Label_SandyBridgeIdAmbiguo_CruzaComOProcessador(string cpu, string esperado)
    {
        // É o caso real do amigo de Gabriel: driver expõe só
        // "Intel(R) HD Graphics" e o ID 0102/0112 cobre HD, 2000
        // e 3000 — quem decide é o processador.
        Assert.Equal(esperado,
            IntelIgpuReference.Label("Intel(R) HD Graphics", "8086", "0102", cpu));
        Assert.Equal(esperado,
            IntelIgpuReference.Label("Intel(R) HD Graphics", "8086", "0112", cpu));
    }

    [Theory]
    [InlineData("Intel(R) Core(TM) i5-3570 CPU @ 3.40GHz", "HD Graphics 2500 (referência)")]
    [InlineData("Intel(R) Core(TM) i5-3570K CPU @ 3.40GHz", "HD Graphics 4000 (referência)")]
    [InlineData("Intel(R) Core(TM) i7-3770 CPU @ 3.40GHz", "HD Graphics 4000 (referência)")]
    [InlineData("Intel(R) Core(TM) i3-3220 CPU @ 3.30GHz", "HD Graphics 2500 (referência)")]
    [InlineData("Intel(R) Core(TM) i3-3225 CPU @ 3.30GHz", "HD Graphics 4000 (referência)")]
    public void Label_IvyBridgeIdAmbiguo_CruzaComOProcessador(string cpu, string esperado)
    {
        Assert.Equal(esperado,
            IntelIgpuReference.Label("Intel(R) HD Graphics", "8086", "0152", cpu));
    }

    [Fact]
    public void Label_IdAmbiguoSemProcessadorConhecido_NaoChuta()
    {
        Assert.Null(IntelIgpuReference.Label("Intel(R) HD Graphics", "8086", "0102", null));
        Assert.Null(IntelIgpuReference.Label("Intel(R) HD Graphics", "8086", "0112", ""));
        Assert.Null(IntelIgpuReference.Label(
            "Intel(R) HD Graphics", "8086", "0152", "Processador desconhecido"));
        // Modelo real mas fora da lista fechada: sem chute.
        Assert.Null(IntelIgpuReference.Label(
            "Intel(R) HD Graphics", "8086", "0102",
            "Intel(R) Core(TM) i5-2405S CPU @ 2.50GHz"));
    }

    [Fact]
    public void Label_NomeQueJaTrazOModelo_NaoRepete()
    {
        Assert.Null(IntelIgpuReference.Label(
            "Intel(R) HD Graphics 4000", "8086", "0162", null));
        Assert.Null(IntelIgpuReference.Label(
            "Intel(R) UHD Graphics 630", "8086", "3E92", null));
        Assert.Null(IntelIgpuReference.Label(
            "Intel(R) HD Graphics 530", "8086", "1912", null));
    }

    [Fact]
    public void Label_ForaDaIntelOuSemId_NaoDevolve()
    {
        Assert.Null(IntelIgpuReference.Label("NVIDIA GeForce GTX 970", "10DE", "13C2", null));
        Assert.Null(IntelIgpuReference.Label("AMD Radeon RX 570", "1002", "67DF", null));
        Assert.Null(IntelIgpuReference.Label("Intel(R) HD Graphics", "8086", null, null));
        Assert.Null(IntelIgpuReference.Label("Intel(R) HD Graphics", null, "1912", null));
        Assert.Null(IntelIgpuReference.Label("Intel(R) HD Graphics", "8086", "FFFF", null));
    }

    [Theory]
    [InlineData("Intel(R) Core(TM) i5-2500K CPU @ 3.30GHz", "HD Graphics 3000")]
    [InlineData("INTEL CORE I7-3770", "HD Graphics 4000")]
    [InlineData("Intel(R) Core(TM) i5-2410M CPU @ 2.30GHz", "HD Graphics 3000")]
    [InlineData("Intel(R) Core(TM) i7-3630QM CPU @ 2.40GHz", "HD Graphics 4000")]
    [InlineData("AMD Ryzen 5 3600", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    [InlineData("Intel(R) Core(TM) i5-10400 CPU @ 2.90GHz", null)] // fora de Sandy/Ivy: sem chute
    public void ByCpuModel_ModeloExatoDaListaFechada(string? cpu, string? esperado)
    {
        Assert.Equal(esperado, IntelIgpuReference.ByCpuModel(cpu));
    }

    [Fact]
    public void Coletor_UsaAReferenciaSoParaIntelForaDoBanco()
    {
        string fonte = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "GpuInfoCollector.cs"));
        Assert.Contains("IntelIgpuReference.Label(name, ven, dev, cpuName)", fonte);
        Assert.Contains("Modelo integrado (referência)", fonte);
    }
}
