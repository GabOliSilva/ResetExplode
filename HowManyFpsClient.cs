using System.IO;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ResetExplode;

/// <summary>
/// Cliente da API da HowManyFPS (POST howmanyfps.com/api → FPS médio e 1% low medidos em sessões reais).
/// Credenciais são pedidas por e-mail (info@howmanyfps.com). Como o plano tem cota de requisições,
/// as respostas ficam em cache em disco por 7 dias.
/// </summary>
public sealed class HowManyFpsClient
{
    private const string Endpoint = "https://howmanyfps.com/api";
    private static readonly TimeSpan CacheTtl = TimeSpan.FromDays(7);
    private static string CachePath => Path.Combine(AppSettings.Folder, "fps-cache.json");

    // Compartilhado: HttpClient por instância esgota sockets em uso repetido.
    // Sem redirect: a chave vai em x-api-key e o handler padrão levaria
    // esse cabeçalho para o destino de um redirect entre hosts.
    private static readonly HttpClient _http = HttpClients.Create(
        TimeSpan.FromSeconds(15), allowAutoRedirect: false);
    private readonly Dictionary<string, CacheEntry> _cache;
    private readonly object _gate = new();

    public string? ApiKey { get; set; }
    public bool Configured => !string.IsNullOrWhiteSpace(ApiKey);

    public sealed record Result(double AvgFps, double Min1Fps);
    private sealed record CacheEntry(double AvgFps, double Min1Fps, DateTime Fetched);

    private sealed class Response
    {
        [JsonPropertyName("avgFps")] public double? AvgFps { get; set; }
        [JsonPropertyName("min1Fps")] public double? Min1Fps { get; set; }
    }

    public HowManyFpsClient()
    {
        try
        {
            _cache = File.Exists(CachePath)
                ? JsonSerializer.Deserialize<Dictionary<string, CacheEntry>>(LocalFiles.ReadTextCapped(CachePath, 1_000_000)) ?? new()
                : new();
            // Entrada editada/corrompida não volta como estimativa válida.
            foreach (string key in _cache.Skip(1000).Select(kv => kv.Key).ToList())
                _cache.Remove(key);
            foreach (string key in _cache.Where(kv => kv.Value == null || !IsPlausible(kv.Value.AvgFps, kv.Value.Min1Fps))
                                         .Select(kv => kv.Key).ToList())
                _cache.Remove(key);
        }
        catch (Exception ex) { _cache = new(); AppLog.Warn("jogos", "Cache de FPS ilegível; começando vazio.", ex); }
    }

    /// <summary>Consulta (ou devolve do cache). Lança exceção com mensagem legível em caso de erro.</summary>
    public async Task<Result> GetAsync(string cpu, string gpu, string game, string resolution, string upscaling,
                                       CancellationToken ct = default)
    {
        string key = CacheKey(cpu, gpu, game, resolution, upscaling);
        lock (_gate)
        {
            if (_cache.TryGetValue(key, out var c) && IsFresh(c.Fetched, DateTime.UtcNow)
                && IsPlausible(c.AvgFps, c.Min1Fps))
                return new Result(c.AvgFps, Math.Min(c.Min1Fps, c.AvgFps));
        }
        if (!Configured) throw new InvalidOperationException("Chave da API não configurada.");

        using var req = new HttpRequestMessage(HttpMethod.Post, Endpoint)
        {
            Content = JsonContent.Create(new { cpu, gpu, game, resolution, upscaling })
        };
        // O formato exato de autenticação vem com as credenciais; enviamos os dois cabeçalhos mais comuns.
        req.Headers.TryAddWithoutValidation("Authorization", $"Bearer {ApiKey}");
        req.Headers.TryAddWithoutValidation("x-api-key", ApiKey);

        using var resp = await _http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct);
        if (!resp.IsSuccessStatusCode)
        {
            throw new HttpRequestException(ErrorMessage((int)resp.StatusCode));
        }

        string body = await HttpClients.ReadStringCappedAsync(
            resp.Content, HttpClients.ApiMaxBytes, ct, _http.Timeout);
        var data = JsonSerializer.Deserialize<Response>(body)
                   ?? throw new HttpRequestException("resposta vazia");
        if (data.AvgFps is not double avg || !IsPlausible(avg, data.Min1Fps ?? 0))
            throw new HttpRequestException("resposta com FPS inválido");
        var result = new Result(avg, Math.Clamp(data.Min1Fps ?? 0, 0, avg));

        lock (_gate)
        {
            _cache[key] = new CacheEntry(result.AvgFps, result.Min1Fps, DateTime.UtcNow);
            SaveCache();
        }
        return result;
    }

    /// <summary>Chave do cache em disco: combinação completa da consulta,
    /// normalizada (caixa/espaços não queimam cota) e sem colisão via "|".</summary>
    internal static string CacheKey(string? cpu, string? gpu, string? game, string? resolution, string? upscaling) =>
        string.Join("|", new[] { cpu, gpu, game, resolution, upscaling }.Select(NormalizePart));

    private static string NormalizePart(string? part) =>
        string.Join(' ', (part ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries))
            .Replace("\\", "\\\\", StringComparison.Ordinal).Replace("|", "\\|", StringComparison.Ordinal)
            .ToLowerInvariant();

    /// <summary>Cache válido por 7 dias (a cota da API é o recurso escasso).
    /// Data no futuro (relógio errado/arquivo editado) não é "fresco para sempre".</summary>
    internal static bool IsFresh(DateTime fetchedUtc, DateTime nowUtc)
    {
        TimeSpan age = nowUtc - fetchedUtc;
        return age >= TimeSpan.Zero && age < CacheTtl;
    }

    /// <summary>FPS plausível: finito, positivo e 1% low não acima da média.</summary>
    internal static bool IsPlausible(double avgFps, double min1Fps) =>
        double.IsFinite(avgFps) && avgFps > 0 && avgFps <= 10_000
        && double.IsFinite(min1Fps) && min1Fps >= 0 && min1Fps <= avgFps;

    /// <summary>Mensagem legível para o código HTTP de erro da API.</summary>
    internal static string ErrorMessage(int statusCode) => statusCode switch
    {
        401 or 403 => "chave recusada pela API",
        404 => "jogo ou hardware não encontrado na base",
        429 => "cota de requisições esgotada",
        >= 300 and < 400 => "redirecionamento recusado para proteger a chave da API",
        _ => $"HTTP {statusCode}",
    };

    private void SaveCache()
    {
        try
        {
            AppSettings.EnsureFolder();
            AppSettings.EnsureNotLinkFile(CachePath);
            // Escrita atômica: crash no meio não corrompe o cache inteiro.
            string temp = CachePath + ".tmp-" + Guid.NewGuid().ToString("N");
            try
            {
                File.WriteAllText(temp, JsonSerializer.Serialize(_cache));
                if (File.Exists(CachePath)) File.Replace(temp, CachePath, null);
                else File.Move(temp, CachePath);
            }
            finally
            {
                if (File.Exists(temp)) File.Delete(temp);
            }
        }
        catch (Exception ex) { AppLog.Warn("jogos", "Falha ao gravar o cache de estimativas de FPS.", ex); }
    }
}

