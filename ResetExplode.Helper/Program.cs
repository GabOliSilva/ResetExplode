using System.Security.Principal;

namespace ResetExplode.Helper;

/// <summary>
/// Helper (Etapa 4 / S4.6). Modos:
///   ResetExplode.Helper Ping
///   ResetExplode.Helper serve &lt;pipe&gt; &lt;chaveHex&gt;   (uma conexão, loga elevação/PID/identidade)
///   ResetExplode.Helper client &lt;pipe&gt; &lt;chaveHex&gt; &lt;payload&gt;
/// Nenhuma operação privilegiada está ligada; serve/client existem para o
/// gate cross-elevation no PC do usuário.
/// </summary>
internal static class Program
{
    private static async Task<int> Main(string[] args)
    {
        if (args.Length is 3 or 4 && args[0] is "serve" or "serve-session")
            return await ServeAsync(args[1], args[2], args.Length == 4 ? args[3] : null, args[0] == "serve-session").ConfigureAwait(false);
        if (args.Length == 4 && args[0] == "client")
            return await ClientAsync(args[1], args[2], args[3]).ConfigureAwait(false);
        if (args.Length != 1)
        {
            Console.Error.WriteLine("Uso: ResetExplode.Helper <operacao[:argumento]> | serve <pipe> <chaveHex> | client <pipe> <chaveHex> <payload>");
            return 2;
        }

        HelperRequest? request = HelperRequestParser.Parse(args[0]);
        if (request == null)
        {
            Console.Error.WriteLine("Operação rejeitada: fora da allowlist ou argumento inválido.");
            return 3;
        }

        return request.Operation switch
        {
            HelperOperation.Ping => Ok("pong"),
            _ => NotImplementedYet(request.Operation),
        };
    }

    internal static bool IsElevated()
    {
        using WindowsIdentity identity = WindowsIdentity.GetCurrent();
        return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
    }

    private static async Task<int> ServeAsync(string pipe, string keyHex, string? logPath, bool sessao = false)
    {
        byte[] key;
        try { key = Convert.FromHexString(keyHex); }
        catch (FormatException)
        {
            Console.Error.WriteLine("Chave inválida.");
            return 2;
        }
        Log(logPath, $"serve pid={Environment.ProcessId} elevado={IsElevated()} pipe={pipe}");
        using var cts = new CancellationTokenSource(
            TimeSpan.FromSeconds(sessao ? 3600 : 30));
        try
        {
            if (sessao)
            {
                int atendidas = await HelperPipe.ServeSessionAsync(pipe, key, cts.Token)
                    .ConfigureAwait(false);
                Log(logPath, $"sessao encerrada: {atendidas} requisicoes");
                return 0;
            }
            var (reply, clientPid, identity) = await HelperPipe.ServeOnceAsync(pipe, key, cts.Token)
                .ConfigureAwait(false);
            Log(logPath, $"resposta={reply} clientePid={clientPid} " +
                $"clienteExe={identity?.ExecutablePath ?? "?"} clienteSha256={identity?.Sha256Hex ?? "?"}");
            return reply.StartsWith("erro:") ? 5 : 0;
        }
        catch (OperationCanceledException)
        {
            Log(logPath, "serve timeout: nenhum cliente conectou em 30s.");
            return 6;
        }
    }

    private static void Log(string? logPath, string line)
    {
        Console.WriteLine(line);
        if (logPath != null)
            File.AppendAllText(logPath, line + Environment.NewLine);
    }

    private static async Task<int> ClientAsync(string pipe, string keyHex, string payload)
    {
        byte[] key;
        try { key = Convert.FromHexString(keyHex); }
        catch (FormatException)
        {
            Console.Error.WriteLine("Chave inválida.");
            return 2;
        }
        Console.WriteLine($"client pid={Environment.ProcessId} elevado={IsElevated()} payload={payload}");
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        try
        {
            string reply = await HelperPipe.SendAsync(pipe, key, payload, cts.Token)
                .ConfigureAwait(false);
            Console.WriteLine($"resposta={reply}");
            return 0;
        }
        catch (Exception ex) when (ex is OperationCanceledException
            or IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"client falhou: {ex.GetType().Name}: {ex.Message}");
            return 7;
        }
    }

    private static int Ok(string message)
    {
        Console.WriteLine(message);
        return 0;
    }

    private static int NotImplementedYet(HelperOperation operation)
    {
        Console.Error.WriteLine($"Operação {operation} ainda não integrada (gate S4.6).");
        return 4;
    }
}
