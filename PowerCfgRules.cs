namespace ResetExplode;

/// <summary>
/// Resultado do powercfg conferido: código de saída diferente de zero ou
/// timeout nunca é sucesso. Sem isso, ativar/restaurar plano falhava em
/// silêncio e o programa declarava o ajuste desfeito/restaurado — e a
/// restauração ainda apagava o backup com o plano original.
/// </summary>
internal static class PowerCfgRules
{
    internal static string OutputOrThrow(ExternalProcessResult result, string acao)
    {
        if (result.TimedOut)
            throw new InvalidOperationException(
                $"O powercfg não respondeu ao {acao}; nada foi confirmado.");
        if (result.ExitCode != 0)
            throw new InvalidOperationException(
                $"O powercfg falhou ao {acao} (código {result.ExitCode}); nada foi confirmado.");
        return result.Output;
    }

    /// <summary>GUID de esquema na saída do powercfg (36 caracteres).</summary>
    private static readonly System.Text.RegularExpressions.Regex GuidRe = new(
        @"[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}");

    /// <summary>Nome do esquema entre parênteses no fim da linha.</summary>
    private static readonly System.Text.RegularExpressions.Regex NomeRe = new(
        @"\(([^()]*)\)\s*\*?\s*$");

    /// <summary>
    /// Extrai (GUID, nome) da saída de `powercfg /getactivescheme`:
    /// "Esquema de energia: &lt;guid&gt;  (Equilibrado)" (pt-BR) ou
    /// "Power Scheme GUID: &lt;guid&gt;  (Balanced)" (en-US) — a saída é
    /// localizada, como o ElementName do WMI já era. Sem GUID ou sem
    /// nome entre parênteses, devolve null: falha declarada, nunca um
    /// nome inventado nem o GUID disfarçado de nome.
    /// </summary>
    internal static (string Guid, string Name)? ParseActiveScheme(string? output)
    {
        if (string.IsNullOrWhiteSpace(output)) return null;
        var g = GuidRe.Match(output);
        if (!g.Success) return null;
        var n = NomeRe.Match(output);
        if (!n.Success) return null;
        string name = n.Groups[1].Value.Trim();
        if (name.Length == 0) return null;
        return (g.Value.ToLowerInvariant(), name);
    }

    /// <summary>
    /// Alternativa quando o formato do /getactivescheme não traz o nome
    /// entre parênteses: na saída de `powercfg /list`, o esquema ativo
    /// é a linha terminada em " *" (asterisco). Mesma régua: sem GUID,
    /// sem nome ou sem asterisco, devolve null.
    /// </summary>
    internal static (string Guid, string Name)? ParseActiveSchemeFromList(string? output)
    {
        if (string.IsNullOrWhiteSpace(output)) return null;
        foreach (string linha in output.Split('\n'))
        {
            string l = linha.TrimEnd();
            if (!l.EndsWith("*", StringComparison.Ordinal)) continue;
            var g = GuidRe.Match(l);
            if (!g.Success) continue;
            var n = NomeRe.Match(l);
            if (!n.Success) continue;
            string name = n.Groups[1].Value.Trim();
            if (name.Length == 0) continue;
            return (g.Value.ToLowerInvariant(), name);
        }
        return null;
    }
}
