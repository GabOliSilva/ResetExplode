using System.Globalization;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>Apresentação do histórico: filtro, resumo, linhas e navegação.</summary>
public sealed class HistoryComparisonShownTests
{
    [Fact]
    public void ComparisonRows_DeltaExibidoDecideVeredito()
    {
        var when = new DateTimeOffset(2026, 12, 16, 12, 0, 0, TimeSpan.Zero);
        var rows = HistoryPresentation.ComparisonRows(new[]
        {
            new MetricComparison("a", "A", 100.96, 100, 100, 3, when),
            new MetricComparison("b", "B", 100.94, 100, 100, 3, when),
        }, CultureInfo.InvariantCulture);
        Assert.Contains("melhorou", rows[0].Direction);
        Assert.Contains("praticamente igual", rows[1].Direction);
    }
}

/// <summary>Guardas da refação do Histórico (Onda Refação, spec do
/// batedor-historico-energia §1.5): mapa chave->rótulo/unidade,
/// IOPS distintos (A2), fora do mapa sem linha (A7), delta saneado
/// R1/R2, mediana zero (A5). O veredito (R4/H7) segue coberto pelo
/// Fact ComparisonRows_DeltaExibidoDecideVeredito, intocado.</summary>
public sealed class HistoryRefacaoGuardTests
{
    private static readonly DateTimeOffset When =
        new(2026, 12, 16, 12, 0, 0, TimeSpan.Zero);
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private static MetricComparison Cmp(string key, double current, double median,
        int samples = 3, string title = "Evento") =>
        new(key, title, current, median, median, samples, When,
            HistoryComparison.LowerIsBetter(key), When);

    private static ComparisonRow Unica(string key, double current = 110, double median = 100, int samples = 3)
    {
        var rows = HistoryPresentation.ComparisonRows(new[] { Cmp(key, current, median, samples) }, Inv);
        return Assert.Single(rows);
    }

    // G-H1: cada chave comparável real gera linha com o rótulo EXATO
    // da tabela e a unidade da tabela no detalhe; nenhum fragmento de
    // chave crua aparece em título ou detalhe.
    [Theory]
    [InlineData("rede:pingRoteadorMs", "Ping até o roteador", "ms")]
    [InlineData("rede:jitterRoteadorMs", "Variação do ping (roteador)", "ms")]
    [InlineData("rede:perdaRoteadorPct", "Perda de pacotes (roteador)", "%")]
    [InlineData("rede:pingInternetMs", "Ping até a internet", "ms")]
    [InlineData("rede:jitterInternetMs", "Variação do ping (internet)", "ms")]
    [InlineData("rede:perdaInternetPct", "Perda de pacotes (internet)", "%")]
    [InlineData("rede:dnsMs", "Tempo de resposta do DNS", "ms")]
    [InlineData("rede:downloadMbps", "Velocidade de download", "Mbps")]
    [InlineData("rede:uploadMbps", "Velocidade de envio", "Mbps")]
    [InlineData("rede:latenciaSobCargaMs", "Latência sob carga", "ms")]
    [InlineData("disco:c:seqLeituraMBs", "Leitura sequencial do disco", "MB/s")]
    [InlineData("disco:c:seqEscritaMBs", "Escrita sequencial do disco", "MB/s")]
    [InlineData("disco:c:leitura4kQ1Iops", "Operações por segundo — leitura 4K (fila 1)", "IOPS")]
    [InlineData("disco:c:escrita4kQ1Iops", "Operações por segundo — escrita 4K (fila 1)", "IOPS")]
    [InlineData("disco:c:leitura4kQ8Iops", "Operações por segundo — leitura 4K (fila 8)", "IOPS")]
    [InlineData("disco:c:latenciaLeituraUs", "Latência de leitura do disco", "µs")]
    [InlineData("disco:c:latenciaEscritaUs", "Latência de escrita do disco", "µs")]
    [InlineData("jogo:fpsMedio", "FPS médio do jogo", "FPS")]
    [InlineData("jogo:fpsMinimo", "FPS mínimo do jogo", "FPS")]
    [InlineData("jogo:tempMaxGpuC", "Temperatura máxima da GPU no jogo", "°C")]
    [InlineData("jogo:tempMaxCpuC", "Temperatura máxima da CPU no jogo", "°C")]
    [InlineData("multi", "Benchmark de CPU — vários núcleos", "pontos")]
    [InlineData("single", "Benchmark de CPU — um núcleo", "pontos")]
    [InlineData("score:gpu:1080", "Benchmark — Cena de jogo (GPU) 1080p", "pontos")]
    [InlineData("score:gpu", "Benchmark — Cena de jogo (GPU)", "pontos")]
    [InlineData("score:rt:alta:1080", "Benchmark — Ray tracing Alta 1080p", "pontos")]
    [InlineData("score:rt:normal:720", "Benchmark — Ray tracing Normal 720p", "pontos")]
    [InlineData("score:rt:extrema:2160", "Benchmark — Ray tracing Extrema 2160p", "pontos")]
    [InlineData("score:sim", "Benchmark — Simulação de jogo", "pontos")]
    [InlineData("score:mem", "Benchmark — Memória e carregamento", "pontos")]
    [InlineData("score:oc", "Benchmark — Verificação de estabilidade", "pontos")]
    [InlineData("score:disk:c", "Benchmark de disco", "pontos")]
    [InlineData("score:disk", "Benchmark de disco", "pontos")]
    public void Mapa_RotuloEUnidadeExatos(string key, string rotulo, string unidade)
    {
        var row = Unica(key);
        Assert.Equal(rotulo, row.Title);
        Assert.Contains(unidade, row.Detail);
        // Chave crua nunca é texto de tela: nem ":" de chave nem
        // fragmentos dos identificadores, em título ou detalhe.
        Assert.DoesNotContain(":", row.Title);
        Assert.DoesNotContain("score:", row.Detail);
        Assert.DoesNotContain("roteadorMs", row.Detail, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("dnsMs", row.Detail, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("jitter", row.Detail, StringComparison.OrdinalIgnoreCase);
        // "iops" minúsculo é fragmento de chave; a unidade é "IOPS".
        Assert.DoesNotContain("iops", row.Detail, StringComparison.Ordinal);
    }

    // G-H1 (disco real): as 7 chaves que DiskPresentation.BenchMetrics
    // grava de verdade casam no mapa (arquivoMb fica fora, como no
    // comparador).
    [Fact]
    public void Mapa_ChavesReaisDoDiscoCasam()
    {
        var metricas = DiskPresentation.BenchMetrics(
            new DiskBenchResult("C:", 1024, 3000, 2500, 50000, 40000, 80, 90, 200000));
        var comparaveis = metricas.Keys
            .Where(k => HistoryComparison.IsComparableKey(k)).ToList();
        Assert.Equal(7, comparaveis.Count);
        var rows = HistoryPresentation.ComparisonRows(
            comparaveis.Select(k => Cmp(k, 110, 100)).ToList(), Inv);
        Assert.Equal(7, rows.Count);
        Assert.All(rows, r => Assert.DoesNotContain(":", r.Title));
    }

    // G-H2 [A2]: os 3 IOPS têm títulos dois a dois diferentes.
    [Fact]
    public void Iops_TitulosDistintos()
    {
        var titulos = new[]
        {
            Unica("disco:c:leitura4kQ1Iops").Title,
            Unica("disco:c:escrita4kQ1Iops").Title,
            Unica("disco:c:leitura4kQ8Iops").Title,
        };
        Assert.Equal(3, titulos.Distinct().Count());
        Assert.All(titulos, t => Assert.Contains("Operações por segundo", t));
    }

    // G-H3 [A7]: fora do mapa/sub-mapa => sem linha, mesmo com o
    // título do evento vazio; chave conhecida com título vazio usa o
    // rótulo do mapa, nunca a chave.
    [Theory]
    [InlineData("score:desconhecido")]
    [InlineData("score:rt:ultra:2160")]
    [InlineData("disco:c:escrita4kQ8Iops")]
    [InlineData("rede:chaveNovaMs")]
    public void ForaDoMapa_SemLinha(string key)
    {
        var rows = HistoryPresentation.ComparisonRows(
            new[] { Cmp(key, 110, 100, title: "") }, Inv);
        Assert.Empty(rows);
    }

    [Fact]
    public void TituloVazio_ChaveConhecidaUsaRotuloDoMapa()
    {
        var rows = HistoryPresentation.ComparisonRows(
            new[] { Cmp("rede:dnsMs", 110, 100, title: "") }, Inv);
        var row = Assert.Single(rows);
        Assert.Equal("Tempo de resposta do DNS", row.Title);
    }

    // G-H4 [R1]: 1 amostra = "valor anterior", sem "mediana" e sem
    // delta %; com 2 amostras, mediana e % voltam.
    [Fact]
    public void UmaAmostra_ValorAnteriorSemMedianaSemDelta()
    {
        var row = Unica("rede:pingRoteadorMs", 27.7, 20.0, samples: 1);
        Assert.Contains("valor anterior", row.Detail);
        Assert.DoesNotContain("mediana", row.Detail);
        Assert.DoesNotContain("%", row.Detail);
        var duas = Unica("rede:pingRoteadorMs", 27.7, 20.0, samples: 2);
        Assert.Contains("mediana anterior", duas.Detail);
        Assert.Contains("%", duas.Detail);
    }

    // G-H5 [R2]: |delta| > 999% vira valores absolutos; faixa
    // 100–999% continua em %.
    [Fact]
    public void DeltaGigante_ViraValoresAbsolutos()
    {
        var row = Unica("rede:pingRoteadorMs", 27.7, 0.1);
        Assert.DoesNotContain("%", row.Detail);
        Assert.DoesNotContain("27600", row.Detail);
        Assert.Contains("0.1", row.Detail);
        Assert.Contains("27.7", row.Detail);
        Assert.Contains("de 0.1\u00A0ms para 27.7\u00A0ms", row.Detail);
        var enorme = Unica("rede:pingRoteadorMs", 401, 1);
        Assert.DoesNotContain("%", enorme.Detail);
        var alto = Unica("rede:pingRoteadorMs", 2.5, 1);
        Assert.Contains("+150.0%", alto.Detail);
    }

    // G-H6 [A5]: mediana zero com atual > 0: a linha existe, sem % de
    // delta, sem o texto antigo, com os dois valores + unidade, e o
    // veredito sai dos valores (perda 0 -> 50 é "piorou").
    [Fact]
    public void MedianaZero_ValoresAbsolutosEVerditoDosValores()
    {
        var row = Unica("rede:perdaInternetPct", 50, 0, samples: 2);
        Assert.DoesNotContain("sem base percentual", row.Detail);
        Assert.Contains("de 0.0\u00A0% para 50.0\u00A0%", row.Detail);
        Assert.Contains("piorou", row.Direction);
    }
}

public sealed class HistoryPresentationTests
{
    private static HistoryEvent Ev(string category, string title = "t", string severity = "info") =>
        new(Guid.NewGuid().ToString("N"),
            new DateTimeOffset(2026, 12, 13, 12, 30, 0, TimeSpan.Zero),
            category, title, "resumo", severity,
            new Dictionary<string, double>());

    [Fact]
    public void Filter_SemCategoria_MostraAteOLimite()
    {
        var all = Enumerable.Range(0, 150).Select(_ => Ev("benchmark")).ToList();
        Assert.Equal(HistoryPresentation.MaxShown, HistoryPresentation.Filter(all, null).Count);
        Assert.Equal(HistoryPresentation.MaxShown, HistoryPresentation.Filter(all, "  ").Count);
    }

    [Fact]
    public void Filter_Categoria_IgnoraCaixaEEspacos()
    {
        var all = new List<HistoryEvent> { Ev("Benchmark"), Ev("jogo"), Ev("BENCHMARK") };
        var shown = HistoryPresentation.Filter(all, " benchmark ");
        Assert.Equal(2, shown.Count);
        Assert.All(shown, e => Assert.Equal("benchmark", e.Category, ignoreCase: true));
    }

    [Fact]
    public void Filter_CategoriaSemEventos_Vazio()
    {
        var all = new List<HistoryEvent> { Ev("jogo") };
        Assert.Empty(HistoryPresentation.Filter(all, "relatorio"));
        Assert.Empty(HistoryPresentation.Filter(new List<HistoryEvent>(), null));
    }

    [Fact]
    public void Summary_Textos()
    {
        Assert.StartsWith("Nenhum evento registrado ainda.",
                          HistoryPresentation.Summary(0, 0, null, null));
        Assert.Equal("12 eventos no histórico local · mostrando 12 mais recentes.",
                     HistoryPresentation.Summary(12, 12, null, null));
        Assert.Equal("12 eventos no histórico local · mostrando 3 mais recentes da categoria jogos.",
                     HistoryPresentation.Summary(12, 3, "jogo", null));
        // Slug do botao nunca aparece cru: sai o rotulo acentuado.
        Assert.StartsWith("Nenhum evento da categoria diagnósticos ainda.",
                          HistoryPresentation.Summary(12, 0, "diagnostico", null));
        Assert.StartsWith("Nenhum evento da categoria otimizações ainda.",
                          HistoryPresentation.Summary(12, 0, "otimizacao", null));
        Assert.DoesNotContain("diagnostico", HistoryPresentation.Summary(12, 0, "diagnostico", null));
        Assert.EndsWith(" aviso de leitura",
                        HistoryPresentation.Summary(1, 1, null, "aviso de leitura"));
        // Aviso vazio não deixa espaço sobrando no fim.
        Assert.Equal("1 evento no histórico local · mostrando 1 mais recente.",
                     HistoryPresentation.Summary(1, 1, null, ""));
        // Filtro sem resultado: estado vazio explica, não "mostrando 0".
        Assert.StartsWith("Nenhum evento da categoria rede ainda.",
                          HistoryPresentation.Summary(12, 0, "rede", null));
        Assert.Equal("Nenhum evento para mostrar com este filtro.",
                     HistoryPresentation.Summary(12, 0, null, null));
    }

    [Fact]
    public void Rows_HeadlineECampos()
    {
        var rows = HistoryPresentation.Rows(new List<HistoryEvent> { Ev("jogo", "Sessão", "aviso") });
        var row = Assert.Single(rows);
        Assert.Equal("Sessão", row.Title);
        Assert.Equal("resumo", row.Summary);
        Assert.EndsWith("· JOGO · AVISO", row.Headline);
        Assert.Matches(@"^\d{2}/\d{2}/\d{4} \d{2}:\d{2}$", row.When);
    }

    [Theory]
    [InlineData("PageDash", "NavDash")]
    [InlineData("PageMakerPorts", "NavMakerPorts")]
    [InlineData("Page", null)]
    [InlineData("Dash", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void NavNameFor_PadraoPage(string? page, string? expected) =>
        Assert.Equal(expected, HistoryPresentation.NavNameFor(page));
}

