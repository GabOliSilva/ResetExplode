using System.Diagnostics;
using System.Text.RegularExpressions;
using System.Globalization;
using LibreHardwareMonitor.Hardware;

namespace ResetExplode;

/// <summary>
/// Clock da CPU para exibição: média só dos núcleos que estão trabalhando
/// (carga ≥ 10%), como o Gerenciador de Tarefas. Núcleos parados caem para
/// ~800 MHz e derrubariam a média; se todos estiverem ociosos, vale o mais rápido.
/// </summary>
internal static class CpuClockMath
{
    // Clocks: "Core #3", e "P-Core #3" / "E-Core #3" nos Intel híbridos.
    // Cargas: "CPU Core #3" (sem "Thread").
    private static readonly Regex ClockName = new(@"^(?:[PE]-)?Core #(\d+)$", RegexOptions.Compiled);
    private static readonly Regex LoadName = new(@"^CPU Core #(\d+)$", RegexOptions.Compiled);

    internal static (float? Active, float? Max) Stats(IEnumerable<SensorRow> rows)
    {
        // Frescor (C7): linha vencida é ausência, não leitura. Um núcleo cujo
        // sensor parou de atualizar não pode manter o último clock na média,
        // no máximo nem no histórico gravado; carga vencida não prova que o
        // núcleo está trabalhando agora.
        long now = Stopwatch.GetTimestamp();
        var clocks = new List<(int Index, float Mhz)>();
        var loads = new Dictionary<int, float>();
        foreach (var r in rows)
        {
            if (r.HardwareType != HardwareType.Cpu || r.RawValue is not float v || !float.IsFinite(v)) continue;
            if (!r.IsFresh(now)) continue;
            if (r.Type == SensorType.Clock && v > 0 && ClockName.Match(r.Name) is { Success: true } mc
                && int.TryParse(mc.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int clockIndex))
                clocks.Add((clockIndex, v));
            else if (r.Type == SensorType.Load && LoadName.Match(r.Name) is { Success: true } ml
                     && int.TryParse(ml.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int loadIndex))
                loads[loadIndex] = v;
        }
        if (clocks.Count == 0) return (null, null);
        float max = clocks.Max(c => c.Mhz);
        var busy = clocks.Where(c => loads.TryGetValue(c.Index, out var l) && l >= 10f).Select(c => c.Mhz).ToList();
        return (busy.Count > 0 ? busy.Average() : max, max);
    }
}
