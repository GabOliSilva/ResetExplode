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
    internal const string TimeoutText =
        "O download demorou demais e foi interrompido pelo prazo. " +
        "Confira a conexão e tente de novo.";

    /// <summary>Prazo interno estourado nao e cancelamento da pessoa:
    /// sem esta traducao, a tela dizia "cancelado" sem ninguem cancelar.</summary>
    internal static Exception TranslateCancellation(
        Exception ex, CancellationToken ct) =>
        ex is OperationCanceledException && !ct.IsCancellationRequested
            ? new TimeoutException(TimeoutText, ex) : ex;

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
        HttpContent content, int maxBytes, TimeSpan? timeout = null,
        CancellationToken ct = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxBytes);
        if (content.Headers.ContentLength is long declared && declared > maxBytes)
            throw new InvalidOperationException("A resposta do serviço é grande demais.");
        // Com ResponseHeadersRead o Timeout do HttpClient cobre só os
        // cabeçalhos: corpo gotejando prenderia a operação sem prazo
        // (botão/flag preso). Prazo total próprio quando informado.
        using var deadline = timeout is { } limit && limit > TimeSpan.Zero
            && limit != Timeout.InfiniteTimeSpan
            ? CancellationTokenSource.CreateLinkedTokenSource(ct) : null;
        deadline?.CancelAfter(timeout!.Value);
        CancellationToken token = deadline?.Token ?? ct;
        try { return await ReadStringCoreAsync(content, maxBytes, token); }
        catch (OperationCanceledException ex)
        { throw TranslateCancellation(ex, ct); }
    }

    private static async Task<string> ReadStringCoreAsync(
        HttpContent content, int maxBytes, CancellationToken token)
    {
        await using Stream stream = await content.ReadAsStreamAsync(token);
        using var buffer = new MemoryStream(Math.Min(maxBytes, 64 * 1024));
        var chunk = new byte[81920];
        int read;
        while ((read = await stream.ReadAsync(chunk, token)) > 0)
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
        // Prazo total cabeçalhos+corpo pelo Timeout do cliente.
        using var deadline = client.Timeout != Timeout.InfiniteTimeSpan
            ? CancellationTokenSource.CreateLinkedTokenSource(ct) : null;
        deadline?.CancelAfter(client.Timeout);
        CancellationToken token = deadline?.Token ?? ct;
        try
        {
            using HttpResponseMessage resp = await client.GetAsync(
                url, HttpCompletionOption.ResponseHeadersRead, token);
            resp.EnsureSuccessStatusCode();
            return await ReadStringCappedAsync(resp.Content, maxBytes, ct: token);
        }
        catch (OperationCanceledException ex)
        { throw TranslateCancellation(ex, ct); }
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
