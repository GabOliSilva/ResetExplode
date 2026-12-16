namespace ResetExplode;

/// <summary>Decisão ao clicar num teste: iniciar, cancelar o próprio ou bloquear.</summary>
internal enum BenchStartDecision
{
    Start,
    CancelOwn,
    Blocked,
}

/// <summary>Dono atual do canal compartilhado de benchmarks de jogo/disco.</summary>
internal enum GameBenchOwner
{
    None,
    Gpu,
    Rt,
    Sim,
    Mem,
    Disk,
    DiskScan,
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

    /// <summary>
    /// Benchmarks de jogo/disco compartilham um canal só: clicar no dono
    /// cancela o dono; clicar em outro com o canal ocupado bloqueia — nunca
    /// cancela o teste alheio anunciando o próprio nome.
    /// </summary>
    internal static BenchStartDecision DecideGameBench(
        GameBenchOwner self, GameBenchOwner current,
        bool otherHeavyRunning, bool stressRunning) =>
        current != GameBenchOwner.None && current == self
            ? BenchStartDecision.CancelOwn
        : current != GameBenchOwner.None || otherHeavyRunning || stressRunning
            ? BenchStartDecision.Blocked
        : BenchStartDecision.Start;

    /// <summary>
    /// O stress também não começa por cima de benchmark, OC ou rede: a
    /// supervisão térmica pausa durante a cena de GPU e a medição do
    /// outro teste seria contaminada. O inverso já era bloqueado.
    /// </summary>
    internal static bool StressStartBlocked(
        bool anyBenchRunning, bool ocRunning, bool netRunning) =>
        anyBenchRunning || ocRunning || netRunning;

    /// <summary>
    /// Carga da verificação de estabilidade que não encerrou no prazo
    /// continua contando como OC rodando: liberar as guardas deixava
    /// outro teste começar por cima de carga órfã sem supervisão, e a
    /// proibição era só textual. Só reabrir o programa limpa o estado.
    /// </summary>
    internal static bool OcStillRunningAfterStop(bool ocStopped) => !ocStopped;

    /// <summary>Há algum teste pesado rodando que impeça começar outro?</summary>
    internal static bool IsBlocked(bool anyBenchRunning, bool stressRunning) =>
        anyBenchRunning || stressRunning;
}
