using System.Globalization;

namespace ResetExplode;

/// <summary>
/// Leitura das tags dos botões de opção da interface ("2560x1440", "128,48",
/// números invariantes). Tag malformada cai no padrão em vez de derrubar a janela.
/// </summary>
internal static class UiTagParsing
{
    /// <summary>Resolução "larguraxaltura" positiva; senão o padrão.</summary>
    internal static (int Width, int Height) Resolution(string? tag, int defaultWidth, int defaultHeight)
    {
        var parts = tag?.Split('x');
        if (parts is { Length: 2 }
            && int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int w) && w > 0
            && int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int h) && h > 0)
            return (w, h);
        return (defaultWidth, defaultHeight);
    }

    /// <summary>Par de inteiros "a,b" (intensidade do stress de GPU); senão o padrão.</summary>
    internal static (int First, int Second) Pair(string? tag, int defaultFirst, int defaultSecond)
    {
        var parts = tag?.Split(',');
        if (parts is { Length: 2 }
            && int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int a)
            && int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int b))
            return (a, b);
        return (defaultFirst, defaultSecond);
    }

    internal static int IntOr(string? tag, int fallback) =>
        int.TryParse(tag, NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) ? v : fallback;

    internal static double DoubleOr(string? tag, double fallback) =>
        double.TryParse(tag, NumberStyles.Float, CultureInfo.InvariantCulture, out double v) && double.IsFinite(v)
            ? v : fallback;

    // Fabricante/linha genérica não distingue modelo: "AMD Radeon
    // RX 570" (WMI) e "Radeon RX 570 Series" (DXGI) são a mesma placa.
    private static readonly HashSet<string> AdapterGenericTokens = new(
        StringComparer.Ordinal)
    {
        "amd", "nvidia", "intel", "geforce", "series", "graphics",
        "desktop", "gpu", "tm", "r",
    };

    private static readonly char[] AdapterSeparators =
        { ' ', '-', '_', '/', '(', ')', '[', ']', '™', '®' };

    /// <summary>Palavras do nome do adaptador sem fabricante/genérico.</summary>
    private static HashSet<string> AdapterTokens(string? name) =>
        SearchFilter.WithoutAccents(name).ToLowerInvariant()
            .Split(AdapterSeparators, StringSplitOptions.RemoveEmptyEntries)
            .Where(t => !AdapterGenericTokens.Contains(t))
            .ToHashSet(StringComparer.Ordinal);

    /// <summary>
    /// Pontos do casamento adaptador × nome pedido (-1 = não casa):
    /// palavras inteiras contidas em qualquer sentido, sem fabricante
    /// genérico. Substring solta casava modelo vizinho ("RX 570"
    /// dentro de "RX 5700", "RTX 407" dentro de "RTX 4070") e o
    /// bench/driver podia ser o da placa errada. Entre candidatos,
    /// o de menos palavras sobrando pontua mais (exato vence o Ti).
    /// </summary>
    internal static double AdapterMatchScore(string? requested, string? description)
    {
        HashSet<string> want = AdapterTokens(requested);
        HashSet<string> have = AdapterTokens(description);
        if (want.Count == 0 || have.Count == 0) return -1;
        if (!want.IsSubsetOf(have) && !have.IsSubsetOf(want)) return -1;
        return (double)Math.Min(want.Count, have.Count) /
               Math.Max(want.Count, have.Count);
    }

    /// <summary>
    /// Nome do adaptador casa com o nome do driver (WMI) por palavras
    /// inteiras em qualquer sentido. Nome vazio nunca casa.
    /// </summary>
    internal static bool AdapterNameMatches(string? adapter, string? driverName) =>
        AdapterMatchScore(adapter, driverName) >= 0;
}
