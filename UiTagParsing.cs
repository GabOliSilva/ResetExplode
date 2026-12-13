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

    /// <summary>
    /// Nome do adaptador casa com o nome do driver (WMI) em qualquer sentido,
    /// ignorando caixa e espaços das pontas. Nome vazio nunca casa.
    /// </summary>
    internal static bool AdapterNameMatches(string? adapter, string? driverName)
    {
        string a = adapter?.Trim() ?? "", b = driverName?.Trim() ?? "";
        return a.Length > 0 && b.Length > 0
            && (a.Contains(b, StringComparison.OrdinalIgnoreCase)
                || b.Contains(a, StringComparison.OrdinalIgnoreCase));
    }
}
