namespace ResetExplode;

/// <summary>
/// Comparação pura entre duas leituras de dispositivos USB presentes: quem
/// entrou, quem saiu e qual aviso mostrar. Sem UI e sem SetupAPI: a janela
/// coleta a lista, atualiza as páginas e exibe o aviso retornado.
/// </summary>
internal static class UsbChangeDiff
{
    /// <summary>Resultado da comparação: novo mapa de presentes e aviso (se houver).</summary>
    internal sealed record Result(
        Dictionary<string, UsbDevice> Present, string? ToastTitle, string? ToastText);

    /// <summary>
    /// Mapa dos dispositivos presentes por InstanceId, sem diferenciar caixa.
    /// Registros sem InstanceId são ignorados: sem identidade não dá para
    /// comparar, e agrupá-los colapsaria dispositivos distintos num só.
    /// </summary>
    internal static Dictionary<string, UsbDevice> PresentMap(IEnumerable<UsbDevice> list)
    {
        var map = new Dictionary<string, UsbDevice>(StringComparer.OrdinalIgnoreCase);
        foreach (var d in list)
            if (d.Present && !string.IsNullOrWhiteSpace(d.InstanceId))
                map.TryAdd(d.InstanceId, d);
        return map;
    }

    /// <summary>Letras de unidade de uma máscara DEV_BROADCAST_VOLUME (bit 0 = A:).</summary>
    internal static List<string> LettersFromMask(int mask) =>
        Enumerable.Range(0, 26).Where(i => (mask & (1 << i)) != 0)
                  .Select(i => $"{(char)('A' + i)}:").ToList();

    /// <summary>Armazenamento em massa: já gera aviso de unidade, não repetir aqui.</summary>
    internal static bool IsStorage(UsbDevice d) =>
        d.Name.Contains("Mass Storage", StringComparison.OrdinalIgnoreCase) ||
        d.Name.Contains("Armazenamento", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Registro mais descritivo de um dispositivo composto (ex.: Arduino
    /// Leonardo gera vários): com porta, depois com fabricante, depois o que
    /// não é Composite/Hub, por fim o primeiro.
    /// </summary>
    internal static UsbDevice? Best(IReadOnlyList<UsbDevice> list)
    {
        UsbDevice? withMaker = null, plain = null;
        for (int i = 0; i < list.Count; i++)
        {
            UsbDevice d = list[i];
            if (d.Port != null) return d;
            withMaker ??= d.Maker != null ? d : null;
            if (plain == null
                && !d.Name.Contains("Composite", StringComparison.OrdinalIgnoreCase)
                && !d.Name.Contains("Hub", StringComparison.OrdinalIgnoreCase))
                plain = d;
        }
        return withMaker ?? plain ?? (list.Count > 0 ? list[0] : null);
    }

    /// <summary>
    /// Compara o mapa anterior com a lista atual. Aviso de conectado vence o
    /// de desconectado quando os dois acontecem juntos; evento de volume há
    /// menos de 4 s suprime o aviso (o pendrive já foi anunciado como unidade).
    /// </summary>
    internal static Result Diff(
        IReadOnlyDictionary<string, UsbDevice> previous,
        IEnumerable<UsbDevice> current,
        DateTime now,
        DateTime lastVolumeEvent)
    {
        var present = PresentMap(current);
        var previousIds = new HashSet<string>(previous.Keys, StringComparer.OrdinalIgnoreCase);
        var added = present.Values.Where(d => !previousIds.Contains(d.InstanceId) && !IsStorage(d)).ToList();
        var removed = previous.Values.Where(d => !present.ContainsKey(d.InstanceId) && !IsStorage(d)).ToList();

        double sinceVolume = (now - lastVolumeEvent).TotalSeconds;
        bool volumeJustNow = sinceVolume >= 0 && sinceVolume < 4;
        if (!volumeJustNow && Best(added) is { } a)
        {
            string text = a.Name + (a.Maker != null &&
                !a.Name.Contains(a.Maker, StringComparison.OrdinalIgnoreCase) ? $" · {a.Maker}" : "");
            return new Result(present, "Dispositivo USB conectado", text);
        }
        if (!volumeJustNow && Best(removed) is { } r)
            return new Result(present, "Dispositivo USB desconectado", r.Name);
        return new Result(present, null, null);
    }
}
