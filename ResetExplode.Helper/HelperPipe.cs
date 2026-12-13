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

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetNamedPipeClientProcessId(
        SafePipeHandle pipe, out uint clientProcessId);

    /// <summary>
    /// Servidor de uma conexão: frame com prefixo de tamanho (4 bytes LE),
    /// leitura exata, resposta no mesmo formato. Devolve também o PID do
    /// cliente reportado pelo kernel — base da identidade do cliente
    /// (handle retido + caminho/hash entram na variante real).
    /// </summary>
    internal static async Task<(string Reply, uint ClientPid, ClientIdentity.Identity? Identity)> ServeOnceAsync(
        string pipeName, byte[] key, CancellationToken cancellation)
    {
        using NamedPipeServerStream server = CreateServer(pipeName);
        await server.WaitForConnectionAsync(cancellation).ConfigureAwait(false);
        uint clientPid = 0;
        if (server.SafePipeHandle != null)
            GetNamedPipeClientProcessId(server.SafePipeHandle, out clientPid);
        // Identidade resolvida com o cliente ainda conectado: depois da
        // resposta ele pode sair e o PID deixar de resolver.
        ClientIdentity.Identity? identity = ClientIdentity.Resolve(clientPid);
        string? frame = await ReadFrameAsync(server, cancellation).ConfigureAwait(false);
        string reply = HandleFrame(key, frame);
        await WriteFrameAsync(server, reply, cancellation).ConfigureAwait(false);
        return (reply, clientPid, identity);
    }

    internal static async Task WriteFrameAsync(
        Stream stream, string text, CancellationToken cancellation)
    {
        byte[] payload = Encoding.UTF8.GetBytes(text);
        if (payload.Length > MaxFrameBytes)
            throw new InvalidOperationException("Frame acima do limite.");
        byte[] header = BitConverter.GetBytes(payload.Length);
        await stream.WriteAsync(header, cancellation).ConfigureAwait(false);
        await stream.WriteAsync(payload, cancellation).ConfigureAwait(false);
        await stream.FlushAsync(cancellation).ConfigureAwait(false);
    }

    internal static async Task<string?> ReadFrameAsync(
        Stream stream, CancellationToken cancellation)
    {
        byte[] header = new byte[4];
        if (!await ReadExactAsync(stream, header, cancellation).ConfigureAwait(false))
            return null;
        int length = BitConverter.ToInt32(header, 0);
        if (length <= 0 || length > MaxFrameBytes)
            return null;
        byte[] payload = new byte[length];
        if (!await ReadExactAsync(stream, payload, cancellation).ConfigureAwait(false))
            return null;
        return Encoding.UTF8.GetString(payload);
    }

    private static async Task<bool> ReadExactAsync(
        Stream stream, byte[] buffer, CancellationToken cancellation)
    {
        int offset = 0;
        while (offset < buffer.Length)
        {
            int read = await stream.ReadAsync(
                buffer.AsMemory(offset), cancellation).ConfigureAwait(false);
            if (read <= 0)
                return false;
            offset += read;
        }
        return true;
    }

    /// <summary>
    /// Sessao longa: varias requisicoes na mesma conexao autenticada.
    /// Encerra quando o cliente desconecta ou fica 60s sem pedir nada
    /// (heartbeat implicito: quem monitora pede a cada poucos segundos).
    /// </summary>
    internal static async Task<int> ServeSessionAsync(
        string pipeName, byte[] key, CancellationToken cancellation)
    {
        using NamedPipeServerStream server = CreateServer(pipeName);
        await server.WaitForConnectionAsync(cancellation).ConfigureAwait(false);
        int atendidas = 0;
        while (true)
        {
            using var idle = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
            idle.CancelAfter(TimeSpan.FromSeconds(60));
            string? frame;
            try
            {
                frame = await ReadFrameAsync(server, idle.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return atendidas;
            }
            if (frame == null)
                return atendidas;
            Task<string> leitura = Task.Run(() => HandleFrame(key, frame), cancellation);
            Task concluida = await Task.WhenAny(
                leitura, Task.Delay(TimeSpan.FromSeconds(10), cancellation)).ConfigureAwait(false);
            if (concluida != leitura)
            {
                // Leitura sincrona travada nao pode manter Helper elevado orfao:
                // responde erro explicito e encerra a sessao/processo.
                await WriteFrameAsync(server, "erro:sensores:timeout", cancellation)
                    .ConfigureAwait(false);
                return atendidas;
            }
            string reply = await leitura.ConfigureAwait(false);
            await WriteFrameAsync(server, reply, cancellation).ConfigureAwait(false);
            atendidas++;
        }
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
        if (request.Operation == HelperOperation.Ping)
            return "pong";
        if (request.Operation != HelperOperation.ReadCpuSensors)
            return "erro:nao-integrado";
        try
        {
            return CpuSensors.Serialize(CpuSensors.Read());
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // Falha de leitura vira resposta explicita com o tipo do erro e nao
            // mata a sessao silenciosamente; o App limpa a leitura e degrada.
            return "erro:sensores:" + ex.GetType().Name;
        }
    }

    /// <summary>Cliente mínimo para o experimento/testes.</summary>
    internal static async Task<string> SendAsync(
        string pipeName, byte[] key, string payload, CancellationToken cancellation)
    {
        using var client = new NamedPipeClientStream(
            ".", pipeName, PipeDirection.InOut, PipeOptions.Asynchronous);
        await client.ConnectAsync(cancellation).ConfigureAwait(false);
        await WriteFrameAsync(client, Sign(key, payload) + " " + payload, cancellation)
            .ConfigureAwait(false);
        return await ReadFrameAsync(client, cancellation).ConfigureAwait(false)
            ?? "erro:sem-resposta";
    }
}
