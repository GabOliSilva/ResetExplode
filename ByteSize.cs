namespace ResetExplode;

/// <summary>
/// Formatação de tamanho em bytes, com a escala explícita no nome para não
/// trocar as duas semânticas que o app usa: binária (1024, espaço livre de
/// unidade) e decimal (1000, capacidade nominal do disco).
/// REGRA DAS DUAS RÉGUAS (MF-STRINGS-REGUA-TAMANHO, E3-06/I2): as duas
/// escalas estão certas nos seus contextos — é o padrão do próprio
/// Windows —, mas usam os mesmos rótulos KB/MB/GB/TB, então a tela não
/// pode misturá-las sem dizer. Binária é a régua de espaço e memória
/// (livre, usado, total de unidade, RAM, tamanhos de download e de
/// pacote); decimal é a régua de capacidade nominal (o "480 GB" da
/// caixa do disco, igual à página Saúde do disco). Nenhuma frase
/// composta formata os dois lados com réguas diferentes: comparar
/// livre (binário) com capacidade (decimal) na mesma frase está
/// proibido; se um dia a comparação for necessária, a frase nomeia
/// as duas réguas. O inventário dos pontos de composição, com o
/// veredito de cada um, vive na guarda ByteSizeReguaGuardTests —
/// ponto novo entra no inventário antes de entrar na tela.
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
