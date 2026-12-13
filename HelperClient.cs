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
            WindowStyle = ProcessWindowStyle.Hidden,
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

/// <summary>
/// Sessao longa com o Helper: um UAC, varias leituras. Encerra ao
/// desconectar; o Helper tambem encerra sozinho apos 60s sem pedidos.
/// </summary>
internal sealed class HelperSession : IDisposable
{
    private readonly Process _helper;
    private readonly NamedPipeClientStream _client;
    private readonly byte[] _key;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private int _disposed;
    private int _envenenada;

    internal bool EncerramentoConfirmado { get; private set; }

    private HelperSession(Process helper, NamedPipeClientStream client, byte[] key)
    {
        _helper = helper;
        _client = client;
        _key = key;
    }

    internal static async Task<HelperSession?> StartAsync(CancellationToken cancellation)
    {
        string helperPath = Path.Combine(AppContext.BaseDirectory, "ResetExplode.Helper.exe");
        if (!File.Exists(helperPath))
            return null;
        string pipe = "ResetExplode.S46." + Guid.NewGuid().ToString("N");
        byte[] key = RandomNumberGenerator.GetBytes(32);
        var start = new ProcessStartInfo(helperPath,
            $"serve-session {pipe} {Convert.ToHexString(key).ToLowerInvariant()}")
        {
            UseShellExecute = true,
            Verb = "runas",
            WindowStyle = ProcessWindowStyle.Hidden,
        };
        Process? helper;
        try { helper = Process.Start(start); }
        catch (System.ComponentModel.Win32Exception) { return null; }
        if (helper == null)
            return null;
        var client = new NamedPipeClientStream(
            ".", pipe, PipeDirection.InOut, PipeOptions.Asynchronous);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        timeout.CancelAfter(TimeSpan.FromSeconds(20));
        try
        {
            await client.ConnectAsync(timeout.Token).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is OperationCanceledException
            or IOException or UnauthorizedAccessException)
        {
            client.Dispose();
            TerminarHelper(helper);
            helper.Dispose();
            return null;
        }
        return new HelperSession(helper, client, key);
    }

    internal async Task<string?> RequestAsync(string payload, CancellationToken cancellation)
    {
        if (Volatile.Read(ref _disposed) != 0 || Volatile.Read(ref _envenenada) != 0)
            throw new IOException("Sessao do Helper encerrada ou invalida.");
        await _gate.WaitAsync(cancellation).ConfigureAwait(false);
        try
        {
        using var hmac = new HMACSHA256(_key);
        string mac = Convert.ToHexString(
            hmac.ComputeHash(Encoding.UTF8.GetBytes(payload))).ToLowerInvariant();
        byte[] frame = Encoding.UTF8.GetBytes(mac + " " + payload);
        await _client.WriteAsync(BitConverter.GetBytes(frame.Length), cancellation).ConfigureAwait(false);
        await _client.WriteAsync(frame, cancellation).ConfigureAwait(false);
        await _client.FlushAsync(cancellation).ConfigureAwait(false);
        byte[] header = new byte[4];
        if (!await ReadExactAsync(header, cancellation).ConfigureAwait(false))
            return null;
        int length = BitConverter.ToInt32(header, 0);
        if (length <= 0 || length > 4096)
            return null;
        byte[] reply = new byte[length];
        return await ReadExactAsync(reply, cancellation).ConfigureAwait(false)
            ? Encoding.UTF8.GetString(reply)
            : null;
        }
        catch
        {
            // Cancelamento/falha parcial pode dessincronizar frames: a sessao
            // nao pode ser reutilizada nem carimbar resposta antiga como nova.
            Interlocked.Exchange(ref _envenenada, 1);
            throw;
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<bool> ReadExactAsync(byte[] buffer, CancellationToken ct)
    {
        int offset = 0;
        while (offset < buffer.Length)
        {
            int read = await _client.ReadAsync(buffer.AsMemory(offset), ct).ConfigureAwait(false);
            if (read <= 0)
                return false;
            offset += read;
        }
        return true;
    }

    internal Task<bool> DisposeAsync() => Task.Run(() =>
    {
        Dispose();
        return EncerramentoConfirmado;
    });

    private static bool TerminarHelper(Process helper)
    {
        try
        {
            if (helper.WaitForExit(2000))
                return true;
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception
            or InvalidOperationException or NotSupportedException)
        {
            return false;
        }
        try { helper.Kill(entireProcessTree: true); }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception
            or InvalidOperationException or NotSupportedException)
        {
            // App sem elevacao pode nao encerrar o Helper elevado. O Helper
            // encerra ao desconectar ou apos 60s sem pedidos; sem confirmacao,
            // o chamador deve degradar e nao declarar encerramento.
        }
        try { return helper.WaitForExit(2000); }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception
            or InvalidOperationException or NotSupportedException)
        {
            return false;
        }
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
            return;
        _client.Dispose();
        try
        {
            EncerramentoConfirmado = TerminarHelper(_helper);
        }
        finally
        {
            _helper.Dispose();
            // _gate nao e descartado: um RequestAsync aguardando/liberando nao
            // pode mascarar o erro original com ObjectDisposedException.
        }
    }
}
