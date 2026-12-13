using System.Diagnostics;
using System.Security.Cryptography;

namespace ResetExplode.Helper;

/// <summary>
/// Identidade do cliente do pipe: a partir do PID reportado pelo kernel,
/// resolve o executável e seu SHA-256. O Helper só aceita o cliente cujo
/// caminho e hash conferem com o esperado — DACL e HMAC sozinhos não
/// autenticam processo. Falha em qualquer etapa = rejeição (fail-closed).
/// </summary>
internal static class ClientIdentity
{
    internal sealed record Identity(string ExecutablePath, string Sha256Hex);

    internal static Identity? Resolve(uint pid)
    {
        if (pid == 0)
            return null;
        try
        {
            using Process process = Process.GetProcessById((int)pid);
            string? path = process.MainModule?.FileName;
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
                return null;
            using FileStream stream = File.OpenRead(path);
            string hash = Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
            return new Identity(path, hash);
        }
        catch (Exception ex) when (ex is ArgumentException
            or InvalidOperationException
            or System.ComponentModel.Win32Exception
            or IOException
            or UnauthorizedAccessException)
        {
            // Processo sumiu, sem acesso ou arquivo ilegível: sem identidade,
            // sem atendimento. O erro não é escondido — vira rejeição.
            return null;
        }
    }

    internal static bool Matches(Identity? identity, string expectedPath, string expectedSha256Hex)
    {
        if (identity == null)
            return false;
        return string.Equals(identity.ExecutablePath, expectedPath,
                   StringComparison.OrdinalIgnoreCase)
               && string.Equals(identity.Sha256Hex, expectedSha256Hex,
                   StringComparison.OrdinalIgnoreCase);
    }
}
