using System.Diagnostics;
using LibreHardwareMonitor.Hardware;

namespace ResetExplode;

/// <summary>
/// Seleção pura dos sensores da GPU principal (a dedicada, primeira da
/// lista): temperatura do núcleo, carga, consumo e PerfCap. A janela
/// resolve NVML/handle e entrega as linhas.
/// </summary>
internal static class MainGpuSensorRules
{
    /// <summary>
    /// Temperatura do núcleo: prefere a linha "GPU Core"; sem ela, a
    /// primeira temperatura da GPU. Se a linha escolhida não tiver valor,
    /// o resultado é nulo (não procura outra).
    /// </summary>
    internal static float? Temp(IEnumerable<SensorRow> rows, string? gpuName) =>
        Temp(rows, gpuName, Stopwatch.GetTimestamp());

    /// <summary>Linha da temperatura da GPU (fresca); principal velha
    /// cai para outra linha viva em vez de vencer congelada.</summary>
    internal static SensorRow? TempRow(IEnumerable<SensorRow> rows, string? gpuName,
                                       long nowTimestamp)
    {
        if (gpuName == null) return null;
        var temps = rows
            .Where(r => r.Hardware == gpuName && r.Type == SensorType.Temperature
                        && r.IsFresh(nowTimestamp))
            .ToList();
        return temps.FirstOrDefault(r => r.Name == "GPU Core")
               ?? temps.FirstOrDefault();
    }

    internal static float? Temp(IEnumerable<SensorRow> rows, string? gpuName,
                                long nowTimestamp)
    {
        float? raw = TempRow(rows, gpuName, nowTimestamp)?.RawValue;
        // 0/NaN não é leitura (mesmo filtro da CPU): contar como
        // válido cegava a supervisão térmica do stress de GPU.
        return raw is > 0 && float.IsFinite(raw.Value) ? raw : null;
    }

    /// <summary>Carga do núcleo ("GPU Core") da GPU principal.</summary>
    internal static float? CoreLoad(IEnumerable<SensorRow> rows, string? gpuName) =>
        gpuName == null
            ? null
            : rows.FirstOrDefault(r => r.Hardware == gpuName
                                       && r.Type == SensorType.Load
                                       && r.Name == "GPU Core")?.RawValue;

    /// <summary>
    /// Consumo: NVML quando disponível (miliwatts, inclusive zero, sem
    /// cair para o sensor); senão a primeira linha de consumo da GPU.
    /// </summary>
    internal static float? Power(uint? nvmlMw, IEnumerable<SensorRow> rows, string? gpuName)
    {
        if (gpuName == null) return null;
        if (nvmlMw is uint mw) return mw / 1000f;
        return rows.FirstOrDefault(r => r.Hardware == gpuName
                                        && r.Type == SensorType.Power)?.RawValue;
    }

    /// <summary>Texto do PerfCap nas leituras extras (vazio se ausente).</summary>
    internal static string PerfCap(IEnumerable<KeyValuePair<string, string>> extras) =>
        extras.FirstOrDefault(kv => kv.Key.StartsWith("PerfCap", StringComparison.Ordinal)).Value ?? "";
}
