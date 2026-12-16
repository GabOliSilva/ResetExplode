namespace ResetExplode;

/// <summary>
/// Regras puras de falha do verificador de estabilidade de overclock, na
/// ordem de prioridade do loop de stress. Sem UI, sensores nem registro de
/// eventos: a janela coleta as leituras e pergunta se já falhou.
/// Leitura ausente (null) ou NaN nunca dispara uma regra.
/// </summary>
internal static class OcStabilityRules
{
    /// <summary>Limite de segurança da CPU no teste (°C, inclusivo).</summary>
    internal const float CpuLimitC = 95f;
    /// <summary>Limite de segurança da GPU no teste (°C, inclusivo).</summary>
    internal const float GpuLimitC = 88f;

    /// <summary>
    /// Mensagem de falha por erros de hardware do Windows, ou null se
    /// nenhum. Registro ilegível NÃO é "zero erro": sem leitura, o
    /// veredito é inconclusivo, nunca estável.
    /// </summary>
    internal static string? HardwareFailure(HardwareErrors errors) =>
        errors.Total > 0
            ? $"o Windows registrou {PluralText.Count(errors.Whea, \"erro WHEA\", \"erros WHEA\")} e {PluralText.Count(errors.GpuResets, \"reinício\", \"reinícios\")} do driver de vídeo"
            : errors.Error != null
                ? "não foi possível ler o registro de erros do Windows; o resultado é inconclusivo, não estável"
                : null;

    /// <summary>
    /// Primeira falha encontrada, ou null para continuar o teste.
    /// <paramref name="hardwareErrors"/> só vem preenchido quando a janela
    /// fez a leitura periódica do registro de eventos; null = não lido agora.
    /// </summary>
    internal static string? EvaluateFailure(
        bool cpu, bool gpu,
        float? cpuTemp, float? gpuTemp,
        long memoryErrors,
        bool gpuBurnRunning, string? gpuBurnError,
        HardwareErrors? hardwareErrors,
        bool ramAllocationFailed = false,
        TimeSpan cpuSensorMissing = default,
        TimeSpan gpuSensorMissing = default)
    {
        if (cpu && cpuTemp >= CpuLimitC)
            return $"CPU chegou a {cpuTemp:0} °C (limite de segurança {CpuLimitC:0} °C)";
        if (gpu && gpuTemp >= GpuLimitC)
            return $"GPU chegou a {gpuTemp:0} °C (limite de segurança {GpuLimitC:0} °C)";
        // Sensor que existia e sumiu além da carência (inclui leitura
        // velha por atualização falhada): sem leitura não há como
        // garantir o limite, e o veredito é inconclusivo, não estável.
        if (cpu && cpuTemp == null && cpuSensorMissing >= StressRules.SensorMissingGrace)
            return "o sensor de temperatura da CPU parou de responder; " +
                   "o resultado é inconclusivo, não estável";
        if (gpu && gpuTemp == null && gpuSensorMissing >= StressRules.SensorMissingGrace)
            return "o sensor de temperatura da GPU parou de responder; " +
                   "o resultado é inconclusivo, não estável";
        if (cpu && ramAllocationFailed)
            return "a RAM pedida não conseguiu alocar nenhum bloco; " +
                   "o resultado é inconclusivo, não estável";
        if (cpu && memoryErrors > 0)
            return $"{PluralText.Count(memoryErrors, \"erro\", \"erros\")} de memória (RAM/EXPO instável)";
        if (gpu && !gpuBurnRunning)
            return gpuBurnError != null
                ? $"a GPU falhou ({gpuBurnError})"
                : "a janela do teste de GPU foi fechada";
        if (hardwareErrors != null)
            return HardwareFailure(hardwareErrors);
        return null;
    }
}
