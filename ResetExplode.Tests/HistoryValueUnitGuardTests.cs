using System.Globalization;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Frente MF-HISTORICO-VALOR-UNIDADE (rodízio de 2026-12-22, análise
/// profunda dos prints, 23:57, observação c2): no Histórico, a
/// recomendação quebrava feio como "279,8" / "Mbps." — valor e unidade
/// em linhas separadas. Causa provada por leitura: os textos exibidos
/// na página (resumo do diagnóstico de rede em NetworkHistory.Build,
/// linha de métricas e detalhe do Antes/Depois em HistoryPresentation)
/// juntavam valor e unidade com espaço comum, que é ponto de quebra
/// do TextWrapping do WPF. Correção: o espaço entre valor e unidade
/// vira inquebrável (U+00A0) nos três textos — valor e unidade passam
/// a ser uma palavra só para a quebra de linha, sem mudar número,
/// unidade nem pontuação visível.
/// </summary>
public sealed class HistoryValueUnitGuardTests
{
    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");
    private const string Nbsp = "\u00A0";

    [Fact]
    public void Rede_Resumo_ValorEUnidadeInseparaveis()
    {
        var history = NetworkHistory.Build(
            Array.Empty<NetworkTest.PingStat>(), dnsMs: null,
            downloadMbps: 279.8, uploadMbps: 141.2,
            loadedMs: null, label: "ESTÁVEL", PtBr);
        Assert.Contains($"Download 279,8{Nbsp}Mbps.", history.Summary);
        Assert.Contains($"Upload 141,2{Nbsp}Mbps.", history.Summary);
        Assert.DoesNotContain("279,8 Mbps", history.Summary);
        Assert.DoesNotContain("141,2 Mbps", history.Summary);
    }

    [Fact]
    public void Rede_Resumo_PingInseparavelDoMs()
    {
        var pings = new[]
        {
            new NetworkTest.PingStat("Roteador", "g", 30, 0, 1, 1, 1, 0),
            new NetworkTest.PingStat("Internet", "i", 30, 0, 25, 25, 25, 1),
        };
        var history = NetworkHistory.Build(
            pings, dnsMs: null, downloadMbps: null, uploadMbps: null,
            loadedMs: null, label: "ESTÁVEL", PtBr);
        Assert.Contains($"Ping internet 25{Nbsp}ms.", history.Summary);
        Assert.DoesNotContain("25 ms.", history.Summary);
    }

    [Fact]
    public void Metricas_ValorEUnidadeInseparaveis()
    {
        string text = HistoryPresentation.MetricsText(
            new Dictionary<string, double> { ["rede:downloadMbps"] = 279 },
            PtBr);
        Assert.Contains($"279{Nbsp}Mbps", text);
        Assert.DoesNotContain("279 Mbps", text);
    }

    [Fact]
    public void AntesDepois_ValorEUnidadeInseparaveis()
    {
        var when = new DateTimeOffset(2026, 12, 22, 12, 0, 0, TimeSpan.Zero);
        var rows = HistoryPresentation.ComparisonRows(new[]
        {
            new MetricComparison("rede:downloadMbps", "Diagnóstico de rede",
                279.8, 250.0, 250.0, 3, when,
                HistoryComparison.LowerIsBetter("rede:downloadMbps"), when),
        }, PtBr);
        var row = Assert.Single(rows);
        Assert.Contains($"279,8{Nbsp}Mbps", row.Detail);
        Assert.Contains($"250,0{Nbsp}Mbps", row.Detail);
        Assert.DoesNotContain(" Mbps", row.Detail);
    }
}
