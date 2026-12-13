using System.IO.Pipes;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace ResetExplode.Helper;

/// <summary>
/// Transporte inerte S4.6: Named Pipe de uso único com DACL mínima (só o SID
/// do usuário da sessão) e frames autenticados por HMAC-SHA256 sobre o
/// payload da allowlist. Sem operação privilegiada ligada: só Ping responde.
///
/// Limitações declaradas: a rejeição de cliente remoto e a identidade do
/// processo cliente (handle retido + hash/Authenticode) entram na variante
/// cross-elevation real; aqui provamos DACL, HMAC e fail-closed na mesma
/// elevação, que é o que o CI consegue executar.
/// </summary>
internal static class HelperPipe
{
    private const int MaxFrameBytes = 4096;

    internal static string Sign(byte[] key, string payload)
    {
        using var hmac = new HMACSHA256(key);
        byte[] mac = hmac.ComputeHash(Encoding.UTF8.GetBytes(payload));
        return Convert.ToHexString(mac).ToLowerInvariant();
    }

    internal static bool Verify(byte[] key, string payload, string macHex)
    {
        byte[] expected;
        try { expected = Convert.FromHexString(Sign(key, payload)); }
        catch (FormatException) { return false; }
        byte[] given;
        try { given = Convert.FromHexString(macHex); }
        catch (FormatException) { return false; }
        return CryptographicOperations.FixedTimeEquals(expected, given);
    }

    internal static string MinimalSddl()
    {
        using WindowsIdentity identity = WindowsIdentity.GetCurrent();
        SecurityIdentifier? sid = identity.User;
        if (sid == null)
            throw new InvalidOperationException("SID do usuário indisponível; pipe não será criado.");
        // DACL só do usuário (GRGW, sem WRITE_DAC/WRITE_OWNER, sem
        // Everyone/Anonymous) + rótulo Medium explícito. Sem o rótulo, o
        // pipe criado pelo Helper elevado nasce High e o MIC barra o App
        // Medium antes da DACL. Nunca Low, nunca DACL ampla.
        return $"D:P(A;;GRGW;;;{sid.Value})S:(ML;;NW;;;ME)";
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SecurityAttributes
    {
        internal int Length;
        internal IntPtr Descriptor;
        internal int InheritHandle;
    }

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool ConvertStringSecurityDescriptorToSecurityDescriptorW(
        string sddl, uint revision, out IntPtr descriptor, IntPtr size);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafePipeHandle CreateNamedPipeW(
        string name, uint openMode, uint pipeMode, uint maxInstances,
        uint outBuffer, uint inBuffer, uint defaultTimeout,
        ref SecurityAttributes attributes);

    [DllImport("kernel32.dll")]
    private static extern IntPtr LocalFree(IntPtr memory);

    private static NamedPipeServerStream CreateServer(string pipeName)
    {
        // O PipeSecurity gerenciado descarta o rótulo de integridade ao
        // reler o SDDL (provado no CI), então a criação é nativa, com o
        // descritor completo, incluindo PIPE_REJECT_REMOTE_CLIENTS.
        if (!ConvertStringSecurityDescriptorToSecurityDescriptorW(
                MinimalSddl(), 1, out IntPtr descriptor, IntPtr.Zero))
            throw new InvalidOperationException(
                $"Descritor de segurança recusado (Win32 {Marshal.GetLastWin32Error()}).");
        try
        {
            var attributes = new SecurityAttributes
            {
                Length = Marshal.SizeOf<SecurityAttributes>(),
                Descriptor = descriptor,
                InheritHandle = 0,
            };
            const uint duplexOverlapped = 0x00000003 | 0x40000000;
            const uint byteWaitRejectRemote = 0x00000008;
            SafePipeHandle handle = CreateNamedPipeW(
                @"\\.\pipe\" + pipeName, duplexOverlapped, byteWaitRejectRemote,
                1, MaxFrameBytes, MaxFrameBytes, 0, ref attributes);
            if (handle.IsInvalid)
            {
                int error = Marshal.GetLastWin32Error();
                handle.Dispose();
                throw new InvalidOperationException($"CreateNamedPipe falhou (Win32 {error}).");
            }
            return new NamedPipeServerStream(
                PipeDirection.InOut, isAsync: true, isConnected: false, handle);
        }
        finally
        {
            LocalFree(descriptor);
        }
    }

    /// <summary>Servidor de uma conexão: lê um frame, responde um frame, fecha.</summary>
    internal static async Task<string> ServeOnceAsync(
        string pipeName, byte[] key, CancellationToken cancellation)
    {
        using NamedPipeServerStream server = CreateServer(pipeName);

        await server.WaitForConnectionAsync(cancellation).ConfigureAwait(false);

        string? frame = await ReadFrameAsync(server, cancellation).ConfigureAwait(false);
        string reply = HandleFrame(key, frame);
        byte[] bytes = Encoding.UTF8.GetBytes(reply + "\n");
        await server.WriteAsync(bytes, cancellation).ConfigureAwait(false);
        await server.FlushAsync(cancellation).ConfigureAwait(false);
        return reply;
    }

    internal static string HandleFrame(byte[] key, string? frame)
    {
        if (frame == null)
            return "erro:frame-invalido";
        int split = frame.IndexOf(' ');
        if (split <= 0)
            return "erro:frame-invalido";
        string mac = frame[..split];
        string payload = frame[(split + 1)..];
        if (!Verify(key, payload, mac))
            return "erro:hmac";
        HelperRequest? request = HelperRequestParser.Parse(payload);
        if (request == null)
            return "erro:allowlist";
        return request.Operation == HelperOperation.Ping
            ? "pong"
            : "erro:nao-integrado";
    }

    private static async Task<string?> ReadFrameAsync(
        NamedPipeServerStream server, CancellationToken cancellation)
    {
        var buffer = new byte[MaxFrameBytes];
        int read = await server.ReadAsync(buffer, cancellation).ConfigureAwait(false);
        if (read <= 0)
            return null;
        string text = Encoding.UTF8.GetString(buffer, 0, read).Trim();
        return text.Length == 0 ? null : text;
    }

    /// <summary>Cliente mínimo para o experimento/testes.</summary>
    internal static async Task<string> SendAsync(
        string pipeName, byte[] key, string payload, CancellationToken cancellation)
    {
        using var client = new NamedPipeClientStream(
            ".", pipeName, PipeDirection.InOut, PipeOptions.Asynchronous);
        await client.ConnectAsync(cancellation).ConfigureAwait(false);
        string frame = Sign(key, payload) + " " + payload + "\n";
        byte[] bytes = Encoding.UTF8.GetBytes(frame);
        await client.WriteAsync(bytes, cancellation).ConfigureAwait(false);
        await client.FlushAsync(cancellation).ConfigureAwait(false);
        var buffer = new byte[MaxFrameBytes];
        int read = await client.ReadAsync(buffer, cancellation).ConfigureAwait(false);
        return Encoding.UTF8.GetString(buffer, 0, read).Trim();
    }
}
