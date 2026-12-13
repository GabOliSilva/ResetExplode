namespace ResetExplode;

/// <summary>Estatísticas de frames de um processo (FPS, frametime, 1% low e frametimes recentes).</summary>
public sealed record FrameStats(int ProcessId, string ProcessName, double Fps, double FrameTimeMs, double Low1Fps,
                                IReadOnlyList<double> RecentFrameTimes);

/// <summary>
/// Cálculo puro das estatísticas de frames a partir dos instantes (ms) em que cada
/// frame foi apresentado. Separado da coleta ETW (<see cref="FrameMonitor"/>) para
/// poder ser testado sem sessão do Windows: mesma entrada, mesmo resultado.
/// </summary>
public static class FrameStatistics
{
    /// <summary>Quantos frametimes recentes acompanham o resultado (gráfico do overlay).</summary>
    public const int RecentCount = 120;

    /// <summary>
    /// Calcula FPS do último segundo, frametime médio desse FPS e 1% low
    /// (FPS equivalente ao percentil 99 do frametime da janela recebida).
    /// Retorna null com menos de 3 apresentações: sem base para estatística.
    /// Os instantes devem vir em ordem crescente, como o ETW os entrega.
    /// </summary>
    public static FrameStats? Compute(int processId, string? processName, IReadOnlyList<double>? presentTimestampsMs)
    {
        // Saneamento: instante não finito ou fora de ordem é descartado;
        // sem isto FPS/frametime viravam NaN ou negativo e contaminavam o gráfico.
        var clean = new List<double>(presentTimestampsMs?.Count ?? 0);
        foreach (double t in presentTimestampsMs ?? Array.Empty<double>())
            if (double.IsFinite(t) && (clean.Count == 0 || t >= clean[^1]))
                clean.Add(t);
        presentTimestampsMs = clean;
        if (presentTimestampsMs.Count < 3) return null;

        var frameTimes = new List<double>(presentTimestampsMs.Count - 1);
        for (int i = 1; i < presentTimestampsMs.Count; i++)
            frameTimes.Add(presentTimestampsMs[i] - presentTimestampsMs[i - 1]);

        // FPS do último segundo (pelo relógio dos eventos, imune ao atraso de entrega do ETW).
        double last = presentTimestampsMs[^1];
        int first = 0;
        while (presentTimestampsMs[first] < last - 1000) first++;
        double span = last - presentTimestampsMs[first];
        int frames = presentTimestampsMs.Count - 1 - first;
        double fps = span > 0 ? frames * 1000 / span : 0;

        // 1% low: FPS equivalente ao percentil 99 do frametime da janela.
        var sorted = frameTimes.OrderBy(x => x).ToArray();
        double p99 = sorted[(int)Math.Min(sorted.Length - 1, Math.Floor(sorted.Length * 0.99))];
        double low1 = p99 > 0 ? 1000 / p99 : 0;

        var recent = frameTimes.Skip(Math.Max(0, frameTimes.Count - RecentCount)).ToList();
        return new FrameStats(processId, processName ?? "", fps, fps > 0 ? 1000 / fps : 0, low1, recent);
    }

    /// <summary>PIDs sem evento há mais que o limite: a coleta poda essas
    /// filas para sessão longa de overlay não acumular processo morto
    /// (nem misturar janela antiga em reuso de PID).</summary>
    internal static List<int> StalePids(
        IReadOnlyDictionary<int, long> lastSeen, Func<long, double> elapsedSeconds, double maxAgeSeconds) =>
        lastSeen.Where(kv => elapsedSeconds(kv.Value) > maxAgeSeconds)
                .Select(kv => kv.Key).ToList();
}
