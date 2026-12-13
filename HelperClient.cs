using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Security.Cryptography;
using System.Text;

namespace ResetExplode;

/// <summary>
/// Cliente do Helper elevado: gera pipe e chave de sessao aleatorios,
/// inicia o Helper com UAC (runas) e fala o protocolo S4.6
/// (frame length-prefix + HMAC). Sem Helper, devolve null e a UI degrada
/// com honestidade — sensor indisponivel, nunca zero.
/// </summary>
internal static class HelperClient
{
    internal static async Task<string?> RequestAsync(string payload, CancellationToken cancellation)
    {
        string helperPath = Path.Combine(AppContext.BaseDirectory, "ResetExplode.Helper.exe");
        if (!File.Exists(helperPath))
            return null;
        string pipe = "ResetExplode.S46." + Guid.NewGuid().ToString("N");
        byte[] key = RandomNumberGenerator.GetBytes(32);
        var start = new ProcessStartInfo(helperPath,
            $"serve {pipe} {Convert.ToHexString(key).ToLowerInvariant()}")
        {
            UseShellExecute = true,
            Verb = "runas",
        };
        Process? helper;
        try { helper = Process.Start(start); }
        catch (System.ComponentModel.Win32Exception)
        {
            return null; // UAC recusado: degradar, nao insistir
        }
        if (helper == null)
            return null;
        using (helper)
        using (var client = new NamedPipeClientStream(
            ".", pipe, PipeDirection.InOut, PipeOptions.Asynchronous))
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
            timeout.CancelAfter(TimeSpan.FromSeconds(20));
            try
            {
                await client.ConnectAsync(timeout.Token).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is OperationCanceledException
                or IOException or UnauthorizedAccessException)
            {
                return null; // Helper nao subiu: degradar com honestidade
            }
            using var hmac = new HMACSHA256(key);
            string mac = Convert.ToHexString(
                hmac.ComputeHash(Encoding.UTF8.GetBytes(payload))).ToLowerInvariant();
            await WriteFrameAsync(client, mac + " " + payload, cancellation).ConfigureAwait(false);
            return await ReadFrameAsync(client, cancellation).ConfigureAwait(false);
        }
    }

    private static async Task WriteFrameAsync(Stream stream, string text, CancellationToken ct)
    {
        byte[] payload = Encoding.UTF8.GetBytes(text);
        await stream.WriteAsync(BitConverter.GetBytes(payload.Length), ct).ConfigureAwait(false);
        await stream.WriteAsync(payload, ct).ConfigureAwait(false);
        await stream.FlushAsync(ct).ConfigureAwait(false);
    }

    private static async Task<string?> ReadFrameAsync(Stream stream, CancellationToken ct)
    {
        byte[] header = new byte[4];
        if (!await ReadExactAsync(stream, header, ct).ConfigureAwait(false))
            return null;
        int length = BitConverter.ToInt32(header, 0);
        if (length <= 0 || length > 4096)
            return null;
        byte[] payload = new byte[length];
        return await ReadExactAsync(stream, payload, ct).ConfigureAwait(false)
            ? Encoding.UTF8.GetString(payload)
            : null;
    }

    private static async Task<bool> ReadExactAsync(Stream stream, byte[] buffer, CancellationToken ct)
    {
        int offset = 0;
        while (offset < buffer.Length)
        {
            int read = await stream.ReadAsync(buffer.AsMemory(offset), ct).ConfigureAwait(false);
            if (read <= 0)
                return false;
            offset += read;
        }
        return true;
    }
}
