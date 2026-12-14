using LibreHardwareMonitor.Hardware;

namespace ResetExplode;

/// <summary>
/// Seleção pura das ventoinhas da placa-mãe para a sessão v2: linhas
/// Fan do hardware Motherboard, ordenadas pelo número no nome
/// ("Fan #2" antes de "Fan #10"). Sem rotular qual é CPU/exaustora —
/// a biblioteca não garante — e sem inventar valor: linha ausente ou
/// sem leitura vira null (0 rpm continua sendo dado válido).
/// </summary>
internal static class SessionSensorSelection
{
    internal static (double? Fan1Rpm, double? Fan2Rpm) BoardFans(
        IEnumerable<SensorRow> rows)
    {
        var fans = rows
            .Where(r => r.HardwareType == HardwareType.Motherboard
                        && r.Type == SensorType.Fan)
            .OrderBy(r => FanNumber(r.Name))
            .ThenBy(r => r.Name, StringComparer.Ordinal)
            .Select(r => r.RawValue is float v && float.IsFinite(v) && v >= 0
                ? (double)v : (double?)null)
            .ToList();
        return (fans.Count > 0 ? fans[0] : null,
                fans.Count > 1 ? fans[1] : null);
    }

    /// <summary>Número final do nome ("Fan #10" → 10); sem número, vai ao fim.</summary>
    internal static int FanNumber(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return int.MaxValue;
        int i = name.Length - 1;
        while (i >= 0 && char.IsDigit(name[i])) i--;
        return i < name.Length - 1
               && int.TryParse(name.AsSpan(i + 1),
                   System.Globalization.NumberStyles.None,
                   System.Globalization.CultureInfo.InvariantCulture,
                   out int number)
            ? number : int.MaxValue;
    }

    /// <summary>RAM em % a partir dos bytes (null sem total válido).</summary>
    internal static double? RamLoadPct(long totalBytes, long availableBytes) =>
        totalBytes > 0 && availableBytes >= 0 && availableBytes <= totalBytes
            ? 100.0 * (totalBytes - availableBytes) / totalBytes
            : null;
}
