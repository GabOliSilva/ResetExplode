using System.Globalization;
using System.Net.NetworkInformation;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Diagnóstico de rede sem rede: estatística de ping (perda/jitter/texto),
/// tipo de adaptador e o veredito Analyze sobre medições já coletadas.
/// Cultura fixada pelos decimais nos textos.
/// </summary>
public sealed class NetworkTestTests : IDisposable
{
    private readonly CultureInfo _previous = CultureInfo.CurrentCulture;

    public NetworkTestTests() => CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

    public void Dispose() => CultureInfo.CurrentCulture = _previous;

    private static NetworkTest.PingStat Ping(double avg, double jitter = 1, int lost = 0) =>
        new("alvo", "1.1.1.1", Sent: 30, Lost: lost, Min: avg, Avg: avg, Max: avg, Jitter: jitter);

    private static NetworkTest.PingStat[] Pings(
        NetworkTest.PingStat gateway, NetworkTest.PingStat net) =>
        new[] { gateway, net, net };

    private static (DiskVerdict Verdict, string Label, string Reasons) Analyze(
        NetworkTest.PingStat[] pings, double? dnsMs = 20, double? down = 200,
        double? loadedMs = 25, string? netErr = null) =>
        NetworkTest.Analyze(pings, dnsMs, down, loadedMs, netErr);

    [Fact]
    public void Stat_SemResposta_PerdaTotal()
    {
        var stat = NetworkTest.Stat("Roteador", "192.168.0.1", new List<double>(), sent: 30);
        Assert.False(stat.Answered);
        Assert.Equal(100, stat.LossPct);
        Assert.Equal("não responde", stat.Text);
    }

    [Fact]
    public void Stat_CalculaMediaJitterEPerda()
    {
        var stat = NetworkTest.Stat("Internet", "1.1.1.1",
            new List<double> { 10, 12, 11 }, sent: 5);
        Assert.True(stat.Answered);
        Assert.Equal(2, stat.Lost);
        Assert.Equal(40, stat.LossPct);
        Assert.Equal(10, stat.Min);
        Assert.Equal(11, stat.Avg);
        Assert.Equal(12, stat.Max);
        Assert.Equal(1.5, stat.Jitter);
        Assert.Equal("média 11 ms · mín 10 · máx 12 · jitter 1.5 ms · perda 40%", stat.Text);

        var single = NetworkTest.Stat("Internet", "1.1.1.1", new List<double> { 7 }, sent: 1);
        Assert.Equal(0, single.Jitter);
        Assert.Equal(0, single.LossPct);
    }

    [Theory]
    [InlineData(NetworkInterfaceType.Wireless80211, "Wi-Fi")]
    [InlineData(NetworkInterfaceType.Ethernet, "Ethernet (cabo)")]
    [InlineData(NetworkInterfaceType.GigabitEthernet, "Ethernet (cabo)")]
    [InlineData(NetworkInterfaceType.Loopback, "Loopback")]
    [InlineData(NetworkInterfaceType.Ppp, "Discada/VPN (PPP)")]
    [InlineData(NetworkInterfaceType.Wwanpp, "Dados móveis")]
    [InlineData(NetworkInterfaceType.Wwanpp2, "Dados móveis")]
    [InlineData(NetworkInterfaceType.Tunnel, "Túnel (VPN)")]
    [InlineData(NetworkInterfaceType.AsymmetricDigitalSubscriberLine, "Outro tipo de conexão")]
    [InlineData(NetworkInterfaceType.TokenRing, "Outro tipo de conexão")]
    public void AdapterType_Nomes(NetworkInterfaceType type, string expected) =>
        Assert.Equal(expected, NetworkTest.AdapterType(type));

    [Fact]
    public void Analyze_LimiarNoValorExibido_NaoAvisaMostrandoOLimiar()
    {
        // 80,4 ms exibe "80 ms": não pode sair "Latência alta (80 ms)".
        var pings = Pings(Ping(30.4, jitter: 15.4), Ping(80.4, jitter: 20.4));
        var r = Analyze(pings, dnsMs: 150.4, down: 9.96, loadedMs: 90);
        Assert.DoesNotContain("Latência alta", r.Reasons);
        Assert.DoesNotContain("jitter está alto", r.Reasons);
        Assert.DoesNotContain("DNS demorou", r.Reasons);
        Assert.DoesNotContain("Download baixo", r.Reasons);
        Assert.DoesNotContain("rede local está instável", r.Reasons);

        var pior = Analyze(Pings(Ping(5), Ping(80.6)), dnsMs: 20, down: 9.94, loadedMs: 90);
        Assert.Contains("Latência alta até a internet (81 ms)", pior.Reasons);
        Assert.Contains("Download baixo (9.9 Mbps)", pior.Reasons);
    }

    [Fact]
    public void Analyze_RedeSaudavel_Estavel()
    {
        var result = Analyze(Pings(Ping(2), Ping(20)));
        Assert.Equal(DiskVerdict.Good, result.Verdict);
        Assert.Equal("ESTÁVEL", result.Label);
        Assert.Contains("Latência baixa", result.Reasons);
    }

    [Fact]
    public void Analyze_RoteadorSemPing_SozinhoNaoPiora()
    {
        var result = Analyze(Pings(Ping(0, lost: 30), Ping(20)));
        Assert.Equal(DiskVerdict.Good, result.Verdict);
        Assert.Contains("não responde a ping", result.Reasons);
    }

    [Fact]
    public void Analyze_SemInternet_Ruim()
    {
        var result = Analyze(Pings(Ping(2), Ping(0, lost: 30)));
        Assert.Equal(DiskVerdict.Critical, result.Verdict);
        Assert.Equal("RUIM", result.Label);
    }

    [Fact]
    public void Analyze_PerdaOuLatenciaExtrema_Ruim()
    {
        Assert.Equal(DiskVerdict.Critical,
            Analyze(Pings(Ping(2), Ping(20, lost: 3))).Verdict);        // 10% de perda
        Assert.Equal(DiskVerdict.Critical,
            Analyze(Pings(Ping(2), Ping(200))).Verdict);                // média > 150 ms
    }

    [Fact]
    public void Analyze_LatenciaAltaJitterERedeLocal_Atencao()
    {
        var latencia = Analyze(Pings(Ping(2), Ping(100)));
        Assert.Equal(DiskVerdict.Warning, latencia.Verdict);
        Assert.Contains("Latência alta", latencia.Reasons);

        var jitter = Analyze(Pings(Ping(2), Ping(20, jitter: 30)));
        Assert.Equal(DiskVerdict.Warning, jitter.Verdict);
        Assert.Contains("jitter está alto", jitter.Reasons);

        var local = Analyze(Pings(Ping(50), Ping(20)));
        Assert.Equal(DiskVerdict.Warning, local.Verdict);
        Assert.Contains("rede local está instável", local.Reasons);
    }

    [Fact]
    public void Analyze_BufferbloatDnsEDownload_Atencao()
    {
        var bufferbloat = Analyze(Pings(Ping(2), Ping(20)), loadedMs: 200);
        Assert.Equal(DiskVerdict.Warning, bufferbloat.Verdict);
        Assert.Contains("bufferbloat", bufferbloat.Reasons);

        var dns = Analyze(Pings(Ping(2), Ping(20)), dnsMs: 200);
        Assert.Equal(DiskVerdict.Warning, dns.Verdict);
        Assert.Contains("DNS demorou", dns.Reasons);

        var download = Analyze(Pings(Ping(2), Ping(20)), down: 5);
        Assert.Equal(DiskVerdict.Warning, download.Verdict);
        Assert.Contains("Download baixo", download.Reasons);

        var semMedir = Analyze(Pings(Ping(2), Ping(20)), down: null, netErr: "bloqueado");
        Assert.Equal(DiskVerdict.Warning, semMedir.Verdict);
        Assert.Contains("Não foi possível medir a velocidade", semMedir.Reasons);
    }

    [Fact]
    public void Analyze_MedicaoFaltandoNaoSaiEstavel()
    {
        var semDns = Analyze(Pings(Ping(2), Ping(20)), dnsMs: null);
        Assert.Equal(DiskVerdict.Warning, semDns.Verdict);
        Assert.Contains("DNS", semDns.Reasons);
        Assert.DoesNotContain("sem sinais de bufferbloat", semDns.Reasons);

        var semCarga = Analyze(Pings(Ping(2), Ping(20)), loadedMs: null);
        Assert.Equal(DiskVerdict.Warning, semCarga.Verdict);
        Assert.Contains("latência sob carga", semCarga.Reasons);

        var semDownload = Analyze(Pings(Ping(2), Ping(20)), down: null);
        Assert.Equal(DiskVerdict.Warning, semDownload.Verdict);
        Assert.Contains("download", semDownload.Reasons);

        var semUpload = NetworkTest.Analyze(Pings(Ping(2), Ping(20)),
            20, 200, 25, null, up: null, uploadMedido: true);
        Assert.Equal(DiskVerdict.Warning, semUpload.Verdict);
        Assert.Contains("upload", semUpload.Reasons);
    }

    [Fact]
    public void Stat_EntradaDegeneradaNaoGeraPerdaNegativaNemNaN()
    {
        var stat = NetworkTest.Stat(null, null,
            new List<double> { 10, double.NaN, -5, double.PositiveInfinity, 20 }, sent: 1);
        Assert.Equal(2, stat.Sent);
        Assert.Equal(0, stat.Lost);
        Assert.Equal(15, stat.Avg);
        Assert.Equal(0, stat.LossPct);
        var vazio = NetworkTest.Stat("x", "y", null, sent: -3);
        Assert.Equal(0, vazio.Sent);
        Assert.False(vazio.Answered);
    }

    [Fact]
    public void Analyze_SemMedicoesOuSoRoteadorNaoLancaNemDizEstavel()
    {
        var semNada = NetworkTest.Analyze(new List<NetworkTest.PingStat>(), null, null, null, null);
        Assert.Equal("RUIM", semNada.Label);
        var soRoteador = NetworkTest.Analyze(
            new List<NetworkTest.PingStat> { NetworkTest.Stat("Roteador", "gw", new List<double> { 2, 3 }, 2) },
            double.NaN, double.NaN, double.NaN, null);
        Assert.Equal("RUIM", soRoteador.Label);
        Assert.Contains("Nenhum dos servidores", soRoteador.Reasons);
    }

    [Fact]
    public void PingLoop_CancelamentoAlcançaPingEFalhaDeixaRegistro()
    {
        string raiz = GuardasContencaoTests.RaizPublica();
        string fonte = File.ReadAllText(Path.Combine(raiz, "NetworkTest.cs"));
        Assert.Contains("SendPingAsync(ip, TimeSpan.FromMilliseconds(1500)", fonte);
        Assert.Contains("null, null, ct)", fonte);
        Assert.Contains("bloqueio de ICMP", fonte);
        Assert.DoesNotContain("catch (PingException) { }", fonte);
    }

    [Fact]
    public async Task Upload_ContaBytesEmPedacosSemEsperarPostCompleto()
    {
        // Link lento: o POST de 1 MB não completa na janela; os bytes
        // já escritos precisam contar, senão o upload some/submede.
        long counted = 0;
        var payload = new byte[200_000];
        using var content = new NetworkTest.CountingContent(
            payload, n => counted += n);
        using var stream = new MemoryStream();
        await content.CopyToAsync(stream);
        Assert.Equal(payload.Length, counted);
        Assert.Equal(payload.Length, stream.Length);
        Assert.Equal(payload.Length, content.Headers.ContentLength);
        // Payload vazio não conta nada nem quebra.
        long zero = 0;
        using var empty = new NetworkTest.CountingContent(
            Array.Empty<byte>(), n => zero += n);
        await empty.CopyToAsync(new MemoryStream());
        Assert.Equal(0, zero);
    }
}

public sealed class NetworkTestSilentServerTests : IDisposable
{
    private readonly CultureInfo _previous = CultureInfo.CurrentCulture;
    public NetworkTestSilentServerTests() => CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
    public void Dispose() => CultureInfo.CurrentCulture = _previous;

    [Fact]
    public void Analyze_ServidorQueBloqueiaPing_NaoViraPerdaNemRuim()
    {
        static NetworkTest.PingStat Ping(double avg, int lost = 0) =>
            new("alvo", "1.1.1.1", Sent: 30, Lost: lost, Min: avg, Avg: avg, Max: avg, Jitter: 1);
        // Roteador e um servidor perfeitos; o outro bloqueia ICMP.
        var r = NetworkTest.Analyze(
            new[] { Ping(2), Ping(12), Ping(0, lost: 30) },
            dnsMs: 20, down: 200, loadedMs: 25, netErr: null);
        Assert.NotEqual("RUIM", r.Label);
        Assert.DoesNotContain("perda de pacotes até a internet (50", r.Reasons);
        Assert.Contains("não respondeu a ping", r.Reasons);
    }
}
