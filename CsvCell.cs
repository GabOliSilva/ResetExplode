using System.Globalization;

namespace ResetExplode;

/// <summary>
/// Neutralização de injeção de fórmula em CSV compartilhável: célula que
/// começa (após espaços/tabs/quebras) com =, +, - ou @ vira texto com apóstrofo
/// inicial ao abrir em planilha. A exceção é só número assinado puro ou
/// com unidade conhecida ("-5", "-5 °C", "+3 °C"): "=1+1", "+1+1" e
/// "-1+1" são fórmula e são neutralizados.
/// </summary>
internal static class CsvCell
{
    private static readonly string[] Units =
        { "°C", "°F", "%", "W", "MHz", "GHz", "GB", "MB", "ms", "FPS", "rpm", "V", "A" };

    internal static string Neutralize(string? value)
    {
        string v = value ?? "";
        string t = v.TrimStart(' ', '\t', '\r', '\n');
        if (t.Length == 0 || t[0] is not ('=' or '+' or '-' or '@'))
            return v;
        if (t[0] is '+' or '-' && IsSignedNumberWithOptionalUnit(t))
            return v;
        return "'" + v;
    }

    private static bool IsSignedNumberWithOptionalUnit(string text)
    {
        string rest = text[1..].Trim();
        foreach (string unit in Units)
        {
            if (rest.EndsWith(unit, StringComparison.OrdinalIgnoreCase))
            {
                rest = rest[..^unit.Length].Trim();
                break;
            }
        }
        // Vírgula decimal pt-BR também é número, nunca fórmula.
        return double.TryParse(rest.Replace(',', '.'),
            NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out _);
    }
}
