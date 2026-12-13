using System.IO;
using System.Net.Http;
using System.Text;

namespace ResetExplode;

/// <summary>
/// Factory única dos HttpClient compartilhados. Centraliza timeout,
/// User-Agent, revalidação de DNS (PooledConnectionLifetime) e a política
/// de redirect: quem envia credencial em cabeçalho próprio não segue
/// redirect, porque o handler padrão só remove Authorization ao trocar
/// de host e um cabeçalho como x-api-key iria junto para o destino.
/// </summary>
internal static class HttpClients
{
    internal static readonly TimeSpan PooledConnectionLifetime = TimeSpan.FromMinutes(5);
    internal const int ApiMaxBytes = 1_000_000;
    internal const int HtmlMaxBytes = 4_000_000;
    internal const int LocalMaxBytes = 64_000;

    internal static HttpClient Create(
        TimeSpan timeout,
        string? userAgent = null,
        bool allowAutoRedirect = true,
        string? accept = null) =>
        new HttpClient(CreateHandler(allowAutoRedirect)) { Timeout = timeout }
            .WithHeaders(userAgent, accept);

    internal static SocketsHttpHandler CreateHandler(bool allowAutoRedirect) => new()
    {
        AllowAutoRedirect = allowAutoRedirect,
        PooledConnectionLifetime = PooledConnectionLifetime,
        // Redirect manual continua limitado e só HTTPS é aceito pelos
        // chamadores que baixam executável/DLL (validação de URL final).
        MaxAutomaticRedirections = 10,
    };

    /// <summary>
    /// Lê corpo pequeno em streaming com teto de bytes, sem confiar no
    /// Content-Length: resposta gigante/hostil é recusada sem alocar tudo.
    /// </summary>
    internal static async Task<string> ReadStringCappedAsync(
        HttpContent content, int maxBytes, CancellationToken ct = default)
    {
        if (maxBytes <= 0) throw new ArgumentOutOfRangeException(nameof(maxBytes));
        if (content.Headers.ContentLength is long declared && declared > maxBytes)
            throw new InvalidOperationException("A resposta do serviço é grande demais.");
        await using Stream stream = await content.ReadAsStreamAsync(ct);
        using var buffer = new MemoryStream(Math.Min(maxBytes, 64 * 1024));
        var chunk = new byte[81920];
        int read;
        while ((read = await stream.ReadAsync(chunk, ct)) > 0)
        {
            if (buffer.Length + read > maxBytes)
                throw new InvalidOperationException("A resposta do serviço é grande demais.");
            buffer.Write(chunk, 0, read);
        }
        Encoding encoding = Encoding.UTF8;
        string? charset = content.Headers.ContentType?.CharSet;
        if (!string.IsNullOrWhiteSpace(charset))
        {
            try { encoding = Encoding.GetEncoding(charset.Trim('"')); }
            catch (ArgumentException) { encoding = Encoding.UTF8; }
        }
        return encoding.GetString(buffer.ToArray());
    }

    internal static async Task<string> GetStringCappedAsync(
        HttpClient client, string url, int maxBytes, CancellationToken ct = default)
    {
        using HttpResponseMessage resp = await client.GetAsync(
            url, HttpCompletionOption.ResponseHeadersRead, ct);
        resp.EnsureSuccessStatusCode();
        return await ReadStringCappedAsync(resp.Content, maxBytes, ct);
    }

    private static HttpClient WithHeaders(
        this HttpClient client, string? userAgent, string? accept)
    {
        if (!string.IsNullOrWhiteSpace(userAgent))
            client.DefaultRequestHeaders.UserAgent.ParseAdd(userAgent);
        if (!string.IsNullOrWhiteSpace(accept))
            client.DefaultRequestHeaders.Accept.ParseAdd(accept);
        return client;
    }
}
