namespace ResetExplode;

/// <summary>
/// Argumentos extras de lançamento: acrescenta um preset sem duplicar.
/// O casamento é por sequência de tokens separados por espaço, não por
/// trecho de texto: "-novid2" digitado à mão não bloqueia "-novid", e
/// "+fps_max" sozinho não bloqueia "+fps_max 0". Argumento entre aspas
/// com espaço dentro não é interpretado (limite conhecido).
/// </summary>
internal static class LaunchExtraArgs
{
    /// <summary>O preset já está nos argumentos (sem diferenciar caixa)?</summary>
    internal static bool ContainsToken(string? current, string? token)
    {
        string[] wanted = Split(token);
        if (wanted.Length == 0) return true;
        string[] have = Split(current);
        for (int i = 0; i + wanted.Length <= have.Length; i++)
        {
            bool match = true;
            for (int j = 0; j < wanted.Length; j++)
                if (!string.Equals(have[i + j], wanted[j], StringComparison.OrdinalIgnoreCase))
                {
                    match = false;
                    break;
                }
            if (match) return true;
        }
        return false;
    }

    /// <summary>
    /// Argumentos com o preset no fim; se já estiver presente, o texto da
    /// pessoa fica exatamente como estava.
    /// </summary>
    internal static string AppendToken(string? current, string? token)
    {
        if (string.IsNullOrWhiteSpace(token)) return current ?? "";
        if (ContainsToken(current, token)) return current ?? "";
        return ((current?.Trim() ?? "") + " " + token.Trim()).Trim();
    }

    private static string[] Split(string? text) =>
        string.IsNullOrWhiteSpace(text)
            ? Array.Empty<string>()
            : text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
}
