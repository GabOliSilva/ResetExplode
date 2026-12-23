using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// MF-LEVEZA-MEDIDOR-LOCAL: comportamento do medidor de autoconsumo
/// — cadencia minima, calculo de CPU com bordas, anel com teto e
/// linhas honestas do pacote de diagnostico.
/// </summary>
public sealed class SelfConsumptionTests
{
    private static readonly DateTimeOffset T0 =
        new(2026, 12, 23, 12, 0, 0, TimeSpan.FromHours(-3));

    private static SelfConsumption.Sample Amostra(
        double minutos, double? cpu = null,
        long privada = 200_000_000, long trabalho = 220_000_000) =>
        new(T0.AddMinutes(minutos), cpu, privada, trabalho);

    [Fact]
    public void Amostrar_SemAnteriorPode_ComAnteriorRespeitaIntervalo()
    {
        Assert.True(SelfConsumption.ShouldSample(null, T0));
        Assert.False(SelfConsumption.ShouldSample(
            T0, T0.AddSeconds(29)));
        Assert.True(SelfConsumption.ShouldSample(
            T0, T0.AddSeconds(30)));
        Assert.True(SelfConsumption.ShouldSample(
            T0, T0.AddMinutes(5)));
    }

    [Fact]
    public void Amostrar_RelogioRegressivoNaoAmostra()
    {
        Assert.False(SelfConsumption.ShouldSample(
            T0, T0.AddSeconds(-1)));
        Assert.False(SelfConsumption.ShouldSample(
            T0.AddMinutes(1), T0));
    }

    [Fact]
    public void Cpu_MetadeDeUmNucleoEmQuatroValeMetadeDe25()
    {
        // 5 s de CPU em 10 s de relogio, 4 nucleos: 5/(10*4)=12,5%.
        double? pct = SelfConsumption.CpuPercent(
            TimeSpan.FromSeconds(100), T0,
            TimeSpan.FromSeconds(105), T0.AddSeconds(10), 4);
        Assert.NotNull(pct);
        Assert.Equal(12.5, pct!.Value, 3);
    }

    [Fact]
    public void Cpu_JanelaInvalidaDevolveSemLeitura()
    {
        Assert.Null(SelfConsumption.CpuPercent(
            TimeSpan.FromSeconds(10), T0,
            TimeSpan.FromSeconds(11), T0, 4));
        Assert.Null(SelfConsumption.CpuPercent(
            TimeSpan.FromSeconds(10), T0.AddSeconds(10),
            TimeSpan.FromSeconds(11), T0, 4));
        Assert.Null(SelfConsumption.CpuPercent(
            TimeSpan.FromSeconds(10), T0,
            TimeSpan.FromSeconds(11), T0.AddSeconds(10), 0));
        Assert.Null(SelfConsumption.CpuPercent(
            TimeSpan.FromSeconds(10), T0,
            TimeSpan.FromSeconds(11), T0.AddSeconds(10), -2));
    }

    [Fact]
    public void Cpu_DeltaNegativoDevolveSemLeitura_ETetoEm100()
    {
        Assert.Null(SelfConsumption.CpuPercent(
            TimeSpan.FromSeconds(50), T0,
            TimeSpan.FromSeconds(40), T0.AddSeconds(10), 4));
        double? estourou = SelfConsumption.CpuPercent(
            TimeSpan.Zero, T0,
            TimeSpan.FromSeconds(100), T0.AddSeconds(10), 1);
        Assert.Equal(100.0, estourou);
    }

    [Fact]
    public void Anel_RespeitaTetoEDescartaAsMaisAntigas()
    {
        IReadOnlyList<SelfConsumption.Sample> anel =
            Array.Empty<SelfConsumption.Sample>();
        for (int i = 0; i < SelfConsumption.MaxSamples + 5; i++)
            anel = SelfConsumption.Append(anel, Amostra(i * 0.5));
        Assert.Equal(SelfConsumption.MaxSamples, anel.Count);
        Assert.Equal(T0.AddMinutes(2.5), anel[0].At);
        Assert.Equal(
            T0.AddMinutes((SelfConsumption.MaxSamples + 4) * 0.5),
            anel[^1].At);
    }

    [Fact]
    public void Anel_AmostraRegressivaERecusada()
    {
        IReadOnlyList<SelfConsumption.Sample> anel =
            new[] { Amostra(10) };
        var depois = SelfConsumption.Append(anel, Amostra(5));
        Assert.Single(depois);
        Assert.Equal(T0.AddMinutes(10), depois[0].At);
    }

    [Fact]
    public void Linhas_SemAmostraDizemQueNaoHa()
    {
        var linhas = SelfConsumption.SummaryLines(
            Array.Empty<SelfConsumption.Sample>());
        Assert.Single(linhas);
        Assert.Contains("Ainda sem amostras", linhas[0]);
    }

    [Fact]
    public void Linhas_PrimeiraAmostraSemCpuDizSemLeitura()
    {
        var linhas = SelfConsumption.SummaryLines(
            new[] { Amostra(0, cpu: null) });
        Assert.Contains("ainda sem leitura", linhas[0]);
        Assert.Contains("Memória privada: 190.7 MB", linhas[1]);
        Assert.Contains("1 amostra nesta sessão", linhas[3]);
    }

    [Fact]
    public void Linhas_ComCpuEMaiorDaSessao()
    {
        var linhas = SelfConsumption.SummaryLines(new[]
        {
            Amostra(0, cpu: 1.0, privada: 300_000_000),
            Amostra(1, cpu: 2.5, privada: 200_000_000),
            Amostra(2, cpu: 3.0, privada: 250_000_000),
        });
        Assert.Contains("CPU do programa: 3.0 %", linhas[0]);
        Assert.Contains("238.4 MB", linhas[1]);
        Assert.Contains("maior da sessão: 286.1 MB", linhas[1]);
        Assert.Contains("3 amostras em 2 min", linhas[3]);
    }

    [Fact]
    public void Pacote_ComLinhasDoMedidorMostraASecao()
    {
        string pack = DiagnosticPack.Build(
            "1.0.0", "Windows", T0, Array.Empty<string>(),
            SelfConsumption.SummaryLines(new[] { Amostra(0, 1.5) }));
        Assert.Contains("Consumo do próprio programa:", pack);
        Assert.Contains("CPU do programa: 1.5 %", pack);
    }

    [Fact]
    public void Pacote_SemLinhasDoMedidorNaoMostraASecao()
    {
        string pack = DiagnosticPack.Build(
            "1.0.0", "Windows", T0, Array.Empty<string>());
        Assert.DoesNotContain("Consumo do próprio programa:", pack);
    }
}
