using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace ResetExplode;

/// <summary>
/// Diagnóstico de rede para lag: latência, jitter e perda de pacotes até o roteador e até a internet,
/// resolução de DNS, velocidade de download/upload e latência sob carga (bufferbloat).
/// Os testes de velocidade usam o servidor público speed.cloudflare.com. Não grava nada no disco.
/// </summary>
public static class NetworkTest
{
    private static readonly HttpClient Http = HttpClients.Create(TimeSpan.FromSeconds(30));

    internal sealed record PingStat(string Name, string Address, int Sent, int Lost, double Min, double Avg, double Max, double Jitter)
    {
        public double LossPct => Sent == 0 ? 0 : 100.0 * Lost / Sent;
        public bool Answered => Sent - Lost > 0;
        public string Text => !Answered ? "não responde"
            : $"média {Avg:0.#} ms · mín {Min:0.#} · máx {Max:0.#} · variação {Jitter:0.#} ms · perda {LossPct:0.#}%";
    }

    internal static PingStat Stat(string? name, string? address, List<double>? rtts, int sent)
    {
        // RTT inválido (NaN/infinito/negativo) fora; enviados nunca menos
        // que respondidos (perda negativa não existe).
        rtts = (rtts ?? new()).Where(r => double.IsFinite(r) && r >= 0).ToList();
        sent = Math.Max(Math.Max(0, sent), rtts.Count);
        name ??= "";
        address ??= "";
        if (rtts.Count == 0) return new PingStat(name, address, sent, sent, 0, 0, 0, 0);
        double jit = 0;
        for (int i = 1; i < rtts.Count; i++) jit += Math.Abs(rtts[i] - rtts[i - 1]);
        jit = rtts.Count > 1 ? jit / (rtts.Count - 1) : 0;
        return new PingStat(name, address, sent, sent - rtts.Count, rtts.Min(), rtts.Average(), rtts.Max(), jit);
    }

    private static async Task<(List<double> Rtts, int Sent)> PingLoop(IPAddress ip, int count, int intervalMs, CancellationToken ct)
    {
        var rtts = new List<double>();
        int sent = 0;
        using var p = new Ping();
        for (int i = 0; (count <= 0 || i < count) && !ct.IsCancellationRequested; i++)
        {
            var sw = Stopwatch.StartNew();
            try
            {
                // Cancelamento alcança o ping em voo; tentativa cancelada
                // não conta como enviada/perdida.
                var r = await p.SendPingAsync(ip, TimeSpan.FromMilliseconds(1500),
                                              null, null, ct);
                sent++;
                if (r.Status == IPStatus.Success) rtts.Add(Math.Max(1, r.RoundtripTime));
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { break; }
            catch (PingException ex)
            {
                sent++;
                // ICMP bloqueado não é "rede morta" sem pista: primeira
                // falha deixa registro; o resultado parcial continua.
                AppLog.WarnOnce("rede", "Ping falhou; resultado pode indicar bloqueio de ICMP.", ex);
            }
            catch (InvalidOperationException ex)
            {
                sent++;
                AppLog.WarnOnce("rede", "Ping indisponível nesta tentativa.", ex);
            }
            int wait = intervalMs - (int)sw.ElapsedMilliseconds;
            if (wait > 0) { try { await Task.Delay(wait, ct); } catch (OperationCanceledException) { break; } }
        }
        return (rtts, sent);
    }

    private static async Task<double?> Download(int seconds, CancellationToken ct)
    {
        long total = 0;
        var sw = Stopwatch.StartNew();
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(seconds * 1000);
        var tasks = Enumerable.Range(0, 4).Select(_ => Task.Run(async () =>
        {
            try
            {
                var buf = new byte[81920];
                while (!cts.IsCancellationRequested)
                {
                    using var resp = await Http.GetAsync("https://speed.cloudflare.com/__down?bytes=25000000", HttpCompletionOption.ResponseHeadersRead, cts.Token);
                    resp.EnsureSuccessStatusCode();
                    using var st = await resp.Content.ReadAsStreamAsync(cts.Token);
                    int n;
                    while ((n = await st.ReadAsync(buf, cts.Token)) > 0) Interlocked.Add(ref total, n);
                }
            }
            catch (OperationCanceledException) { }
            catch (HttpRequestException ex) { AppLog.WarnOnce("rede", "Um fluxo do teste de velocidade falhou; resultado parcial.", ex); }
        })).ToArray();
        await Task.WhenAll(tasks);
        ct.ThrowIfCancellationRequested();
        double secs = sw.Elapsed.TotalSeconds;
        return total > 0 && secs > 0 ? total * 8 / 1e6 / secs : null;
    }

    private static async Task<double?> Upload(int seconds, CancellationToken ct)
    {
        long total = 0;
        var sw = Stopwatch.StartNew();
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(seconds * 1000);
        var payload = new byte[1_000_000];
        new Random(1).NextBytes(payload);
        var tasks = Enumerable.Range(0, 3).Select(_ => Task.Run(async () =>
        {
            try
            {
                while (!cts.IsCancellationRequested)
                {
                    // Conta os bytes conforme saem, não só POST completo:
                    // em link lento nenhum envio de 1 MB terminava nos
                    // 6 s e o upload saía sem medição ou submedido.
                    using var req = new HttpRequestMessage(HttpMethod.Post, "https://speed.cloudflare.com/__up")
                    { Content = new CountingContent(payload, n => Interlocked.Add(ref total, n)) };
                    using var resp = await Http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, cts.Token);
                    resp.EnsureSuccessStatusCode();
                }
            }
            catch (OperationCanceledException) { }
            catch (HttpRequestException ex) { AppLog.WarnOnce("rede", "Um fluxo do teste de velocidade falhou; resultado parcial.", ex); }
        })).ToArray();
        await Task.WhenAll(tasks);
        ct.ThrowIfCancellationRequested();
        double secs = sw.Elapsed.TotalSeconds;
        return total > 0 && secs > 0 ? total * 8 / 1e6 / secs : null;
    }

    /// <summary>
    /// Conteúdo do upload que conta os bytes escritos em pedaços: a
    /// escrita bloqueia conforme o buffer da rede enche, então o total
    /// acompanha o que realmente saiu mesmo se o POST não completar
    /// dentro da janela (link lento). Sem isso, só POST inteiro de
    /// 1 MB contava e o upload era submedido ou sumia.
    /// </summary>
    internal sealed class CountingContent : HttpContent
    {
        private readonly byte[] _payload;
        private readonly Action<long> _onBytes;

        internal CountingContent(byte[] payload, Action<long> onBytes)
        {
            _payload = payload ?? Array.Empty<byte>();
            _onBytes = onBytes ?? (_ => { });
        }

        protected override Task SerializeToStreamAsync(
            Stream stream, TransportContext? context) =>
            SerializeToStreamAsync(stream, context, CancellationToken.None);

        protected override async Task SerializeToStreamAsync(
            Stream stream, TransportContext? context, CancellationToken ct)
        {
            const int chunk = 65536;
            for (int offset = 0; offset < _payload.Length; offset += chunk)
            {
                int count = Math.Min(chunk, _payload.Length - offset);
                await stream.WriteAsync(_payload.AsMemory(offset, count), ct);
                _onBytes(count);
            }
        }

        protected override bool TryComputeLength(out long length)
        {
            length = _payload.Length;
            return true;
        }
    }

    internal static string AdapterType(NetworkInterfaceType t) => t switch
    {
        NetworkInterfaceType.Wireless80211 => "Wi-Fi",
        NetworkInterfaceType.Ethernet or NetworkInterfaceType.GigabitEthernet or NetworkInterfaceType.FastEthernetT => "Ethernet (cabo)",
        NetworkInterfaceType.Ppp => "Discada/VPN (PPP)",
        NetworkInterfaceType.Wwanpp or NetworkInterfaceType.Wwanpp2 => "Dados móveis",
        NetworkInterfaceType.Tunnel => "Túnel (VPN)",
        NetworkInterfaceType.Loopback => "Loopback",
        // Enum cru em inglês ("Wwanpp", "AsymmetricDigitalSubscriberLine")
        // não é nome de conexão para a tela: fora da tabela, texto honesto.
        _ => "Outro tipo de conexão"
    };

    /// <summary>
    /// Veredito do diagnóstico a partir das medições: rede local instável,
    /// perda/latência/jitter até a internet, bufferbloat, DNS lento e
    /// download baixo. Roteador que não responde a ping, sozinho, não piora
    /// o veredito. Não faz rede: só interpreta os números coletados.
    /// </summary>
    internal static (DiskVerdict Verdict, string Label, string Reasons) Analyze(
        IReadOnlyList<PingStat> pings, double? dnsMs, double? down, double? loadedMs, string? netErr,
        double? up = null, bool uploadMedido = false)
    {
        // Veredito a partir das medições já coletadas (sem rede): testável isolado.
        // Entrada degenerada (sem medições, só roteador, NaN) não lança nem
        // sai como "ESTÁVEL" por comparação falsa com NaN.
        static double? Finite(double? value) =>
            value is { } v && double.IsFinite(v) && v >= 0 ? v : null;
        dnsMs = Finite(dnsMs);
        down = Finite(down);
        loadedMs = Finite(loadedMs);
        up = Finite(up);
        pings = (pings ?? Array.Empty<PingStat>()).Where(p => p != null).ToList();
        if (pings.Count == 0)
            return (DiskVerdict.Critical, "RUIM",
                "Nenhuma medição de rede foi coletada: sem acesso à internet ou ping bloqueado pela rede.");
        var gwS = pings[0];
        var net = pings.Skip(1).Where(p => p.Answered).ToList();
        double netAvg = net.Count > 0 ? net.Average(p => Finite(p.Avg) ?? 0) : 0;
        // Perda só de quem respondeu: servidor que bloqueia ping
        // (100% por não responder) não é perda de pacotes da linha —
        // mesma régua já aplicada ao roteador. Sem resposta vira
        // ressalva, não veredito RUIM inventado.
        double netLoss = net.Count > 0 ? net.Average(p => Finite(p.LossPct) ?? 0) : 0;
        int netSilent = pings.Skip(1).Count(p => !p.Answered);
        double netJit = net.Count > 0 ? net.Max(p => Finite(p.Jitter) ?? 0) : 0;
        var warn = new List<string>();
        bool bad = false;

        // Limiar sobre o valor exibido: aviso nunca mostra o próprio
        // limiar como problema (80,4 ms exibindo "80 ms" de latência alta).
        static double Shown(double v, int casas = 0) =>
            Math.Round(v, casas, MidpointRounding.AwayFromZero);
        bool lanBad = gwS.Answered && (Shown(gwS.LossPct, 1) > 2 || Shown(gwS.Avg) > 30 || Shown(gwS.Jitter) > 15);
        if (lanBad) warn.Add($"A rede local está instável (roteador: {gwS.Avg:0} ms, perda {gwS.LossPct:0.#}%, variação {gwS.Jitter:0} ms). Se for Wi-Fi, aproxime-se do roteador ou use cabo.");
        if (!gwS.Answered) warn.Add("O roteador não responde a ping (alguns modelos bloqueiam). Isso por si só não é problema.");
        if (net.Count == 0) { bad = true; warn.Add("Nenhum dos servidores da internet respondeu: sem acesso à internet ou ping bloqueado pela rede."); }
        else
        {
            if (Shown(netLoss, 1) > 5 || Shown(netAvg) > 150) bad = true;
            if (Shown(netLoss, 1) > 1) warn.Add($"Há perda de pacotes até a internet ({netLoss:0.#}%). {(lanBad ? "Provavelmente vem da rede local." : "Como o roteador está bem, o problema deve estar na linha ou no provedor.")}");
            if (Shown(netAvg) > 80) warn.Add($"Latência alta até a internet ({netAvg:0} ms).{(lanBad ? "" : " O roteador responde bem, então o atraso vem do provedor.")}");
            if (Shown(netJit) > 20) warn.Add($"O jitter está alto ({netJit:0} ms): a latência oscila, o que causa engasgos em jogos online.");
            if (netSilent > 0) warn.Add("Um servidor da internet não respondeu a ping (alguns bloqueiam). Isso por si só não é perda de pacotes; a perda acima é só dos que responderam.");
        }
        if (loadedMs != null && net.Count > 0 && loadedMs - net.Min(p => Finite(p.Avg) ?? 0) > 100)
            warn.Add($"A latência sobe para {loadedMs:0} ms quando a conexão está cheia (bufferbloat). Ative SQM/QoS no roteador ou limite a velocidade a ~90%.");
        if (dnsMs is { } dnsShown && Shown(dnsShown) > 150) warn.Add($"O DNS demorou {dnsMs:0} ms. Trocar para 1.1.1.1 ou 8.8.8.8 pode acelerar o carregamento de sites.");
        if (down is { } downShown && Shown(downShown, 1) < 10) warn.Add($"Download baixo ({down:0.#} Mbps) para jogos, streaming e atualizações.");
        if (netErr != null && down == null) warn.Add("Não foi possível medir a velocidade (speed.cloudflare.com inacessível ou bloqueado).");
        // Medição que faltou não é medição boa: sem DNS/download/carga/
        // upload medidos, o diagnóstico é incompleto e não sai ESTÁVEL
        // nem afirma ausência de bufferbloat.
        var faltando = new List<string>();
        if (dnsMs == null) faltando.Add("DNS");
        if (down == null && netErr == null) faltando.Add("download");
        if (loadedMs == null) faltando.Add("latência sob carga");
        if (uploadMedido && up == null) faltando.Add("upload");
        if (faltando.Count > 0)
            warn.Add($"Não foi possível medir: {string.Join(", ", faltando)}. O diagnóstico ficou incompleto.");

        var verdict = bad ? DiskVerdict.Critical : warn.Any(w => !w.StartsWith("O roteador não responde", StringComparison.Ordinal)) ? DiskVerdict.Warning : DiskVerdict.Good;
        string label = verdict switch { DiskVerdict.Critical => "RUIM", DiskVerdict.Warning => "ATENÇÃO", _ => "ESTÁVEL" };
        string reasons = warn.Count > 0 ? string.Join(" ", warn)
            : "Latência baixa, sem perda de pacotes e sem sinais de bufferbloat. Se o jogo ainda engasga, o problema provavelmente não é a conexão: veja o Gargalo e as temperaturas.";
        return (verdict, label, reasons);
    }

    /// <summary>Cartões da sessão + evento numérico para o histórico local.</summary>
    internal sealed record Result(List<DiskHealthCard> Cards, NetworkHistory.Event History);

    internal static async Task<Result> Run(Action<string, double> progress, CancellationToken ct)
    {
        progress("Procurando a conexão ativa…", 0.02);
        NetworkInterface? nic = null;
        try
        {
            nic = NetworkInterface.GetAllNetworkInterfaces()
                .Where(n => n.OperationalStatus == OperationalStatus.Up
                            && n.NetworkInterfaceType is not (NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel)
                            && n.GetIPProperties().GatewayAddresses.Any(g => g.Address.AddressFamily == AddressFamily.InterNetwork
                                                                              && !g.Address.Equals(IPAddress.Any)))
                .OrderByDescending(n => n.Speed).FirstOrDefault();
        }
        catch (Exception ex) { AppLog.Warn("rede", "Falha ao enumerar adaptadores de rede; o teste pode concluir sem conexão.", ex); }
        if (nic == null)
            return new Result(new() { new DiskHealthCard
            {
                Title = "Sem conexão", Meta = "Nenhum adaptador conectado com gateway", Verdict = DiskVerdict.Critical, Label = "SEM REDE",
                Reasons = "O Windows não encontrou uma conexão ativa com acesso ao roteador. Verifique o cabo, o Wi-Fi ou o adaptador.",
            } }, NetworkHistory.NoConnection());

        var props = nic.GetIPProperties();
        var gw = props.GatewayAddresses.First(g => g.Address.AddressFamily == AddressFamily.InterNetwork && !g.Address.Equals(IPAddress.Any)).Address;
        string ip = props.UnicastAddresses.FirstOrDefault(u => u.Address.AddressFamily == AddressFamily.InterNetwork)?.Address.ToString() ?? "—";
        string dns = props.DnsAddresses.FirstOrDefault(d => d.AddressFamily == AddressFamily.InterNetwork)?.ToString() ?? "—";
        string link = nic.Speed > 0 ? $"{nic.Speed / 1_000_000.0:0} Mbps" : "—";

        // 1) Latência / jitter / perda: roteador e dois DNS públicos, em paralelo (30 pacotes cada)
        progress("Medindo latência e perda de pacotes (≈ 7 s)…", 0.08);
        var targets = new (string Name, IPAddress Addr)[]
        {
            ("Roteador", gw), ("Internet · Cloudflare", IPAddress.Parse("1.1.1.1")), ("Internet · Google", IPAddress.Parse("8.8.8.8")),
        };
        var pings = await Task.WhenAll(targets.Select(async t =>
        {
            var (rtts, sent) = await PingLoop(t.Addr, 30, 200, ct);
            return Stat(t.Name, t.Addr.ToString(), rtts, sent);
        }));
        ct.ThrowIfCancellationRequested();

        // 2) DNS
        progress("Testando o DNS…", 0.30);
        double? dnsMs = null;
        try
        {
            var sw = Stopwatch.StartNew();
            await Dns.GetHostAddressesAsync("www.cloudflare.com", ct);
            dnsMs = sw.Elapsed.TotalMilliseconds;
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { AppLog.Warn("rede", "Falha na medição de resolução de DNS.", ex); }

        // 3) Download com ping em paralelo (latência sob carga)
        progress("Medindo a velocidade de download (≈ 8 s)…", 0.36);
        using var loadStop = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var loadedPing = PingLoop(IPAddress.Parse("1.1.1.1"), 0, 200, loadStop.Token);
        double? down = null; string? netErr = null;
        try { down = await Download(8, ct); }
        catch (OperationCanceledException) { loadStop.Cancel(); throw; }
        catch (Exception ex) { netErr = UserErrorText.From(ex); }
        loadStop.Cancel();
        var (lrtts, lsent) = await loadedPing;
        double? loadedMs = lrtts.Count >= 5 ? lrtts.Average() : null;

        // 4) Upload
        progress("Medindo a velocidade de upload (≈ 6 s)…", 0.66);
        double? up = null;
        try { up = await Upload(6, ct); }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { netErr ??= UserErrorText.From(ex); }

        progress("Analisando…", 0.95);

        var (verdict, label, reasons) = Analyze(pings, dnsMs, down, loadedMs, netErr, up, uploadMedido: true);

        var m = new List<KeyValuePair<string, string>>();
        foreach (var p in pings) m.Add(new($"{p.Name} ({p.Address})", p.Text));
        if (dnsMs != null) m.Add(new("Resolução de DNS", $"{dnsMs:0} ms"));
        m.Add(new("Download", down != null ? $"{down:0.#} Mbps" : "—"));
        m.Add(new("Upload", up != null ? $"{up:0.#} Mbps" : "—"));
        if (loadedMs != null) m.Add(new("Latência sob carga", $"{loadedMs:0} ms (durante o download)"));
        m.Add(new("Adaptador", $"{nic.Name} · {AdapterType(nic.NetworkInterfaceType)} · link {link}"));
        m.Add(new("IP / Gateway / DNS", $"{ip} / {gw} / {dns}"));

        progress("Concluído", 1);
        return new Result(new() { new DiskHealthCard
        {
            Title = "Diagnóstico de rede",
            Meta = $"{AdapterType(nic.NetworkInterfaceType)} · testado às {DateTime.Now:HH:mm:ss}",
            Verdict = verdict, Label = label, Reasons = reasons, Metrics = m,
        } }, NetworkHistory.Build(pings, dnsMs, down, up, loadedMs, label));
    }
}

