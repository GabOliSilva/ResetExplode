using System.Globalization;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Comparação antes/depois do histórico e regra de regressão das
/// recomendações: só métricas comparáveis da mesma chave, mediana das
/// anteriores, sem evento futuro e sem causa inventada.
/// </summary>
public sealed class HistoryComparisonTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 13, 12, 0, 0, TimeSpan.Zero);
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private static HistoryEvent Bench(string key, double value, int daysAgo,
        string title = "Benchmark gpu", string category = "benchmark") =>
        new(Guid.NewGuid().ToString("N"), Now.AddDays(-daysAgo), category, title, "resumo",
            "sucesso", new Dictionary<string, double> { [key] = value });

    private static HistoryEvent Event(string category, string severity, DateTimeOffset when,
        string title = "Evento") =>
        new(Guid.NewGuid().ToString("N"), when, category, title, "Resumo", severity,
            new Dictionary<string, double>());

    [Fact]
    public void Regressao_QuedaContraMedianaAnterior()
    {
        var events = new[]
        {
            Bench("score:gpu", 1000, 10),
            Bench("score:gpu", 1020, 8),
            Bench("score:gpu", 980, 6),
            Bench("score:gpu", 900, 0),
        };
        MetricComparison? r = HistoryComparison.WorstRegression(events, Now);
        Assert.NotNull(r);
        Assert.Equal("score:gpu", r!.Key);
        Assert.Equal(900, r.Current);
        Assert.Equal(1000, r.MedianPrevious);
        Assert.Equal(3, r.PreviousSamples);
        Assert.Equal(-10, r.DeltaPercent, precision: 6);
    }

    [Fact]
    public void Regressao_DiscoSoComparaMesmaUnidade()
    {
        // SSD C: rápido e HDD D: lento não são a mesma medição.
        Assert.Null(HistoryComparison.WorstRegression(new[]
        {
            Bench("score:disk:c", 1000, 6, "Benchmark disk"),
            Bench("score:disk:c", 1000, 4, "Benchmark disk"),
            Bench("score:disk:d", 500, 0, "Benchmark disk"),
        }, Now));
        // A mesma unidade caindo contra a própria mediana alerta.
        MetricComparison? r = HistoryComparison.WorstRegression(new[]
        {
            Bench("score:disk:c", 1000, 6, "Benchmark disk"),
            Bench("score:disk:c", 1000, 4, "Benchmark disk"),
            Bench("score:disk:c", 800, 0, "Benchmark disk"),
        }, Now);
        Assert.NotNull(r);
        Assert.Equal("score:disk:c", r!.Key);
    }

    [Fact]
    public void SemRegressao_QuedaPequenaPoucasAmostrasOuMelhora()
    {
        // Queda de 3% fica dentro da variação esperada.
        Assert.Null(HistoryComparison.WorstRegression(new[]
        {
            Bench("score:gpu", 1000, 6), Bench("score:gpu", 1000, 4), Bench("score:gpu", 970, 0),
        }, Now));
        // Só uma anterior: sem mediana confiável, não alerta.
        Assert.Null(HistoryComparison.WorstRegression(new[]
        {
            Bench("score:gpu", 1000, 4), Bench("score:gpu", 800, 0),
        }, Now));
        // Melhora não é regressão.
        Assert.Null(HistoryComparison.WorstRegression(new[]
        {
            Bench("multi", 1000, 6), Bench("multi", 1000, 4), Bench("multi", 1200, 0),
        }, Now));
    }

    [Fact]
    public void ChavesDiferentes_NuncaSeMisturam()
    {
        // Ray tracing em preset/resolução diferentes não é comparável, e
        // métrica que não é desempenho fica fora.
        var events = new[]
        {
            Bench("score:rt:alta:1080", 1000, 6),
            Bench("score:rt:alta:1080", 1000, 4),
            Bench("score:rt:ultra:2160", 500, 0),
            Bench("restaurados", 10, 6, category: "otimizacao"),
            Bench("restaurados", 10, 4, category: "otimizacao"),
            Bench("restaurados", 1, 0, category: "otimizacao"),
            Bench("score", 1000, 6),
            Bench("score", 1000, 4),
            Bench("score", 100, 0),
        };
        Assert.Null(HistoryComparison.WorstRegression(events, Now));
    }

    [Fact]
    public void MedicaoAntigaOuFutura_NaoAlerta()
    {
        // Última medição há 40 dias: regressão velha não vira recomendação.
        Assert.Null(HistoryComparison.WorstRegression(new[]
        {
            Bench("score:gpu", 1000, 50), Bench("score:gpu", 1000, 45), Bench("score:gpu", 800, 40),
        }, Now));
        // Medição no futuro (relógio errado) é ignorada.
        var future = new HistoryEvent(Guid.NewGuid().ToString("N"), Now.AddDays(2),
            "benchmark", "Benchmark gpu", "", "sucesso",
            new Dictionary<string, double> { ["score:gpu"] = 100 });
        Assert.Null(HistoryComparison.WorstRegression(new[]
        {
            Bench("score:gpu", 1000, 6), Bench("score:gpu", 1000, 4), future,
        }, Now));
    }

    [Fact]
    public void Recomendacao_RegressaoViraImportanteSemCausaInventada()
    {
        var events = new List<HistoryEvent>
        {
            Bench("score:gpu", 1000, 10),
            Bench("score:gpu", 1000, 8),
            Bench("score:gpu", 900, 0),
            Event("relatorio", "sucesso", Now),
            Event("diagnostico", "sucesso", Now),
        };
        Recommendation only = Assert.Single(RecommendationEngine.Build(events, Now, Inv));
        Assert.Equal(80, only.Priority);
        Assert.Equal("IMPORTANTE", only.PriorityLabel);
        Assert.Equal("PageBench", only.PageTag);
        Assert.Contains("-10%", only.Detail);
        Assert.Contains("rode o mesmo benchmark de novo", only.Detail);
    }

    [Fact]
    public void EventoFuturo_NaoEhRecenteNemCobreLacuna()
    {
        var events = new[]
        {
            Event("sistema", "erro", Now.AddDays(3), "Erro do futuro"),
            Event("benchmark", "sucesso", Now.AddDays(3)),
            Event("relatorio", "sucesso", Now),
            Event("diagnostico", "sucesso", Now),
        };
        IReadOnlyList<Recommendation> result = RecommendationEngine.Build(events, Now, Inv);
        Assert.DoesNotContain(result, r => r.Priority == 95);
        Assert.Contains(result, r => r.Priority == 55);
    }

    [Fact]
    public void AvisoDeOutraArea_ApareceMesmoComErro()
    {
        var events = new[]
        {
            Event("benchmark", "sucesso", Now),
            Event("relatorio", "sucesso", Now),
            Event("diagnostico", "sucesso", Now),
            Event("sistema", "erro", Now, "Erro do sistema"),
            Event("otimizacao", "aviso", Now, "Ajuste não aplicado"),
        };
        IReadOnlyList<Recommendation> result = RecommendationEngine.Build(events, Now, Inv);
        Assert.Contains(result, r => r.Priority == 95);
        Assert.Contains(result, r => r.Priority == 75);
    }

    [Fact]
    public void ErrosRepetidos_ContagemApareceNoTexto()
    {
        var events = new[]
        {
            Event("benchmark", "sucesso", Now),
            Event("relatorio", "sucesso", Now),
            Event("diagnostico", "sucesso", Now),
            Event("sistema", "erro", Now.AddDays(-2), "Primeiro"),
            Event("sistema", "erro", Now.AddDays(-1), "Segundo"),
            Event("sistema", "erro", Now, "Terceiro"),
        };
        Recommendation first = RecommendationEngine.Build(events, Now, Inv)[0];
        Assert.Equal(95, first.Priority);
        Assert.Contains("3 erros nos últimos 7 dias", first.Detail);
        Assert.Contains("Terceiro", first.Detail);
    }

    [Fact]
    public void MetricasComChaveColidente_NaoLancamExcecao()
    {
        string folder = Path.Combine(Path.GetTempPath(),
            "reset-explode-tests-" + Guid.NewGuid().ToString("N"));
        try
        {
            var store = new HistoryStore(Path.Combine(folder, "history.json"));
            string prefix = new string('a', 60);
            HistoryEvent item = store.Append("benchmark", "Colisão", "", "sucesso",
                new Dictionary<string, double>
                {
                    [prefix + "-um"] = 1,
                    [prefix + "-dois"] = 2,
                    [" SCORE:GPU "] = 900,
                    ["score:gpu"] = 800,
                }, Now);
            Assert.Equal(2, item.Metrics.Count);
            Assert.Equal(1, item.Metrics[prefix]);
            Assert.Equal(900, item.Metrics["score:gpu"]);
        }
        finally
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void Regressao_AnteriorMuitoAntigaNaoEhBase()
    {
        Assert.Null(HistoryComparison.WorstRegression(new[]
        {
            Bench("score:gpu", 1000, 400), Bench("score:gpu", 1000, 390),
            Bench("score:gpu", 800, 0),
        }, Now));
    }

    [Fact]
    public void Median_SemOverflowNemNaN()
    {
        Assert.Equal(1e308, HistoryComparison.Median(new[] { 1e308, 1e308 }));
        Assert.Equal(20, HistoryComparison.Median(new[] { 10.0, double.NaN, 30.0 }));
        Assert.Equal(0, HistoryComparison.Median(null));
    }

    [Fact]
    public void Truncate_NaoCortaEmojiAoMeio()
    {
        string text = new string('a', 119) + "\U0001F600" + "resto";
        string cut = HistoryStore.Truncate(text, 120);
        Assert.Equal(119, cut.Length);
        Assert.False(char.IsHighSurrogate(cut[^1]));
    }

    [Fact]
    public void CompareAll_RedeDiscoEJogoComDirecao()
    {
        var events = new[]
        {
            Bench("rede:pingInternetMs", 40, 6, "Diagnóstico de rede", "diagnostico"),
            Bench("rede:pingInternetMs", 20, 0, "Diagnóstico de rede", "diagnostico"),
            Bench("disco:c:seqLeituraMBs", 3000, 6, "Benchmark disk"),
            Bench("disco:c:seqLeituraMBs", 3300, 0, "Benchmark disk"),
            Bench("jogo:fpsMedio", 60, 6, "Sessão de jogo", "jogo"),
            Bench("jogo:fpsMedio", 66, 0, "Sessão de jogo", "jogo"),
            Bench("jogo:usoGpuMedioPct", 90, 6, "Sessão de jogo", "jogo"),
            Bench("jogo:usoGpuMedioPct", 99, 0, "Sessão de jogo", "jogo"),
        };
        var all = HistoryComparison.CompareAll(events, Now);
        Assert.Equal(3, all.Count);
        MetricComparison ping = all.Single(c => c.Key == "rede:pingInternetMs");
        Assert.True(ping.LowerIsBetter);
        Assert.Equal(-50, ping.DeltaPercent, precision: 6);
        Assert.False(all.Single(c => c.Key.StartsWith("disco:", StringComparison.Ordinal)).LowerIsBetter);
        var rows = HistoryPresentation.ComparisonRows(all, Inv);
        Assert.Contains(rows, r => r.Direction.Contains("Menor é melhor · melhorou"));
    }

    [Fact]
    public void LatestByKey_UmaMedicaoJaComparaSemAnterior()
    {
        var events = new[]
        {
            Bench("score:gpu", 900, 5),
            Bench("score:gpu", 1000, 0),
            Bench("rede:pingInternetMs", 20, 1, "Diagnóstico de rede", "diagnostico"),
            Bench("score:cpu", 500, 200),
        };
        var latest = HistoryComparison.LatestByKey(events, Now);
        Assert.Equal(2, latest.Count);
        MetricComparison gpu = latest.Single(c => c.Key == "score:gpu");
        Assert.Equal(1000, gpu.Current);
        Assert.Equal(0, gpu.PreviousSamples);
        Assert.True(latest.Single(c => c.Key == "rede:pingInternetMs").LowerIsBetter);
    }

    [Fact]
    public void CompareAll_ChavesReaisDosProdutoresCasam()
    {
        // Produtor -> comparador: as chaves que NetworkHistory,
        // DiskPresentation.BenchMetrics e SessionExport gravam de verdade
        // precisam aparecer na comparação (antes nenhuma casava).
        var disco = DiskPresentation.BenchMetrics(
            new DiskBenchResult("C:", 1024, 3000, 2500, 50000, 40000, 80, 90, 200000));
        HistoryEvent ComMetricas(IReadOnlyDictionary<string, double> m, int dias) =>
            new(Guid.NewGuid().ToString("N"), Now.AddDays(-dias), "benchmark",
                "Medição", "resumo", "sucesso", new Dictionary<string, double>(m));
        var events = new[]
        {
            ComMetricas(disco, 6), ComMetricas(disco, 0),
            Bench("rede:dnsMs", 30, 6, "Diagnóstico de rede", "diagnostico"),
            Bench("rede:dnsMs", 15, 0, "Diagnóstico de rede", "diagnostico"),
            Bench("jogo:tempMaxGpuC", 80, 6, "Sessão de jogo", "jogo"),
            Bench("jogo:tempMaxGpuC", 88, 0, "Sessão de jogo", "jogo"),
        };
        var all = HistoryComparison.CompareAll(events, Now, take: 50);
        Assert.Contains(all, c => c.Key == "disco:c:seqLeituraMBs" && !c.LowerIsBetter);
        Assert.Contains(all, c => c.Key == "disco:c:latenciaLeituraUs" && c.LowerIsBetter);
        Assert.Contains(all, c => c.Key == "rede:dnsMs" && c.LowerIsBetter);
        Assert.Contains(all, c => c.Key == "jogo:tempMaxGpuC" && c.LowerIsBetter);
        Assert.DoesNotContain(all, c => c.Key.EndsWith("arquivoMb", StringComparison.Ordinal));
    }

    [Fact]
    public void ZeroLegitimo_PerdaEJitterContam_DownloadZeroNao()
    {
        // Perda caindo para 0% é a melhora que a comparação existe
        // para mostrar; antes o zero era descartado como sem leitura.
        var perda = HistoryComparison.CompareAll(new[]
        {
            Bench("rede:perdainternetpct", 10, 6, "Rede", "rede"),
            Bench("rede:perdainternetpct", 8, 4, "Rede", "rede"),
            Bench("rede:perdainternetpct", 0, 0, "Rede", "rede"),
        }, Now);
        MetricComparison row = Assert.Single(perda);
        Assert.Equal(0, row.Current);
        Assert.Equal(-100, row.DeltaPercent, precision: 6);
        // Zero também entra como amostra anterior e no lado local.
        Assert.Single(HistoryComparison.LatestByKey(new[]
        {
            Bench("rede:jitterinternetms", 0, 0, "Rede", "rede"),
        }, Now));
        // Download 0 continua sem leitura: vale a medição anterior.
        var download = HistoryComparison.LatestByKey(new[]
        {
            Bench("rede:downloadmbps", 50, 4, "Rede", "rede"),
            Bench("rede:downloadmbps", 0, 0, "Rede", "rede"),
        }, Now);
        Assert.Equal(50, Assert.Single(download).Current);
        // Piora a partir de zero (0% -> 50%) aparece na comparação,
        // sem percentual inventado: DeltaPercentOrNull é nulo e a
        // tela diz "piorou" sem "0%".
        var piora = HistoryComparison.CompareAll(new[]
        {
            Bench("rede:perdainternetpct", 0, 6, "Rede", "rede"),
            Bench("rede:perdainternetpct", 0, 4, "Rede", "rede"),
            Bench("rede:perdainternetpct", 50, 0, "Rede", "rede"),
        }, Now);
        MetricComparison pioraRow = Assert.Single(piora);
        Assert.Equal(50, pioraRow.Current);
        Assert.Null(pioraRow.DeltaPercentOrNull);
        var pioraTela = Assert.Single(HistoryPresentation.ComparisonRows(piora));
        Assert.Contains("piorou", pioraTela.Direction);
        // A5 (Onda Refação): mediana zero vira valores absolutos
        // com unidade — o texto "sem base percentual" saiu da tela.
        Assert.DoesNotContain("sem base percentual", pioraTela.Detail);
        Assert.Contains("de 0", pioraTela.Detail);
        Assert.DoesNotContain("0%", pioraTela.Detail);
        // Zero contra zero continua fora: nada mudou.
        Assert.Empty(HistoryComparison.CompareAll(new[]
        {
            Bench("rede:perdainternetpct", 0, 6, "Rede", "rede"),
            Bench("rede:perdainternetpct", 0, 0, "Rede", "rede"),
        }, Now));
        // Negativo nunca é medição, nem em perda.
        Assert.Empty(HistoryComparison.LatestByKey(new[]
        {
            Bench("rede:perdainternetpct", -1, 0, "Rede", "rede"),
        }, Now));
    }
}
