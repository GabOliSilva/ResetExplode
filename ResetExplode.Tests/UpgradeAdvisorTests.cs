using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Assistente de upgrade v1 sobre o Gargalo: a ordem de troca sai só da
/// sessão medida. Sem sessão válida, sem afirmação sobre RAM sem leitura
/// e sem troca para temperatura ou FPS travado.
/// </summary>
public sealed class UpgradeAdvisorTests
{
    private static UpgradeFacts Facts(
        IReadOnlyList<(Limiter Limiter, double Pct)> distribution,
        bool sawGame = true,
        int diagnosticCount = 30,
        double balanceRatio = 1.0,
        bool? ramSingleChannel = null,
        bool? ramBelowProfile = null) =>
        new(sawGame, diagnosticCount, distribution, balanceRatio,
            ramSingleChannel, ramBelowProfile);

    private static string AllText(UpgradeAdvice advice) =>
        advice.Title + "\n" + string.Join("\n", advice.Steps);

    // (a) Sem sessão válida, nenhuma troca é indicada. Uma implementação
    // ingênua que olhasse só o limitador principal falharia aqui.
    [Fact]
    public void SemJogo_NaoIndicaTroca()
    {
        var advice = UpgradeAdvisor.Advise(Facts(
            new List<(Limiter, double)> { (Limiter.Gpu, 90) },
            sawGame: false, diagnosticCount: 30));
        Assert.Contains("Meça jogando", advice.Title);
        Assert.Single(advice.Steps);
        Assert.DoesNotContain("Comece pela", AllText(advice));
        Assert.DoesNotContain("placa de vídeo foi o limite", AllText(advice));
    }

    [Fact]
    public void AmostrasInsuficientes_NaoIndicaTroca()
    {
        var advice = UpgradeAdvisor.Advise(Facts(
            new List<(Limiter, double)> { (Limiter.Cpu, 80) },
            diagnosticCount: BottleneckSession.MinDiagnosticSamples - 1));
        Assert.Contains("Meça jogando", advice.Title);
        Assert.Single(advice.Steps);
        Assert.DoesNotContain("Comece pela", AllText(advice));
    }

    [Fact]
    public void DistribuicaoVazia_NaoIndicaTroca()
    {
        var advice = UpgradeAdvisor.Advise(Facts(new List<(Limiter, double)>()));
        Assert.Contains("Meça jogando", advice.Title);
        Assert.Single(advice.Steps);
    }

    // (a)/(i) Percentual inválido invalida a evidência: não vira número
    // nem some em silêncio deixando o restante mandar no conselho.
    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(-5)]
    [InlineData(101)]
    public void PercentualInvalido_NaoIndicaTroca(double pctRuim)
    {
        var advice = UpgradeAdvisor.Advise(Facts(
            new List<(Limiter, double)> { (Limiter.Gpu, 60), (Limiter.Cpu, pctRuim) }));
        Assert.Contains("Meça jogando", advice.Title);
        Assert.DoesNotContain("NaN", AllText(advice));
        Assert.DoesNotContain("Comece pela", AllText(advice));
    }

    // (b) Temperatura é refrigeração, não peça nova — passo único,
    // mesmo com secundário acima de 30%.
    [Fact]
    public void Termico_PassoUnicoDeRefrigeracao()
    {
        var advice = UpgradeAdvisor.Advise(Facts(
            new List<(Limiter, double)> { (Limiter.Thermal, 62), (Limiter.Gpu, 38) }));
        Assert.Equal("Não troque peça ainda", advice.Title);
        var step = Assert.Single(advice.Steps);
        Assert.Contains("62 %", step);
        Assert.Contains("refrigeração", step);
        Assert.Contains("Peça nova não resolve temperatura", step);
        Assert.DoesNotContain("Depois, observe", AllText(advice));
    }

    // (c) Equilibrado ou FPS travado: trocar peça não destrava.
    [Fact]
    public void Capped_NaoTrocaNada()
    {
        var advice = UpgradeAdvisor.Advise(Facts(
            new List<(Limiter, double)> { (Limiter.Capped, 85), (Limiter.Gpu, 15) }));
        Assert.Equal("Não troque nada ainda", advice.Title);
        var step = Assert.Single(advice.Steps);
        Assert.Contains("85 %", step);
        Assert.Contains("equilibrada", step);
        Assert.Contains("V-Sync", step);
        Assert.Contains("não destrava", step);
    }

    // (d) VRAM é soldada na placa; RAM do sistema não resolve VRAM.
    [Fact]
    public void Vram_ComecaPelaPlacaDeVideo()
    {
        var advice = UpgradeAdvisor.Advise(Facts(
            new List<(Limiter, double)> { (Limiter.Vram, 70), (Limiter.Gpu, 30 - 10) }));
        Assert.Equal("Comece pela placa de vídeo", advice.Title);
        var step = advice.Steps[0];
        Assert.Contains("70 %", step);
        Assert.Contains("soldada", step);
        Assert.Contains("RAM do sistema não resolve", step);
    }

    // (e) GPU no limite sem CPU atrás: só a troca da placa, sem alarme.
    [Fact]
    public void Gpu_SemCpuAtras_SemAvisoDeCpu()
    {
        var advice = UpgradeAdvisor.Advise(Facts(
            new List<(Limiter, double)> { (Limiter.Gpu, 75), (Limiter.Cpu, 25) },
            balanceRatio: 1.0));
        Assert.Equal("Comece pela placa de vídeo", advice.Title);
        Assert.Contains("75 %", advice.Steps[0]);
        Assert.Contains("não resolve um limite de CPU", advice.Steps[0]);
        Assert.DoesNotContain("pode virar o limite", AllText(advice));
    }

    // (e) Razão acima de 1,3 (a régua do Balance): a CPU pode virar o
    // limite depois da troca. Em 1,3 exato e com razão inválida, não.
    [Fact]
    public void Gpu_ComCpuAtras_AvisaQueCpuPodeVirarOLimite()
    {
        var advice = UpgradeAdvisor.Advise(Facts(
            new List<(Limiter, double)> { (Limiter.Gpu, 75), (Limiter.Cpu, 25) },
            balanceRatio: 1.5));
        Assert.Contains("já está atrás", AllText(advice));
        Assert.Contains("pode virar o limite depois da troca", AllText(advice));

        var noLimiar = UpgradeAdvisor.Advise(Facts(
            new List<(Limiter, double)> { (Limiter.Gpu, 75), (Limiter.Cpu, 25) },
            balanceRatio: 1.3));
        Assert.DoesNotContain("pode virar o limite", AllText(noLimiar));

        var invalida = UpgradeAdvisor.Advise(Facts(
            new List<(Limiter, double)> { (Limiter.Gpu, 75), (Limiter.Cpu, 25) },
            balanceRatio: double.NaN));
        Assert.DoesNotContain("pode virar o limite", AllText(invalida));
    }

    // (e) Com GPU principal e canal único lido, a GPU vem primeiro e a
    // RAM entra como passo seguinte — nunca antes dela.
    [Fact]
    public void Gpu_ComCanalUnico_RamDepoisDaGpu()
    {
        var advice = UpgradeAdvisor.Advise(Facts(
            new List<(Limiter, double)> { (Limiter.Gpu, 70), (Limiter.Cpu, 20) },
            ramSingleChannel: true));
        Assert.Contains("placa de vídeo", advice.Steps[0]);
        Assert.DoesNotContain("segundo pente", advice.Steps[0]);
        Assert.Contains("segundo pente", advice.Steps[1]);
        Assert.Contains("canal único", advice.Steps[1]);
    }

    // (f) XMP/EXPO desligado é o passo zero, de custo zero, antes da CPU.
    [Fact]
    public void Cpu_ComPerfilDesligado_XmpAntesDaTroca()
    {
        var advice = UpgradeAdvisor.Advise(Facts(
            new List<(Limiter, double)> { (Limiter.Cpu, 65), (Limiter.Gpu, 20) },
            ramBelowProfile: true));
        Assert.Contains("XMP/EXPO", advice.Steps[0]);
        Assert.Contains("não custa nada", advice.Steps[0]);
        Assert.Contains("65 %", advice.Steps[0]);
        Assert.Contains("a troca é da CPU", advice.Steps[1]);
        Assert.Contains("Confira antes de comprar", advice.Steps[2]);
    }

    // (f) Canal único lido vem antes da troca da CPU.
    [Fact]
    public void Cpu_ComCanalUnico_RamAntesDaCpu()
    {
        var advice = UpgradeAdvisor.Advise(Facts(
            new List<(Limiter, double)> { (Limiter.Cpu, 60), (Limiter.Gpu, 20) },
            ramSingleChannel: true, ramBelowProfile: false));
        Assert.Contains("segundo pente", advice.Steps[0]);
        Assert.DoesNotContain("XMP/EXPO", AllText(advice));
        Assert.Contains("a troca é da CPU", advice.Steps[1]);
    }

    // (f) Com os dois problemas de RAM lidos, a ordem é: XMP, segundo
    // pente, CPU e só então o "confira antes de comprar".
    [Fact]
    public void Cpu_ComXmpECanalUnico_OrdemCompleta()
    {
        var advice = UpgradeAdvisor.Advise(Facts(
            new List<(Limiter, double)> { (Limiter.Cpu, 60), (Limiter.Gpu, 20) },
            ramSingleChannel: true, ramBelowProfile: true));
        Assert.Equal(4, advice.Steps.Count);
        Assert.Contains("XMP/EXPO", advice.Steps[0]);
        Assert.Contains("segundo pente", advice.Steps[1]);
        Assert.Contains("a troca é da CPU", advice.Steps[2]);
        Assert.Contains("Confira antes de comprar", advice.Steps[3]);
        Assert.Contains("soquete", advice.Steps[3]);
        Assert.Contains("fonte", advice.Steps[3]);
        Assert.Contains("não leu esses dados", advice.Steps[3]);
    }

    // (f)/(i) CPU pura, sem leitura de RAM: troca + confira, e nenhuma
    // afirmação sobre canal ou perfil que o app não leu. Uma
    // implementação ingênua que presumisse canal único falharia aqui.
    [Fact]
    public void Cpu_SemLeituraDeRam_NaoAfirmaNadaSobreRam()
    {
        var advice = UpgradeAdvisor.Advise(Facts(
            new List<(Limiter, double)> { (Limiter.Cpu, 60), (Limiter.Gpu, 20) }));
        Assert.Contains("60 %", advice.Steps[0]);
        Assert.Contains("a troca é da CPU", advice.Steps[0]);
        Assert.Contains("Confira antes de comprar", advice.Steps[1]);
        Assert.DoesNotContain("XMP/EXPO", AllText(advice));
        Assert.DoesNotContain("segundo pente", AllText(advice));
        Assert.DoesNotContain("canal único", AllText(advice));
    }

    // (g) RAM no limite com canal único lido: segundo pente igual.
    [Fact]
    public void Ram_ComCanalUnico_SegundoPenteIgual()
    {
        var advice = UpgradeAdvisor.Advise(Facts(
            new List<(Limiter, double)> { (Limiter.Ram, 55), (Limiter.Gpu, 20) },
            ramSingleChannel: true));
        Assert.Equal("Comece pela memória RAM", advice.Title);
        Assert.Contains("55 %", advice.Steps[0]);
        Assert.Contains("segundo pente de RAM igual", advice.Steps[0]);
        Assert.Contains("dual channel", advice.Steps[0]);
        Assert.Contains("não resolve um limite da placa de vídeo", advice.Steps[0]);
    }

    // (g)/(i) RAM no limite sem canal único: o passo é capacidade, sem
    // inventar que falta um pente.
    [Fact]
    public void Ram_SemCanalUnico_MaisCapacidade()
    {
        var advice = UpgradeAdvisor.Advise(Facts(
            new List<(Limiter, double)> { (Limiter.Ram, 55), (Limiter.Gpu, 20) },
            ramSingleChannel: false));
        Assert.Contains("aumente a quantidade de RAM", advice.Steps[0]);
        Assert.DoesNotContain("segundo pente", AllText(advice));
        Assert.Contains("não resolve um limite da placa de vídeo", advice.Steps[0]);
    }

    // (h) Secundário com 30% ou mais entra como observação, sem troca.
    [Fact]
    public void SecundarioCom30OuMais_EntraComoObservacao()
    {
        var advice = UpgradeAdvisor.Advise(Facts(
            new List<(Limiter, double)> { (Limiter.Gpu, 50), (Limiter.Cpu, 30), (Limiter.Ram, 20) }));
        var last = advice.Steps[^1];
        Assert.StartsWith("Depois, observe:", last);
        Assert.Contains("30 %", last);
        Assert.Contains("Gargalo de CPU", last);
        Assert.Contains("não troque nada por causa dele", last);
    }

    // (h) Secundário abaixo de 30% fica fora do conselho.
    [Fact]
    public void SecundarioAbaixoDe30_NaoEntra()
    {
        var advice = UpgradeAdvisor.Advise(Facts(
            new List<(Limiter, double)> { (Limiter.Gpu, 71), (Limiter.Cpu, 29) }));
        Assert.DoesNotContain("Depois, observe", AllText(advice));
        Assert.Single(advice.Steps);
    }

    // Nenhum texto do assistente traz preço, marca/modelo ou link.
    [Fact]
    public void Textos_SemPrecoSemLinkSemAfiliado()
    {
        var cenarios = new[]
        {
            Facts(new List<(Limiter, double)> { (Limiter.Gpu, 80) }, balanceRatio: 2.0, ramSingleChannel: true),
            Facts(new List<(Limiter, double)> { (Limiter.Cpu, 80) }, ramSingleChannel: true, ramBelowProfile: true),
            Facts(new List<(Limiter, double)> { (Limiter.Vram, 80) }),
            Facts(new List<(Limiter, double)> { (Limiter.Ram, 80) }, ramSingleChannel: true),
            Facts(new List<(Limiter, double)> { (Limiter.Thermal, 80) }),
            Facts(new List<(Limiter, double)> { (Limiter.Capped, 80) }),
        };
        foreach (var facts in cenarios)
        {
            string text = AllText(UpgradeAdvisor.Advise(facts));
            Assert.DoesNotContain("R$", text);
            Assert.DoesNotContain("http", text);
            Assert.DoesNotContain("compre aqui", text);
        }
    }
}

/// <summary>Montagem do texto do assistente na apresentação do gargalo.</summary>
public sealed class UpgradePresentationTests
{
    [Fact]
    public void UpgradeText_TituloEPassosNumerados()
    {
        string text = BottleneckPresentation.UpgradeText(
            sawGame: true, diagnosticCount: 30,
            new List<(Limiter, double)> { (Limiter.Gpu, 50), (Limiter.Cpu, 30) },
            balanceRatio: 1.0, ramSingleChannel: null, ramBelowProfile: null);
        Assert.StartsWith("Comece pela placa de vídeo", text);
        Assert.Contains("\n1. A placa de vídeo foi o limite em 50 %", text);
        Assert.Contains("\n2. Depois, observe:", text);
    }

    [Fact]
    public void UpgradeText_SemSessao_PedeParaMedirJogando()
    {
        string text = BottleneckPresentation.UpgradeText(
            sawGame: false, diagnosticCount: 0,
            new List<(Limiter, double)>(), 0, null, null);
        Assert.StartsWith("Meça jogando antes de pensar em troca", text);
        Assert.Contains("\n1. Jogue durante a análise", text);
        Assert.DoesNotContain("\n2. ", text);
    }
}
