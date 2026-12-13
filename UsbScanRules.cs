namespace ResetExplode;

/// <summary>
/// Seleção pura da página Maker: placas conectadas, registros fantasmas
/// exibidos e total de fantasmas. Devolve as mesmas referências, porque
/// a UI faz binding de Selected.
/// </summary>
internal static class UsbScanRules
{
    internal sealed record Selection(List<UsbDevice> Connected,
        List<UsbDevice> Shown, int Ghosts);

    /// <summary>
    /// Conectado só entra se presente e relevante (porta ou fabricante
    /// conhecido); "mostrar todos" não afeta os conectados. Exibidos são
    /// os ausentes relevantes, ou todos os ausentes com "mostrar todos".
    /// Fantasmas conta todos os ausentes. Ordem preservada.
    /// </summary>
    internal static Selection Select(IReadOnlyList<UsbDevice> devices, bool showAll)
    {
        static bool Relevant(UsbDevice d) => UsbPresentation.IsRelevant(d.Port, d.Maker);
        var connected = devices.Where(d => d.Present && Relevant(d)).ToList();
        var shown = devices
            .Where(d => !d.Present && (showAll || Relevant(d)))
            .ToList();
        int ghosts = devices.Count(d => !d.Present);
        return new Selection(connected, shown, ghosts);
    }
}
