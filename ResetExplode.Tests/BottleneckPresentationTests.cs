using System.Globalization;
using System.IO;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>Apresentação do gargalo e filtro de busca.</summary>
public sealed class BottleneckPresentationTests
{
    [Theory]
    [InlineData(1.0, 0.5)]
    [InlineData(0.4, 0.0)]
    [InlineData(2.5, 1.0)]
    [InlineData(0.1, 0.0)]
    [InlineData(10.0, 1.0)]
    public void BalanceFraction_EscalaLogaritmica(double ratio, double expected) =>
        Assert.Equal(expected, BottleneckPresentation.BalanceFraction(ratio)!.Value, precision: 9);

    [Theory]
    [InlineData(0.0)]
    [InlineData(-1.0)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void BalanceFraction_SemIndice_NuloNaoCentro(double ratio) =>
        Assert.Null(BottleneckPresentation.BalanceFraction(ratio));

    [Fact]
    public void Meter_LeituraAusenteEClamp()
    {
        Assert.Equal(("Carga", "—", 0.0),
                     (BottleneckPresentation.Meter("Carga", (double?)null).Label,
                      BottleneckPresentation.Meter("Carga", (double?)null).Value,
                      BottleneckPresentation.Meter("Carga", (double?)null).Fraction));
        var over = BottleneckPresentation.Meter("Carga", 150);
        Assert.Equal("100 %", over.Value); // texto acompanha a barra limitada
        Assert.Equal(1.0, over.Fraction);
        Assert.Equal("—", BottleneckPresentation.Meter("Carga", double.NaN).Value);
        Assert.Equal("50 % (pico)", BottleneckPresentation.Meter("Carga", 50, " (pico)").Value);
    }

    [Fact]
    public void DistribuicaoResumoEJogo_SemNaoFinito()
    {
        var dist = BottleneckPresentation.DistributionMeters(new[]
        {
            (Limiter.Gpu, double.NaN), (Limiter.Cpu, 150.0),
        });
        Assert.Equal("—", dist[0].Value);
        Assert.Equal("100 %", dist[1].Value);
        string summary = BottleneckPresentation.SessionSummary(
            double.NaN, double.PositiveInfinity, 150, null, -5, 80);
        Assert.DoesNotContain("NaN", summary);
        Assert.Contains("CPU média 100 %", summary);
        Assert.Contains("VRAM máx. 0 %", summary);
        Assert.Contains("GPU máx. 80 °C", summary);
        string live = BottleneckPresentation.LiveGameText(
            "jogo", double.NaN, 90, System.Globalization.CultureInfo.InvariantCulture);
        Assert.DoesNotContain("NaN", live);
    }

    [Fact]
    public void LiveMeters_OrdemETemperaturas()
    {
        var s = new LoadSample(98, 40, 85, "núcleo 3", 58, 45, 72, 65, false, 120);
        var meters = BottleneckPresentation.LiveMeters(s);
        Assert.Equal(6, meters.Length);
        Assert.Equal("98 %", meters[0].Value);
        Assert.Equal("Núcleo mais ocupado (núcleo 3)", meters[2].Label);
        Assert.Equal("72 °C / 65 °C", meters[5].Value);
        Assert.Equal(0.72, meters[5].Fraction, precision: 9);
        var empty = BottleneckPresentation.LiveMeters(
            new LoadSample(null, null, null, null, null, null, null, null, false, null));
        Assert.All(empty, m => Assert.Equal(0.0, m.Fraction));
        Assert.Equal("— / —", empty[5].Value);
    }

    [Fact]
    public void DistributionESummary()
    {
        var dist = BottleneckPresentation.DistributionMeters(
            new List<(Limiter, double)> { (Limiter.Gpu, 70), (Limiter.Cpu, 30) });
        Assert.EndsWith("— % do tempo", dist[0].Label);
        Assert.Equal("70 %", dist[0].Value);
        Assert.Equal(0.7, dist[0].Fraction, precision: 9);

        Assert.Equal("FPS médio 120 · GPU média 98 % · VRAM máx. 58 %",
                     BottleneckPresentation.SessionSummary(120, 98, null, null, 58, null));
        Assert.Equal("", BottleneckPresentation.SessionSummary(null, null, null, null, null, null));
    }

    [Fact]
    public void SearchFilter_CategoriaETexto()
    {
        Assert.False(SearchFilter.IsActive(null, ""));
        Assert.True(SearchFilter.IsActive("Temperaturas", ""));
        Assert.True(SearchFilter.IsActive(null, "gpu"));

        Assert.True(SearchFilter.SensorMatches(null, "", "Temperaturas", "GPU Core", "RTX"));
        Assert.True(SearchFilter.SensorMatches("Temperaturas", "gpu", "Temperaturas", "GPU Core", "RTX"));
        Assert.True(SearchFilter.SensorMatches(null, "rtx", "Cargas", "GPU Core", "RTX 4070"));
        Assert.False(SearchFilter.SensorMatches("Cargas", "gpu", "Temperaturas", "GPU Core", "RTX"));
        Assert.False(SearchFilter.SensorMatches(null, "cpu", "Temperaturas", "GPU Core", "RTX"));
        Assert.False(SearchFilter.TextMatches("gpu", null!, null!));
        Assert.True(SearchFilter.TextMatches("", null!));
    }

    [Fact]
    public void SearchFilter_AcentoNaoImpedeEncontrar()
    {
        // Sem acento acha com acento e vice-versa, nos dois campos.
        Assert.True(SearchFilter.TextMatches("nucleo", "Núcleo 3"));
        Assert.True(SearchFilter.TextMatches("núcleo", "Nucleo 3"));
        Assert.True(SearchFilter.TextMatches("NUCLEO", "Núcleo 3"));
        Assert.True(SearchFilter.TextMatches("placa de video", "Placa de vídeo"));
        Assert.True(SearchFilter.TextMatches("acao", "Ação"));
        Assert.True(SearchFilter.TextMatches("mín", "Mínimo"));
        Assert.True(SearchFilter.SensorMatches(null, "nucleo", "Temperaturas", "Núcleo 3", "Ryzen"));
        // Categoria em português é buscável digitando, com ou sem acento.
        Assert.True(SearchFilter.SensorMatches(null, "tensao", "Tensão", "+12V", "Placa-mãe"));
        Assert.True(SearchFilter.SensorMatches(null, "frequência", "Frequência", "Core Clock", "Ryzen"));
        Assert.False(SearchFilter.SensorMatches("Cargas", "tensao", "Tensão", "+12V", "Placa-mãe"));
        // Acento não inventa casamento: termo diferente continua fora.
        Assert.False(SearchFilter.TextMatches("nucleo", "Memória"));
        Assert.False(SearchFilter.TextMatches("video", "Áudio"));
        // Normalização pura: nulo/vazio, cedilha, til, dígitos e símbolos intactos.
        Assert.Equal("", SearchFilter.WithoutAccents(null));
        Assert.Equal("", SearchFilter.WithoutAccents(""));
        Assert.Equal("Acao coracao 123 %", SearchFilter.WithoutAccents("Ação coração 123 %"));
        Assert.Equal("GPU", SearchFilter.WithoutAccents("GPU"));
        // Busca só com sinal combinante (sem letra base) não casa tudo.
        Assert.False(SearchFilter.TextMatches("́", "Núcleo 3"));
        Assert.False(SearchFilter.TextMatches("́", null!));
    }

    [Fact]
    public void SearchFilter_EstadoVazioExplica()
    {
        Assert.Contains("xyz", SearchFilter.EmptySensorsText(null, "xyz"));
        Assert.Contains("Temperaturas", SearchFilter.EmptySensorsText("Temperaturas", ""));
        Assert.Contains("xyz", SearchFilter.EmptySensorsText("Temperaturas", "xyz"));
        Assert.Equal("Nenhum sensor encontrado.", SearchFilter.EmptySensorsText(null, ""));
        Assert.Equal("Nenhum sensor encontrado.", SearchFilter.EmptySensorsText(null, null));
    }

    [Fact]
    public void AlertaEJogoAoVivo()
    {
        var inv = CultureInfo.InvariantCulture;
        Assert.True(BottleneckPresentation.IsAlert(Limiter.Cpu));
        Assert.True(BottleneckPresentation.IsAlert(Limiter.Thermal));
        Assert.False(BottleneckPresentation.IsAlert(Limiter.Gpu));
        Assert.False(BottleneckPresentation.IsAlert(Limiter.Capped));
        Assert.Equal("jogo.exe · 120 FPS · mínimos 90",
            BottleneckPresentation.LiveGameText("jogo.exe", 120.4, 90.2, inv));
        Assert.Contains("Nenhum jogo", BottleneckPresentation.LiveGameText(null, null, null, inv));
    }

    [Fact]
    public void Sessao_StatusConclusaoETitulo()
    {
        var inv = CultureInfo.InvariantCulture;
        Assert.Equal("Coletando… 0:30 de 1:00 · 12 amostras · jogo detectado: jogo.exe",
            BottleneckPresentation.SessionStatus(
                TimeSpan.FromSeconds(30), TimeSpan.FromMinutes(1), 12, "jogo.exe", inv));
        Assert.Contains("abra o jogo agora", BottleneckPresentation.SessionStatus(
            TimeSpan.Zero, TimeSpan.FromMinutes(1), 0, null, inv));
        Assert.Contains("Coletando… 65:00 de 90:00",
            BottleneckPresentation.SessionStatus(
                TimeSpan.FromMinutes(65), TimeSpan.FromMinutes(90), 1, null, inv));
        Assert.Contains("Coletando… 0:00 de 1:00",
            BottleneckPresentation.SessionStatus(
                TimeSpan.FromMinutes(-59), TimeSpan.FromMinutes(1), 1, null, inv));
        Assert.Equal("Análise concluída às 08:05 (12 amostras).",
            BottleneckPresentation.SessionDoneText(new DateTime(2026, 12, 13, 8, 5, 0), 12, inv));
        Assert.StartsWith("Resultado: ", BottleneckPresentation.ResultTitle(Limiter.Cpu));
        // Sem jogo não há diagnóstico: nem ao vivo, nem no resultado da sessão.
        Assert.Equal("Aguardando jogo",
            BottleneckPresentation.LiveVerdict(false, true, Limiter.Capped).Title);
        Assert.Contains("desktop",
            BottleneckPresentation.LiveVerdict(false, true, Limiter.Capped).Advice);
        Assert.Equal(BottleneckRules.Title(Limiter.Cpu),
            BottleneckPresentation.LiveVerdict(true, true, Limiter.Cpu).Title);
        Assert.Contains("nenhum jogo detectado",
            BottleneckPresentation.SessionVerdict(false, 0, Limiter.Capped).Title);
        Assert.StartsWith("Resultado: ",
            BottleneckPresentation.SessionVerdict(true, 30, Limiter.Gpu).Title);
        // Jogo sem nenhum sensor não é "nada no limite".
        Assert.Equal("Sem leitura de sensores",
            BottleneckPresentation.LiveVerdict(true, false, Limiter.Capped).Title);
        // 1 amostra de jogo não conclui diagnóstico de sessão.
        Assert.Contains("insuficientes",
            BottleneckPresentation.SessionVerdict(true, 1, Limiter.Gpu).Title);
        Assert.Equal(("CPU · Ryzen 7", "GPU · RTX 4070"),
            BottleneckPresentation.BalanceNames("Ryzen 7", "RTX 4070"));
    }

    [Fact]
    public void Sessao_UmaAmostraNoSingular()
    {
        Assert.Contains("1 amostra ·",
            BottleneckPresentation.SessionStatus(
                TimeSpan.FromSeconds(1), TimeSpan.FromMinutes(1), 1, null,
                System.Globalization.CultureInfo.InvariantCulture));
        Assert.Contains("(1 amostra)",
            BottleneckPresentation.SessionDoneText(
                new DateTime(2026, 12, 16, 21, 0, 0), 1,
                System.Globalization.CultureInfo.InvariantCulture));
    }
}

public sealed class BottleneckPartialReadingTests
{
    [Fact]
    public void LiveVerdict_CappedSemCargaLida_LeituraParcial()
    {
        var v = BottleneckPresentation.LiveVerdict(
            gameDetected: true, hasSensorData: true, Limiter.Capped,
            hasLoadEvidence: false);
        Assert.Equal("Leitura parcial de sensores", v.Title);
        Assert.DoesNotContain("Nem CPU nem GPU", v.Advice);
    }

    [Fact]
    public void CartaoAoVivo_AbreAguardandoJogo()
    {
        string raiz = GuardasContencaoTests.RaizPublica();
        string xaml = File.ReadAllText(Path.Combine(raiz, "MainWindow.xaml"));
        int i = xaml.IndexOf("BnLiveTitle", StringComparison.Ordinal);
        Assert.True(i >= 0);
        Assert.Contains("Text=\"Aguardando jogo\"", xaml.Substring(i, Math.Min(120, xaml.Length - i)));
    }
}

