namespace ResetExplode;

/// <summary>
/// Resumo compartilhado dos benchmarks de GPU (cena de jogo e ray tracing):
/// FPS médio pela soma dos frametimes da passada inteira e 1% low pela
/// média dos piores 1% de frametimes (definição única do programa,
/// também usada pelo overlay/gargalo e pela simulação de jogo).
/// </summary>
internal static class GpuBenchStatistics
{
    /// <summary>
    /// 1% low: FPS equivalente à média dos piores 1% de frametimes
    /// (pelo menos 1 frame). Antes era o frametime no índice de 99%,
    /// que com travadas variadas escondia a cauda: o pior 1% médio é
    /// o que o jogador sente como engasgo. Frametime inválido
    /// (NaN/∞/zero/negativo) não entra. Sem frametime válido, 0 =
    /// sem leitura.
    /// </summary>
    internal static double Low1Fps(IReadOnlyList<double>? frameTimesMs)
    {
        double[] valid = (frameTimesMs ?? Array.Empty<double>())
            .Where(x => double.IsFinite(x) && x > 0).ToArray();
        if (valid.Length == 0) return 0;
        int worst = Math.Max(1, (int)Math.Ceiling(valid.Length * 0.01));
        double meanWorst = valid.OrderByDescending(x => x)
                                .Take(worst).Average();
        return meanWorst > 0 && double.IsFinite(meanWorst)
            ? 1000 / meanWorst : 0;
    }

    internal static (double AvgFps, double Low1Fps, int Frames) Summarize(
        IReadOnlyList<double> frameTimesMs, double warmupMs = 0)
    {
        // Frametime inválido (NaN/∞/zero/negativo, ex.: frequência de
        // timestamp zerada) é descartado antes das contas: um NaN zerava
        // a média mantendo o 1% low, um negativo inflava o FPS.
        double[] valid = (frameTimesMs ?? Array.Empty<double>())
            .Where(x => double.IsFinite(x) && x > 0).ToArray();
        // Aquecimento: os primeiros frametimes (primeiro uso de
        // shaders/texturas, subida de clock) contaminam justamente a
        // cauda que o 1% low mede. Só descarta se sobrar medição de
        // verdade depois dele; passada curta usa tudo.
        if (warmupMs > 0 && double.IsFinite(warmupMs))
        {
            double accumulated = 0;
            int skip = 0;
            while (skip < valid.Length && accumulated < warmupMs)
                accumulated += valid[skip++];
            if (valid.Length - skip >= 100)
                valid = valid[skip..];
        }
        double secs = valid.Sum() / 1000;
        return (secs > 0 && double.IsFinite(secs) ? valid.Length / secs : 0,
                Low1Fps(valid),
                valid.Length);
    }
}
