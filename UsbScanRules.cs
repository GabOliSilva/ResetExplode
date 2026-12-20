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

    /// <summary>Régua única do botão REMOVER SELECIONADOS: a mesma do
    /// clique, calculada sobre a lista COMPLETA — nunca sobre
    /// Selection.Shown, que é subconjunto filtrado: fantasma marcado e
    /// escondido pelo filtro continua removível. Presente marcado não
    /// conta (só fantasma sai).</summary>
    internal static bool AnyRemovableSelected(IReadOnlyList<UsbDevice> devices) =>
        devices.Any(d => d.Selected && !d.Present);

    /// <summary>Revarredura (plug/unplug, filtro) não desfaz a seleção
    /// da pessoa: fantasma desmarcado voltava marcado pela pré-marcação
    /// da enumeração e entrava no próximo REMOVER SELECIONADOS.</summary>
    internal static void PreserveSelection(
        IReadOnlyList<UsbDevice> previous, IReadOnlyList<UsbDevice> current)
    {
        var chosen = new Dictionary<string, bool>(
            StringComparer.OrdinalIgnoreCase);
        foreach (UsbDevice d in previous) chosen[d.InstanceId] = d.Selected;
        foreach (UsbDevice d in current)
            if (chosen.TryGetValue(d.InstanceId, out bool selected))
                d.Selected = selected;
    }
}
