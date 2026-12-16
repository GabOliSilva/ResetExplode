using LibreHardwareMonitor.Hardware;

namespace ResetExplode;

/// <summary>
/// Coleta da amostra de gargalo a partir dos sensores (LibreHardwareMonitor + NVML).
/// A decisão sobre a amostra (classificação, textos e equilíbrio) é pura e vive em
/// <see cref="BottleneckRules"/>; os métodos abaixo só delegam, para os chamadores atuais.
/// </summary>
public static class BottleneckAnalyzer
{
    /// <summary>Lê os sensores atuais (LibreHardwareMonitor + NVML) da GPU principal e da CPU.</summary>
    public static LoadSample Sample(SensorMonitor m, GpuInfo? gpu, FrameStats? frames)
    {
        // Leitura congelada não classifica: hardware que parou de
        // atualizar mantém o último valor nas linhas, e o veredito
        // saía de uma leitura morta ("GPU no limite" por minutos).
        // Só linhas frescas entram; NVML ao vivo continua valendo.
        long now = System.Diagnostics.Stopwatch.GetTimestamp();
        var rows = m.Rows.Where(r => r.IsFresh(now)).ToList();
        float? gpuLoad = null, gpuTemp = null;
        double? vramPct = null;
        bool thermal = false;
        if (gpu != null)
        {
            gpuLoad = rows.FirstOrDefault(r => r.Hardware == gpu.Name && r.Type == SensorType.Load && r.Name == "GPU Core")?.RawValue;
            var temps = rows.Where(r => r.Hardware == gpu.Name && r.Type == SensorType.Temperature).ToList();
            gpuTemp = (temps.FirstOrDefault(r => r.Name == "GPU Core") ?? temps.FirstOrDefault())?.RawValue;

            if (gpu.NvmlHandle != IntPtr.Zero && Nvml.MemoryInfo(gpu.NvmlHandle) is Nvml.Memory mem)
                vramPct = BottleneckRules.VramPercent(mem.Used, mem.Total);
            else
            {
                var used = rows.FirstOrDefault(r => r.Hardware == gpu.Name && r.Name == "GPU Memory Used")?.RawValue;
                var total = rows.FirstOrDefault(r => r.Hardware == gpu.Name && r.Name == "GPU Memory Total")?.RawValue;
                if (used != null && total != null)
                    vramPct = BottleneckRules.VramPercent(used.Value, total.Value);
            }
            if (gpu.NvmlHandle != IntPtr.Zero && Nvml.ThrottleReasons(gpu.NvmlHandle) is ulong r)
                thermal = (r & 0x60) != 0; // SW/HW thermal slowdown
        }

        var cores = rows.Where(r => r.HardwareType == HardwareType.Cpu && r.Type == SensorType.Load &&
                                    r.Name.StartsWith("CPU Core #", StringComparison.Ordinal) && !r.Name.Contains("Thread", StringComparison.Ordinal) && r.RawValue != null).ToList();
        var busiest = cores.OrderByDescending(r => r.RawValue).FirstOrDefault();
        float? ram = rows.FirstOrDefault(r => r.HardwareType == HardwareType.Memory && r.Type == SensorType.Load && r.Name == "Memory")?.RawValue;

        return new LoadSample(gpuLoad, m.CpuLoad, busiest?.RawValue, busiest?.Name.Replace("CPU Core #", "núcleo ", StringComparison.Ordinal),
                              vramPct, ram, gpuTemp, m.CpuTemperature, thermal, frames?.Fps);
    }

    public static string Title(Limiter l) => BottleneckRules.Title(l);

    public static string Advice(Limiter l) => BottleneckRules.Advice(l);

    /// <summary>Equilíbrio teórico pelo desempenho relativo (GPU: RTX 4070 = 100; CPU: Ryzen 7 7700X = 100).</summary>
    public static (double Ratio, string Text) Balance(double gpuIdx, double cpuIdx) =>
        BottleneckRules.Balance(gpuIdx, cpuIdx);
}
