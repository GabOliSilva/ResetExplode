namespace ResetExplode;

/// <summary>
/// Resumo compartilhado dos benchmarks de GPU (cena de jogo e ray tracing):
/// FPS médio pela soma dos frametimes da passada inteira e 1% low pelo
/// frametime no índice de 99%. Semântica diferente do overlay
/// (<see cref="FrameStatistics"/>), que olha só o último segundo.
/// </summary>
internal static class GpuBenchStatistics
{
    internal static (double AvgFps, double Low1Fps, int Frames) Summarize(IReadOnlyList<double> frameTimesMs)
    {
        // Frametime inválido (NaN/∞/zero/negativo, ex.: frequência de
        // timestamp zerada) é descartado antes das contas: um NaN zerava
        // a média mantendo o 1% low, um negativo inflava o FPS.
        double[] valid = (frameTimesMs ?? Array.Empty<double>())
            .Where(x => double.IsFinite(x) && x > 0).ToArray();
        var sorted = valid.OrderBy(x => x).ToArray();
        double p99 = sorted.Length > 0 ? sorted[Math.Min(sorted.Length - 1, (int)(sorted.Length * 0.99))] : 0;
        double secs = valid.Sum() / 1000;
        return (secs > 0 && double.IsFinite(secs) ? valid.Length / secs : 0,
                p99 > 0 && double.IsFinite(p99) ? 1000 / p99 : 0,
                valid.Length);
    }
}
