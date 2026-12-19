using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Checagens só leitura da Otimização (item 3 da fila): monitor,
/// canais e perfil da RAM e disco do sistema. Sem leitura ou com
/// leitura implausível, o veredito é SemLeitura — nunca acusação
/// nem aprovação sem prova. Nenhum texto promete mexer em BIOS,
/// mudar configuração ou apagar arquivo.
/// </summary>
public sealed class ReadOnlyChecksTests
{
    private static ReadOnlyChecks.Data Data(
        int? cur = 144, int? max = 144,
        int modules = 2, int? channels = 2,
        int configured = 3200, int target = 3200,
        long? free = 100L * 1073741824, long? total = 200L * 1073741824) =>
        new(cur, max, modules, channels, configured, target, free, total);

    private static ReadOnlyChecks.Check Get(
        IReadOnlyList<ReadOnlyChecks.Check> checks, string id) =>
        checks.Single(c => c.Id == id);

    // ---- Monitor ----

    [Fact]
    public void MonitorAbaixoDoMaximo_AtencaoComOsDoisNumeros()
    {
        var c = ReadOnlyChecks.Monitor(60, 144);
        Assert.Equal(ReadOnlyChecks.State.Attention, c.State);
        Assert.Contains("60 Hz", c.Text);
        Assert.Contains("144 Hz", c.Text);
    }

    [Fact]
    public void MonitorNoMaximo_Ok()
    {
        var c = ReadOnlyChecks.Monitor(144, 144);
        Assert.Equal(ReadOnlyChecks.State.Ok, c.State);
    }

    [Theory]
    [InlineData(null, 144)]
    [InlineData(60, null)]
    [InlineData(0, 144)]
    [InlineData(60, 0)]
    [InlineData(165, 144)] // atual acima do declarado: implausível
    [InlineData(2000, 2000)]
    public void MonitorSemLeituraConfiavel_SemLeitura(int? cur, int? max)
    {
        Assert.Equal(ReadOnlyChecks.State.Unknown,
            ReadOnlyChecks.Monitor(cur, max).State);
    }

    // ---- Canais da RAM ----

    [Fact]
    public void UmModulo_CanalUnico()
    {
        var c = ReadOnlyChecks.RamChannels(1, 1);
        Assert.Equal(ReadOnlyChecks.State.Attention, c.State);
        Assert.Contains("canal único", c.Text);
    }

    [Fact]
    public void DoisModulosMesmoCanal_Atencao()
    {
        Assert.Equal(ReadOnlyChecks.State.Attention,
            ReadOnlyChecks.RamChannels(2, 1).State);
    }

    [Fact]
    public void DoisCanais_Ok()
    {
        Assert.Equal(ReadOnlyChecks.State.Ok,
            ReadOnlyChecks.RamChannels(2, 2).State);
    }

    [Theory]
    [InlineData(0, null)]
    [InlineData(2, null)] // canais não identificados: não chuta
    public void RamSemLeitura_SemLeitura(int modules, int? channels)
    {
        Assert.Equal(ReadOnlyChecks.State.Unknown,
            ReadOnlyChecks.RamChannels(modules, channels).State);
    }

    // ---- Perfil da RAM ----

    [Fact]
    public void AbaixoDoPerfil_AtencaoSemPrometerMexerNaBios()
    {
        var c = ReadOnlyChecks.RamProfile(2400, 3200);
        Assert.Equal(ReadOnlyChecks.State.Attention, c.State);
        Assert.Contains("2400", c.Text);
        Assert.Contains("3200", c.Text);
        Assert.Contains("o app não mexe em BIOS", c.Text);
    }

    [Fact]
    public void NoPerfil_Ok()
    {
        Assert.Equal(ReadOnlyChecks.State.Ok,
            ReadOnlyChecks.RamProfile(3200, 3200).State);
    }

    [Fact]
    public void MargemDeCincoPorCento_NaoAcusa()
    {
        // 3040 é exatamente 95% de 3200: dentro da margem, Ok.
        Assert.Equal(ReadOnlyChecks.State.Ok,
            ReadOnlyChecks.RamProfile(3040, 3200).State);
        Assert.Equal(ReadOnlyChecks.State.Attention,
            ReadOnlyChecks.RamProfile(3039, 3200).State);
    }

    [Theory]
    [InlineData(0, 3200)]
    [InlineData(3200, 0)]
    public void PerfilSemLeitura_SemLeitura(int configured, int target)
    {
        Assert.Equal(ReadOnlyChecks.State.Unknown,
            ReadOnlyChecks.RamProfile(configured, target).State);
    }

    // ---- Disco do sistema ----

    [Fact]
    public void DiscoQuaseCheio_AtencaoUrgente()
    {
        var c = ReadOnlyChecks.SystemDisk(
            4L * 1073741824, 200L * 1073741824);
        Assert.Equal(ReadOnlyChecks.State.Attention, c.State);
        Assert.Contains("quase cheio", c.Text);
    }

    [Fact]
    public void DiscoApertado_Atencao()
    {
        var c = ReadOnlyChecks.SystemDisk(
            20L * 1073741824, 200L * 1073741824);
        Assert.Equal(ReadOnlyChecks.State.Attention, c.State);
        Assert.Contains("apertado", c.Text);
    }

    [Fact]
    public void DiscoFolga_Ok()
    {
        Assert.Equal(ReadOnlyChecks.State.Ok,
            ReadOnlyChecks.SystemDisk(
                100L * 1073741824, 200L * 1073741824).State);
    }

    [Theory]
    [InlineData(null, 200L)]
    [InlineData(100L, null)]
    [InlineData(100L, 0L)]
    [InlineData(300L, 200L)] // livre maior que o total: implausível
    public void DiscoSemLeitura_SemLeitura(long? freeGb, long? totalGb)
    {
        Assert.Equal(ReadOnlyChecks.State.Unknown,
            ReadOnlyChecks.SystemDisk(
                freeGb * 1073741824L, totalGb * 1073741824L).State);
    }

    // ---- Conjunto e texto ----

    [Fact]
    public void Evaluate_DevolveAsQuatroChecagensNaOrdem()
    {
        var checks = ReadOnlyChecks.Evaluate(Data());
        Assert.Equal(
            new[] { "monitor", "ram-canais", "ram-perfil", "disco-sistema" },
            checks.Select(c => c.Id).ToArray());
        Assert.All(checks, c =>
            Assert.Equal(ReadOnlyChecks.State.Ok, c.State));
    }

    [Fact]
    public void ChecksText_TrazAPalavraDoEstadoEmCadaLinha()
    {
        var checks = ReadOnlyChecks.Evaluate(Data(cur: 60, max: 144));
        string text = ReadOnlyChecks.ChecksText(checks);
        Assert.Contains("ATENÇÃO — Monitor", text);
        Assert.Contains("OK — Memória", text);
        Assert.Equal(4, text.Split('\n').Length);
    }

    [Fact]
    public void ChecksText_SemChecagens_Avisa()
    {
        Assert.Contains("Não deu", ReadOnlyChecks.ChecksText(null));
        Assert.Contains("Não deu",
            ReadOnlyChecks.ChecksText(new List<ReadOnlyChecks.Check>()));
    }

    [Fact]
    public void NenhumTextoPrometePrecoLinkOuAfiliado()
    {
        var checks = ReadOnlyChecks.Evaluate(Data(
            cur: 60, max: 144, modules: 1, channels: 1,
            configured: 2400, target: 3200,
            free: 4L * 1073741824, total: 200L * 1073741824));
        string all = ReadOnlyChecks.ChecksText(checks);
        Assert.DoesNotContain("http", all, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("R$", all);
        Assert.DoesNotContain("compre", all, StringComparison.OrdinalIgnoreCase);
    }
}
