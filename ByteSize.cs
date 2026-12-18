namespace ResetExplode;

/// <summary>
/// Formatação de tamanho em bytes, com a escala explícita no nome para não
/// trocar as duas semânticas que o app usa: binária (1024, espaço livre de
/// unidade) e decimal (1000, capacidade nominal do disco).
/// </summary>
internal static class ByteSize
{
    private static readonly string[] Units = { "B", "KB", "MB", "GB", "TB", "PB" };

    /// <summary>Escala binária: 1024 B = 1 KB. Zero e negativo viram "0 B".</summary>
    internal static string Binary(long bytes,
        System.Globalization.CultureInfo? culture = null) =>
        Format(Math.Max(bytes, 0), 1024, culture);

    /// <summary>Escala decimal: 1000 B = 1 KB. Sem tamanho (≤ 0) vira texto vazio.</summary>
    internal static string Decimal(long bytes,
        System.Globalization.CultureInfo? culture = null) =>
        bytes > 0 ? Format(bytes, 1000, culture) : "";

    private static string Format(long bytes, double step,
        System.Globalization.CultureInfo? culture)
    {
        double value = bytes;
        int unit = 0;
        while (value >= step && unit < Units.Length - 1) { value /= step; unit++; }
        // Promove após arredondar: 1048575 B é "1 MB", não "1024 KB".
        if (Math.Round(value, 1) >= step && unit < Units.Length - 1)
        {
            value /= step;
            unit++;
        }
        return string.Create(culture ?? System.Globalization.CultureInfo.CurrentCulture,
            $"{value:0.#} {Units[unit]}");
    }
}
