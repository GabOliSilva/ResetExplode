namespace ResetExplode;

/// <summary>
/// Leituras já coletadas para montar as linhas do overlay. Campo nulo =
/// leitura indisponível; a montagem mostra "—" no lugar, sem inventar valor.
/// </summary>
internal sealed record OverlaySnapshot(
    float? GpuLoad, float? GpuTemp, float? GpuHotspot,
    uint? GpuClockMhz, uint? GpuMemClockMhz, float? GpuPowerW, float? GpuVoltage,
    float? GpuFanRpm, float? GpuFanPct, string? GpuPerfCap,
    double? VramUsedGb, double? VramPct, float? VramTemp,
    float? CpuTotal, float? CpuMaxCore, float? CpuTemp,
    float? CpuClockAvgMhz, float? CpuClockMaxMhz, float? CpuPowerW,
    double? RamUsedGb, float? RamPct);

/// <summary>
/// Montagem pura das linhas do overlay (GPU / VRAM / CPU / RAM) a partir do
/// que a pessoa escolheu mostrar e das leituras coletadas. Linha sem nenhum
/// item escolhido não aparece. Sem UI e sem sensores: só formatação.
/// </summary>
internal static class OverlayLines
{
    /// <summary>Predefinições da aba Overlay: "all", "min" ou o padrão.</summary>
    internal static HashSet<string> Preset(string? tag) => tag switch
    {
        "all" => OverlayMetrics.All.Select(m => m.Key).ToHashSet(),
        "min" => new HashSet<string> { "fps", "frametime", "low1" },
        _ => OverlayMetrics.Defaults(),
    };

    /// <summary>Rótulo falado da predefinição: a Tag interna
    /// (min/default/all) não é o nome que a pessoa vê no botão.</summary>
    internal static string PresetLabel(string? tag) => tag switch
    {
        "min" => "só FPS",
        "all" => "tudo",
        _ => "padrão",
    };

    /// <summary>Resumo da grade da página Overlay: "N de 26 ligados",
    /// contando só chaves do catálogo (frente S1, item P30 da ficha).</summary>
    internal static string SelectionSummary(IReadOnlySet<string> show)
    {
        int n = OrderedSelection(show).Count;
        return $"{n} de {OverlayMetrics.All.Length} {(n == 1 ? "ligado" : "ligados")}";
    }

    /// <summary>Seleção na ordem do catálogo, para salvar nas configurações.</summary>
    internal static List<string> OrderedSelection(IReadOnlySet<string> show) =>
        OverlayMetrics.All.Select(m => m.Key).Where(show.Contains).ToList();

    internal static List<OverlayLine> Build(IReadOnlySet<string> show, OverlaySnapshot s)
    {
        var lines = new List<OverlayLine>();
        // Não finito é ausência, igual a nulo: nunca "NaN °C" na tela.
        static float? F(float? v) => v is float x && float.IsFinite(x) ? x : null;
        static double? D(double? v) => v is double x && double.IsFinite(x) ? x : null;
        // Temperatura/clock/consumo/tensão em 0 é sensor sem leitura
        // (mesma régua do SensorRow), nunca medição exibida. Carga e
        // percentual em 0 são leitura válida (ocioso) e ficam.
        string T(float? v) => F(v) is float x && x > 0 ? $"{x:0} °C" : "—";
        string P(double? v) => D(v) is double x ? $"{Math.Clamp(x, 0, 100):0}%" : "—";
        void Line(string label, List<string> parts)
        {
            if (parts.Count > 0) lines.Add(new OverlayLine(label, string.Join("  ", parts)));
        }

        var gpu = new List<string>();
        if (show.Contains("gpu_load")) gpu.Add(P(s.GpuLoad));
        if (show.Contains("gpu_temp")) gpu.Add(T(s.GpuTemp));
        if (show.Contains("gpu_hotspot")) gpu.Add("HS " + T(s.GpuHotspot));
        if (show.Contains("gpu_clock")) gpu.Add(s.GpuClockMhz is uint c && c > 0 ? $"{c} MHz" : "— MHz");
        if (show.Contains("gpu_memclock")) gpu.Add(s.GpuMemClockMhz is uint mc && mc > 0 ? $"mem {mc} MHz" : "mem —");
        if (show.Contains("gpu_power")) gpu.Add(F(s.GpuPowerW) is float w && w > 0 ? $"{w:0} W" : "— W");
        if (show.Contains("gpu_volt")) gpu.Add(F(s.GpuVoltage) is float v && v > 0 ? $"{v:0.000} V" : "— V");
        if (show.Contains("gpu_fan"))
            gpu.Add(F(s.GpuFanRpm) is float rpm && rpm > 0 ? $"{rpm:0} RPM"
                  : F(s.GpuFanPct) is float pct ? $"fan {Math.Clamp(pct, 0, 100):0}%" : "fan —");
        if (show.Contains("gpu_perfcap") && s.GpuPerfCap is { Length: > 0 } cap) gpu.Add(cap);
        Line("GPU", gpu);

        var vram = new List<string>();
        if (show.Contains("vram_used")) vram.Add(D(s.VramUsedGb) is double used && used > 0 ? $"{used:0.0} GB" : "—");
        if (show.Contains("vram_pct")) vram.Add(P(s.VramPct));
        if (show.Contains("vram_temp")) vram.Add(T(s.VramTemp));
        Line("VRAM", vram);

        var cpu = new List<string>();
        if (show.Contains("cpu_load")) cpu.Add(P(s.CpuTotal));
        if (show.Contains("cpu_maxcore")) cpu.Add(F(s.CpuMaxCore) is float mx ? $"núcleo {Math.Clamp(mx, 0, 100):0}%" : "núcleo —");
        if (show.Contains("cpu_temp")) cpu.Add(T(s.CpuTemp));
        if (show.Contains("cpu_clock")) cpu.Add(F(s.CpuClockAvgMhz) is float ca && ca > 0 ? $"{ca / 1000:0.00} GHz" : "— GHz");
        if (show.Contains("cpu_clockmax")) cpu.Add(F(s.CpuClockMaxMhz) is float cm && cm > 0 ? $"pico {cm / 1000:0.00} GHz" : "pico —");
        // 0 = sem leitura (precisa de administrador)
        if (show.Contains("cpu_power")) cpu.Add(F(s.CpuPowerW) is float cw && cw > 0 ? $"{cw:0} W" : "— W");
        Line("CPU", cpu);

        var ram = new List<string>();
        if (show.Contains("ram_used")) ram.Add(D(s.RamUsedGb) is double ru && ru > 0 ? $"{ru:0.0} GB" : "—");
        if (show.Contains("ram_pct")) ram.Add(P(s.RamPct));
        Line("RAM", ram);

        return lines;
    }
}
