using System.Net.Http;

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
