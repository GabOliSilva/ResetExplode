namespace ResetExplode;

/// <summary>Decisão ao clicar num teste: iniciar, cancelar o próprio ou bloquear.</summary>
internal enum BenchStartDecision
{
    Start,
    CancelOwn,
    Blocked,
}

/// <summary>
/// Exclusão mútua dos testes pesados: um benchmark/stress por vez, para a
/// medição não ser contaminada. Sem UI: a janela informa o estado e age.
/// </summary>
internal static class BenchGuardRules
{
    /// <summary>
    /// O próprio teste rodando tem precedência (o clique cancela); outro
    /// benchmark ou o stress rodando bloqueia o início.
    /// </summary>
    internal static BenchStartDecision Decide(
        bool ownRunning, bool otherBenchRunning, bool stressRunning) =>
        ownRunning ? BenchStartDecision.CancelOwn
        : otherBenchRunning || stressRunning ? BenchStartDecision.Blocked
        : BenchStartDecision.Start;

    /// <summary>Há algum teste pesado rodando que impeça começar outro?</summary>
    internal static bool IsBlocked(bool anyBenchRunning, bool stressRunning) =>
        anyBenchRunning || stressRunning;
}
