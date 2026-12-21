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

    // Frente P (fila D4 #28/#29): a ordem CORRETA mudou de propósito —
    // é a do mockup aprovado (Disco → Memória no perfil → Monitor →
    // Canais), e os nomes exibidos são os distintos do mockup
    // ("Taxa do monitor", "Memória no perfil dela", "Canais da
    // memória"). As asserções travam a ordem e os nomes novos.
    [Fact]
    public void Evaluate_DevolveAsQuatroChecagensNaOrdem()
    {
        var checks = ReadOnlyChecks.Evaluate(Data());
        Assert.Equal(
            new[] { "disco-sistema", "ram-perfil", "monitor", "ram-canais" },
            checks.Select(c => c.Id).ToArray());
        Assert.All(checks, c =>
            Assert.Equal(ReadOnlyChecks.State.Ok, c.State));
    }

    [Fact]
    public void ChecksText_TrazAPalavraDoEstadoEmCadaLinha()
    {
        var checks = ReadOnlyChecks.Evaluate(Data(cur: 60, max: 144));
        string text = ReadOnlyChecks.ChecksText(checks);
        Assert.Contains("ATENÇÃO — Taxa do monitor", text);
        Assert.Contains("OK — Memória no perfil dela", text);
        Assert.Contains("OK — Canais da memória", text);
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

    // ---- Derivação dos fatos de RAM do Assistente de upgrade ----
    // Sem a derivação (RamUpgradeFacts), estes testes nem compilam;
    // com uma derivação que chute (null virando afirmação, ou o
    // contrário), as bordas abaixo falham.

    [Fact]
    public void Fatos_SemNenhumaLeitura_TudoNull()
    {
        var (single, below) = ReadOnlyChecks.RamUpgradeFacts(
            Data(modules: 0, channels: null, configured: 0, target: 0));
        Assert.Null(single);
        Assert.Null(below);
    }

    [Fact]
    public void Fatos_UmModulo_CanalUnicoTrue()
    {
        var (single, _) = ReadOnlyChecks.RamUpgradeFacts(
            Data(modules: 1, channels: 1));
        Assert.True(single);
    }

    [Fact]
    public void Fatos_DoisModulosMesmoCanal_CanalUnicoTrue()
    {
        var (single, _) = ReadOnlyChecks.RamUpgradeFacts(
            Data(modules: 2, channels: 1));
        Assert.True(single);
    }

    [Fact]
    public void Fatos_DoisCanais_CanalUnicoFalse()
    {
        var (single, _) = ReadOnlyChecks.RamUpgradeFacts(
            Data(modules: 2, channels: 2));
        Assert.False(single);
    }

    [Fact]
    public void Fatos_CanaisNaoIdentificados_CanalUnicoNull()
    {
        var (single, _) = ReadOnlyChecks.RamUpgradeFacts(
            Data(modules: 2, channels: null));
        Assert.Null(single);
    }

    [Fact]
    public void Fatos_AbaixoDoPerfil_BelowProfileTrue()
    {
        var (_, below) = ReadOnlyChecks.RamUpgradeFacts(
            Data(configured: 2400, target: 3200));
        Assert.True(below);
    }

    [Fact]
    public void Fatos_NoPerfil_BelowProfileFalse()
    {
        var (_, below) = ReadOnlyChecks.RamUpgradeFacts(
            Data(configured: 3200, target: 3200));
        Assert.False(below);
    }

    [Fact]
    public void Fatos_MargemDeCincoPorCento_EspelhaAReguaDoPerfil()
    {
        // 3040 é exatamente 95% de 3200: dentro da margem, false.
        var (_, dentro) = ReadOnlyChecks.RamUpgradeFacts(
            Data(configured: 3040, target: 3200));
        Assert.False(dentro);
        var (_, fora) = ReadOnlyChecks.RamUpgradeFacts(
            Data(configured: 3039, target: 3200));
        Assert.True(fora);
    }

    [Theory]
    [InlineData(0, 3200)]
    [InlineData(3200, 0)]
    public void Fatos_SemVelocidadeOuSemAlvo_BelowProfileNull(
        int configured, int target)
    {
        var (_, below) = ReadOnlyChecks.RamUpgradeFacts(
            Data(configured: configured, target: target));
        Assert.Null(below);
    }

    // ---- Ponta a ponta: Data -> fatos -> Assistente de upgrade ----

    private static UpgradeFacts FatosDoAssistente(
        ReadOnlyChecks.Data data, Limiter main)
    {
        var (single, below) = ReadOnlyChecks.RamUpgradeFacts(data);
        return new UpgradeFacts(
            true, 30,
            new List<(Limiter, double)> { (main, 80) },
            1.0, single, below);
    }

    [Fact]
    public void PontaAPonta_CpuLimitadorECanalUnico_PassoDoSegundoPente()
    {
        var advice = UpgradeAdvisor.Advise(FatosDoAssistente(
            Data(modules: 1, channels: 1), Limiter.Cpu));
        string all = advice.Title + "\n" + string.Join("\n", advice.Steps);
        Assert.Contains("segundo pente", all);
        Assert.Contains("canal único", all);
    }

    [Fact]
    public void PontaAPonta_CpuLimitadorEAbaixoDoPerfil_PassoDoXmpExpo()
    {
        var advice = UpgradeAdvisor.Advise(FatosDoAssistente(
            Data(configured: 2400, target: 3200), Limiter.Cpu));
        string all = advice.Title + "\n" + string.Join("\n", advice.Steps);
        Assert.Contains("XMP/EXPO", all);
    }

    [Fact]
    public void PontaAPonta_TextoDaPagina_CpuECanalUnico_TrazOSegundoPente()
    {
        var (single, below) = ReadOnlyChecks.RamUpgradeFacts(
            Data(modules: 2, channels: 1));
        string text = BottleneckPresentation.UpgradeText(
            true, 30,
            new List<(Limiter, double)> { (Limiter.Cpu, 80) },
            1.0, single, below);
        Assert.Contains("segundo pente", text);
    }

    [Fact]
    public void PontaAPonta_SemLeitura_NenhumaAfirmacaoDeRam()
    {
        var advice = UpgradeAdvisor.Advise(FatosDoAssistente(
            Data(modules: 0, channels: null, configured: 0, target: 0),
            Limiter.Cpu));
        string all = advice.Title + "\n" + string.Join("\n", advice.Steps);
        Assert.DoesNotContain("segundo pente", all);
        Assert.DoesNotContain("canal único", all);
        Assert.DoesNotContain("XMP/EXPO", all);
    }

    [Fact]
    public void PontaAPonta_RamLimitadoraSemLeitura_PassoDeCapacidadeSemCanalUnico()
    {
        var advice = UpgradeAdvisor.Advise(FatosDoAssistente(
            Data(modules: 0, channels: null, configured: 0, target: 0),
            Limiter.Ram));
        string all = advice.Title + "\n" + string.Join("\n", advice.Steps);
        Assert.Contains("aumente a quantidade de RAM", all);
        Assert.DoesNotContain("segundo pente", all);
        Assert.DoesNotContain("canal único", all);
    }
}
