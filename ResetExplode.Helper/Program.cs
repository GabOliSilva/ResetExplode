namespace ResetExplode.Helper;

/// <summary>
/// Esqueleto do Helper elevado (Etapa 4 / S4.6). Nesta fase ele só valida a
/// allowlist e responde Ping; nenhuma operação privilegiada está ligada.
/// A integração real (pipe cross-elevation com DACL mínima, HMAC, identidade
/// do App) entra pelo experimento inerte S4.6, com gate próprio.
/// </summary>
internal static class Program
{
    private static int Main(string[] args)
    {
        if (args.Length != 1)
        {
            Console.Error.WriteLine("Uso: ResetExplode.Helper <operacao[:argumento]>");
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
