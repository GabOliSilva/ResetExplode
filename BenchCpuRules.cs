namespace ResetExplode;

/// <summary>
/// Plano puro do render de CPU do RESET BENCH a partir das tags dos
/// painéis, e o corte do histórico de execuções.
/// </summary>
internal static class BenchCpuRules
{
    internal sealed record Plan(bool RunMulti, bool RunSingle,
        bool Sustained, TimeSpan MinDuration);

    /// <summary>
    /// Modo "mt" roda só multi-core, "st" só single-core, "both" (ou tag
    /// ausente) os dois. Modo desconhecido não roda fase nenhuma —
    /// comportamento atual preservado. Só a tag "10" exata é o modo
    /// sustentado de 10 minutos por fase.
    /// </summary>
    internal static Plan PlanFor(string? modeTag, string? durationTag)
    {
        string mode = modeTag ?? "both";
        bool sustained = durationTag == "10";
        return new Plan(
            RunMulti: mode is "mt" or "both",
            RunSingle: mode is "st" or "both",
            Sustained: sustained,
            MinDuration: sustained ? TimeSpan.FromMinutes(10) : TimeSpan.Zero);
    }

    /// <summary>Mantém só as execuções mais recentes (a lista já vem da mais nova).</summary>
    internal static void Trim<T>(List<T> runs, int keep = 10)
    {
        if (runs.Count > keep) runs.RemoveRange(keep, runs.Count - keep);
    }
}
