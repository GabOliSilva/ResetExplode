using System.Globalization;

namespace ResetExplode;

/// <summary>
/// Evento de histórico do diagnóstico de rede: só números e veredito.
/// Nunca grava IP local, gateway, servidor DNS, nome do adaptador ou MAC;
/// esses dados continuam apenas no cartão da sessão e no relatório
/// higienizado. As chaves rede:* ficam fora da regressão de benchmark,
/// porque em latência/perda menor é melhor.
/// </summary>
internal static class NetworkHistory
{
    internal sealed record Event(
        string Title,
        string Summary,
        string Severity,
        IReadOnlyDictionary<string, double> Metrics);

    internal static Event NoConnection() => new(
        "Diagnóstico de rede",
        "Sem conexão ativa com gateway; nenhuma medição foi coletada.",
        "erro",
        new Dictionary<string, double>());

    internal static Event Build(
        IReadOnlyList<NetworkTest.PingStat>? pings,
        double? dnsMs,
        double? downloadMbps,
        double? uploadMbps,
        double? loadedMs,
        string? label,
        CultureInfo? culture = null)
    {
        culture ??= CultureInfo.CurrentCulture;
        var metrics = new Dictionary<string, double>(StringComparer.Ordinal);
        void Add(string key, double? value)
        {
            if (value is { } number && double.IsFinite(number) && number >= 0)
                metrics[key] = number;
        }

        var all = (pings ?? Array.Empty<NetworkTest.PingStat>())
            .Where(p => p != null).ToList();
        if (all.Count > 0)
        {
            NetworkTest.PingStat gateway = all[0];
            if (gateway.Answered)
            {
                Add("rede:pingRoteadorMs", gateway.Avg);
                Add("rede:jitterRoteadorMs", gateway.Jitter);
            }
            Add("rede:perdaRoteadorPct", gateway.LossPct);

            var internet = all.Skip(1).ToList();
            var answered = internet.Where(p => p.Answered).ToList();
            if (answered.Count > 0)
            {
                Add("rede:pingInternetMs", answered.Average(p => p.Avg));
                Add("rede:jitterInternetMs", answered.Max(p => p.Jitter));
            }
            if (internet.Count > 0)
                Add("rede:perdaInternetPct", internet.Average(p => p.LossPct));
        }
        Add("rede:dnsMs", dnsMs);
        Add("rede:downloadMbps", downloadMbps);
        Add("rede:uploadMbps", uploadMbps);
        Add("rede:latenciaSobCargaMs", loadedMs);

        string verdict = string.IsNullOrWhiteSpace(label) ? "SEM VEREDITO" : label.Trim();
        string severity = verdict switch
        {
            "ESTÁVEL" => "sucesso",
            "ATENÇÃO" => "aviso",
            _ => "erro",
        };

        // Valor e unidade NUNCA se separam na quebra de linha da tela:
        // o espaco entre eles e inquebravel (U+00A0). Sem isso, o WPF
        // quebrava "Download 279,8" / "Mbps." em duas linhas na
        // recomendacao do Historico (rodizio de 2026-12-22, 23:57).
        var parts = new List<string> { $"Veredito: {verdict}." };
        if (metrics.TryGetValue("rede:pingInternetMs", out double ping))
            parts.Add($"Ping internet {ping.ToString("0", culture)}\u00A0ms.");
        if (metrics.TryGetValue("rede:perdaInternetPct", out double loss))
            parts.Add($"Perda {loss.ToString("0.#", culture)}%.");
        if (metrics.TryGetValue("rede:downloadMbps", out double down))
            parts.Add($"Download {down.ToString("0.#", culture)}\u00A0Mbps.");
        if (metrics.TryGetValue("rede:uploadMbps", out double up))
            parts.Add($"Upload {up.ToString("0.#", culture)}\u00A0Mbps.");
        if (parts.Count == 1)
            parts.Add("Sem medições numéricas aproveitáveis.");

        return new Event(
            "Diagnóstico de rede",
            string.Join(" ", parts),
            severity,
            metrics);
    }
}

