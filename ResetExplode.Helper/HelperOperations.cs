namespace ResetExplode.Helper;

/// <summary>
/// Allowlist fechada de operações do Helper (I-2). Não existe operação de
/// comando livre, script ou argumento arbitrário: cada operação é um tipo
/// com parâmetros validados. Adicionar operação exige revisão e teste.
/// </summary>
internal enum HelperOperation
{
    Ping,
    ReadCpuSensors,
    ApplyTweak,
    RestoreTweaks,
    InstallBundledDriver,
}

internal sealed record HelperRequest(HelperOperation Operation, string? Argument);

internal static class HelperRequestParser
{
    private const int MaxArgumentLength = 64;

    /// <summary>
    /// Formato de fio v1: "operacao" ou "operacao:argumento".
    /// Retorna null para qualquer coisa fora da allowlist ou dos limites —
    /// o Helper rejeita em vez de tentar interpretar (fail-closed).
    /// </summary>
    internal static HelperRequest? Parse(string? wire)
    {
        if (string.IsNullOrWhiteSpace(wire) || wire.Length > 128)
            return null;

        string[] parts = wire.Split(':', 2);
        if (!Enum.TryParse(parts[0], ignoreCase: false, out HelperOperation op)
            || !Enum.IsDefined(op))
            return null;

        string? argument = parts.Length == 2 ? parts[1] : null;
        bool needsArgument = op is HelperOperation.ApplyTweak
            or HelperOperation.InstallBundledDriver;

        if (needsArgument)
        {
            // Argumento é um identificador curto (id de tweak/chip), nunca
            // caminho, comando ou texto livre.
            if (string.IsNullOrEmpty(argument)
                || argument.Length > MaxArgumentLength
                || argument.Any(c => !(char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.')))
                return null;
        }
        else if (argument != null)
        {
            return null;
        }

        return new HelperRequest(op, argument);
    }
}
