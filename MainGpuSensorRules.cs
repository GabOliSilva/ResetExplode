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
        CoreLoad(rows, gpuName, Stopwatch.GetTimestamp());

    /// <summary>Carga com o mesmo frescor da temperatura (G-05):
    /// linha velha/congelada de sensor morto nao segue para o painel
    /// como leitura viva; faixa e finito ja sao saneados na entrada
    /// (SensorRow.Update), aqui vale a janela de frescor.</summary>
    internal static float? CoreLoad(IEnumerable<SensorRow> rows, string? gpuName,
                                    long nowTimestamp)
    {
        if (gpuName == null) return null;
        float? raw = rows.FirstOrDefault(r => r.Hardware == gpuName
                                              && r.Type == SensorType.Load
                                              && r.Name == "GPU Core"
                                              && r.IsFresh(nowTimestamp))?.RawValue;
        return raw is >= 0 and <= 100 && float.IsFinite(raw.Value) ? raw : null;
    }

    /// <summary>
    /// Consumo: NVML quando disponível (miliwatts, inclusive zero, sem
    /// cair para o sensor); senão a primeira linha de consumo da GPU.
    /// </summary>
    internal static float? Power(uint? nvmlMw, IEnumerable<SensorRow> rows, string? gpuName) =>
        Power(nvmlMw, rows, gpuName, Stopwatch.GetTimestamp());

    /// <summary>Consumo por sensor com frescor (G-05): linha velha
    /// vira ausencia, como na temperatura. O ramo NVML segue a decisao
    /// ja testada (miliwatts da NVML, inclusive zero, sem cair para o
    /// sensor).</summary>
    internal static float? Power(uint? nvmlMw, IEnumerable<SensorRow> rows, string? gpuName,
                                 long nowTimestamp)
    {
        if (gpuName == null) return null;
        if (nvmlMw is uint mw) return mw / 1000f;
        float? raw = rows.FirstOrDefault(r => r.Hardware == gpuName
                                              && r.Type == SensorType.Power
                                              && r.IsFresh(nowTimestamp))?.RawValue;
        return raw is > 0 and <= 2000 && float.IsFinite(raw.Value) ? raw : null;
    }

    /// <summary>Texto do PerfCap nas leituras extras (vazio se ausente).</summary>
    internal static string PerfCap(IEnumerable<KeyValuePair<string, string>> extras) =>
        extras.FirstOrDefault(kv => kv.Key.StartsWith("PerfCap", StringComparison.Ordinal)).Value ?? "";
}

