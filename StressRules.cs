using System.Globalization;

namespace ResetExplode;

/// <summary>
/// Regras de segurança do teste de estresse: validação dos limites digitados
/// e decisão de parada automática (temperatura, erros de memória, janela da
/// GPU fechada, tempo esgotado), sem interface.
/// </summary>
internal static class StressRules
{
    internal sealed record Input(string? Error, double CpuLimit, double GpuLimit, double Minutes);

    /// <summary>Teto da duração digitada (0 = sem limite): acima disso é erro de digitação, não teste.</summary>
    internal const double MaxMinutes = 1440;

    /// <summary>Limites na cultura do usuário (vírgula decimal no pt-BR); NaN/infinito não passam.</summary>
    internal static Input Validate(string? cpuLimitText, string? gpuLimitText, string? durationText,
                                   bool gpuEnabled, CultureInfo culture)
    {
        if (!TryFinite(cpuLimitText, culture, out double cpuLimit) || cpuLimit < 40 || cpuLimit > 110)
            return new Input("Limite da CPU deve estar entre 40 e 110 °C.", 0, 0, 0);
        double gpuLimit = 0;
        if (gpuEnabled && (!TryFinite(gpuLimitText, culture, out gpuLimit) || gpuLimit < 40 || gpuLimit > 100))
            return new Input("Limite da GPU deve estar entre 40 e 100 °C.", 0, 0, 0);
        if (!TryFinite(durationText, culture, out double minutes) || minutes < 0)
            return new Input("Duração inválida.", 0, 0, 0);
        if (minutes > MaxMinutes)
            return new Input("Duração máxima de 1440 minutos (24 h); 0 = sem limite.", 0, 0, 0);
        return new Input(null, cpuLimit, gpuLimit, minutes);
    }

    private static bool TryFinite(string? text, CultureInfo culture, out double value) =>
        double.TryParse(text, NumberStyles.Float, culture, out value) && double.IsFinite(value);

    /// <summary>
    /// Motivo para parar agora, ou null para continuar. A ordem importa:
    /// temperatura da CPU, temperatura da GPU, erros de memória, GPU parada, tempo.
    /// </summary>
    internal static string? StopReason(bool cpuRunning, float? cpuTemp, double cpuLimit,
                                       bool gpuRunning, float? gpuTemp, double gpuLimit,
                                       long memoryErrors, bool burnRunning, string? burnError,
                                       TimeSpan duration, TimeSpan elapsed)
    {
        if (cpuRunning && cpuTemp >= cpuLimit)
            return $"ABORTADO: CPU a {cpuTemp:0.#} °C atingiu o limite de {cpuLimit:0} °C";
        if (gpuRunning && gpuTemp >= gpuLimit)
            return $"ABORTADO: GPU a {gpuTemp:0.#} °C atingiu o limite de {gpuLimit:0} °C";
        if (memoryErrors > 0)
            return $"ABORTADO: {memoryErrors} erros de memória detectados";
        if (gpuRunning && !burnRunning)
            return burnError != null ? $"ABORTADO: falha na GPU ({burnError})"
                                     : "Janela da GPU fechada pelo usuário";
        if (duration > TimeSpan.Zero && elapsed >= duration)
            return "Concluído (tempo esgotado)";
        return null;
    }
}
