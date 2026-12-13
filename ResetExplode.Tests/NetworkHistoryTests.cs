using System.Globalization;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Histórico de rede: métricas numéricas comparáveis ao longo do tempo,
/// sem endereço local, gateway, DNS ou adaptador no evento gravado.
/// </summary>
public sealed class NetworkHistoryTests
{
    private static NetworkTest.PingStat Ping(
        string name, string address, double avg, double jitter = 1, int lost = 0) =>
        new(name, address, Sent: 30, Lost: lost, Min: avg, Avg: avg, Max: avg, Jitter: jitter);

    [Fact]
    public void Build_MetricasEstruturadasSemEnderecoLocal()
    {
        var pings = new[]
        {
            Ping("Roteador", "192.168.0.1", 2, jitter: 1),
            Ping("Internet · Cloudflare", "1.1.1.1", 20, jitter: 3),
            Ping("Internet · Google", "8.8.8.8", 30, jitter: 5, lost: 3),
        };

        var history = NetworkHistory.Build(
            pings, dnsMs: 25, downloadMbps: 300.5, uploadMbps: 100,
            loadedMs: 45, label: "ESTÁVEL", CultureInfo.InvariantCulture);

        Assert.Equal("Diagnóstico de rede", history.Title);
        Assert.Equal("sucesso", history.Severity);
        Assert.Equal(2, history.Metrics["rede:pingRoteadorMs"]);
        Assert.Equal(25, history.Metrics["rede:pingInternetMs"]);
        Assert.Equal(5, history.Metrics["rede:jitterInternetMs"]);
        Assert.Equal(5, history.Metrics["rede:perdaInternetPct"]);
        Assert.Equal(25, history.Metrics["rede:dnsMs"]);
        Assert.Equal(300.5, history.Metrics["rede:downloadMbps"]);
        Assert.Equal(100, history.Metrics["rede:uploadMbps"]);
        Assert.Equal(45, history.Metrics["rede:latenciaSobCargaMs"]);
        Assert.DoesNotContain("192.168", history.Summary);
        Assert.DoesNotContain("1.1.1.1", history.Summary);
        Assert.DoesNotContain("8.8.8.8", history.Summary);
        Assert.All(history.Metrics.Keys, key =>
            Assert.False(HistoryComparison.IsPerformanceKey(key), key));
    }

    [Fact]
    public void Build_SemRespostaENaNOmiteMetricasInvalidas()
    {
        var pings = new[]
        {
            Ping("Roteador", "192.168.0.1", 0, lost: 30),
            Ping("Internet", "1.1.1.1", 0, lost: 30),
        };

        var history = NetworkHistory.Build(
            pings, dnsMs: double.NaN, downloadMbps: -1, uploadMbps: null,
            loadedMs: double.PositiveInfinity, label: "RUIM",
            CultureInfo.InvariantCulture);

        Assert.Equal("erro", history.Severity);
        Assert.Equal(100, history.Metrics["rede:perdaRoteadorPct"]);
        Assert.Equal(100, history.Metrics["rede:perdaInternetPct"]);
        Assert.False(history.Metrics.ContainsKey("rede:pingInternetMs"));
        Assert.False(history.Metrics.ContainsKey("rede:dnsMs"));
        Assert.False(history.Metrics.ContainsKey("rede:downloadMbps"));
        Assert.All(history.Metrics.Values, value => Assert.True(double.IsFinite(value)));
    }

    [Theory]
    [InlineData("ESTÁVEL", "sucesso")]
    [InlineData("ATENÇÃO", "aviso")]
    [InlineData("RUIM", "erro")]
    [InlineData("SEM REDE", "erro")]
    [InlineData(null, "erro")]
    public void Build_SeveridadeSegueVeredito(string? label, string expected)
    {
        var history = NetworkHistory.Build(
            Array.Empty<NetworkTest.PingStat>(), null, null, null, null, label,
            CultureInfo.InvariantCulture);
        Assert.Equal(expected, history.Severity);
    }

    [Fact]
    public void NoConnection_EventoDeErroSemMetricas()
    {
        var history = NetworkHistory.NoConnection();
        Assert.Equal("erro", history.Severity);
        Assert.Empty(history.Metrics);
        Assert.Contains("Sem conexão", history.Summary);
    }

    [Fact]
    public void Fonte_TesteConcluidoGravaHistoricoECanceladoNao()
    {
        string root = GuardasContencaoTests.RaizPublica();
        string ui = File.ReadAllText(Path.Combine(root, "MainWindow.Net.cs"));
        Assert.Contains("History.RecordSafe(\"diagnostico\", result.History.Title", ui);
        int record = ui.IndexOf("History.RecordSafe", StringComparison.Ordinal);
        int cancel = ui.IndexOf("catch (OperationCanceledException)", StringComparison.Ordinal);
        Assert.True(record >= 0 && cancel > record,
            "o registro precisa ficar no caminho de conclusão, antes do catch de cancelamento");
    }
}
