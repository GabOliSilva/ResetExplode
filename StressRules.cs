using System.Diagnostics;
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

    /// <summary>Teto de segurança da duração (decisão C-21): o teste para sozinho em até 10 minutos; duração válida é de 1 a 10 minutos.</summary>
    internal const double MaxMinutes = 10;

    /// <summary>Limites na cultura do usuário (vírgula decimal no pt-BR); NaN/infinito não passam.</summary>
    internal static Input Validate(string? cpuLimitText, string? gpuLimitText, string? durationText,
                                   bool gpuEnabled, CultureInfo culture)
    {
        if (!TryFinite(cpuLimitText, culture, out double cpuLimit) || cpuLimit < 40 || cpuLimit > 110)
            return new Input("Limite da CPU deve estar entre 40 e 110 °C.", 0, 0, 0);
        double gpuLimit = 0;
        if (gpuEnabled && (!TryFinite(gpuLimitText, culture, out gpuLimit) || gpuLimit < 40 || gpuLimit > 100))
            return new Input("Limite da GPU deve estar entre 40 e 100 °C.", 0, 0, 0);
        if (!TryFinite(durationText, culture, out double minutes))
            return new Input("Duração inválida.", 0, 0, 0);
        if (minutes <= 0 || minutes > MaxMinutes)
            return new Input("Duração deve estar entre 1 e 10 minutos (teto de segurança do teste).", 0, 0, 0);
        return new Input(null, cpuLimit, gpuLimit, minutes);
    }

    private static bool TryFinite(string? text, CultureInfo culture, out double value) =>
        double.TryParse(text, NumberStyles.Float, culture, out value) && double.IsFinite(value);

    /// <summary>
    /// Motivo para parar agora, ou null para continuar. A ordem importa:
    /// temperatura da CPU, temperatura da GPU, erros de memória, GPU parada, tempo.
    /// </summary>
    /// <summary>Tempo sem leitura de um sensor que existia no início
    /// antes de abortar: supervisão perdida não é teste seguro.
    /// Medido em relógio monotônico, não em ticks: tick atrasado ou
    /// coalescido sob carga não estica a carência além do nominal.</summary>
    internal static readonly TimeSpan SensorMissingGrace = TimeSpan.FromSeconds(5);

    /// <summary>
    /// Leitura que a supervisão pode usar: se a atualização dos sensores
    /// falhou, o valor guardado é velho e conta como ausência — sensor
    /// congelado abaixo do limite não pode segurar o teste para sempre.
    /// </summary>
    internal static float? EffectiveTemp(float? temp, bool refreshFailed) =>
        refreshFailed ? null : temp;

    /// <summary>
    /// Tempo decorrido por relógio monotônico (Stopwatch): ajuste de
    /// hora, sincronização ou troca de fuso durante o teste não
    /// encerra antes nem prorroga a carga além do configurado.
    /// Carimbo regressivo (não deveria ocorrer) vira zero, nunca
    /// duração negativa no painel/histórico.
    /// </summary>
    internal static TimeSpan ElapsedSince(long startTimestamp, long nowTimestamp)
    {
        if (nowTimestamp <= startTimestamp) return TimeSpan.Zero;
        return Stopwatch.GetElapsedTime(startTimestamp, nowTimestamp);
    }

    internal static string? StopReason(bool cpuRunning, float? cpuTemp, double cpuLimit,
                                       bool gpuRunning, float? gpuTemp, double gpuLimit,
                                       long memoryErrors, bool burnRunning, string? burnError,
                                       TimeSpan duration, TimeSpan elapsed,
                                       TimeSpan cpuSensorMissing = default,
                                       TimeSpan gpuSensorMissing = default,
                                       bool ramAllocationFailed = false)
    {
        if (cpuRunning && cpuTemp >= cpuLimit)
            return $"ABORTADO: CPU a {cpuTemp:0.#} °C atingiu o limite de {cpuLimit:0} °C";
        if (gpuRunning && gpuTemp >= gpuLimit)
            return $"ABORTADO: GPU a {gpuTemp:0.#} °C atingiu o limite de {gpuLimit:0} °C";
        // Sensor que existia no início e sumiu além da carência: sem
        // leitura não há como garantir o limite térmico. Quem começou
        // sem sensor confirmou o aviso e não entra aqui (ticks ficam 0).
        if (cpuRunning && cpuTemp == null &&
            cpuSensorMissing >= SensorMissingGrace)
            return "ABORTADO: sensor de temperatura da CPU parou de responder; " +
                   "sem leitura não é seguro continuar";
        if (gpuRunning && gpuTemp == null &&
            gpuSensorMissing >= SensorMissingGrace)
            return "ABORTADO: sensor de temperatura da GPU parou de responder; " +
                   "sem leitura não é seguro continuar";
        if (ramAllocationFailed)
            return "ABORTADO: a RAM pedida não conseguiu alocar nenhum bloco; " +
                   "o teste de memória não rodou";
        if (memoryErrors > 0)
            return $"ABORTADO: {PluralText.Count(memoryErrors, "erro", "erros")} de memória {(memoryErrors == 1 ? "detectado" : "detectados")}";
        if (gpuRunning && !burnRunning)
            return burnError != null ? $"ABORTADO: falha na GPU ({burnError})"
                                     : "Janela da GPU fechada pelo usuário";
        if (duration > TimeSpan.Zero && elapsed >= duration)
            return "Concluído (tempo esgotado)";
        return null;
    }
}

/// <summary>
/// Estado da supervisão térmica: quais sensores já foram vistos e há
/// quanto tempo (monotônico) cada um está sem leitura. Só conta
/// ausência de sensor visto no início ou que apareceu durante o
/// teste; quem começou sem sensor confirmou o aviso e não aborta
/// por ausência. Leitura que volta zera a contagem.
/// </summary>
internal sealed class StressSupervisor
{
    private bool _cpuSeen, _gpuSeen;
    private long? _cpuMissingSince, _gpuMissingSince;

    internal void Reset(bool cpuSeen, bool gpuSeen)
    {
        _cpuSeen = cpuSeen;
        _gpuSeen = gpuSeen;
        _cpuMissingSince = _gpuMissingSince = null;
    }

    /// <summary>Observa as leituras efetivas (null = sem leitura ou
    /// leitura velha) e devolve há quanto tempo cada sensor visto
    /// está ausente.</summary>
    internal (TimeSpan CpuMissing, TimeSpan GpuMissing) Observe(
        float? cpuTemp, float? gpuTemp, long nowTimestamp)
    {
        return (ObserveOne(cpuTemp, ref _cpuSeen, ref _cpuMissingSince, nowTimestamp),
                ObserveOne(gpuTemp, ref _gpuSeen, ref _gpuMissingSince, nowTimestamp));
    }

    private static TimeSpan ObserveOne(float? temp, ref bool seen,
                                       ref long? missingSince, long nowTimestamp)
    {
        if (temp != null)
        {
            seen = true;
            missingSince = null;
            return TimeSpan.Zero;
        }
        if (!seen) return TimeSpan.Zero;
        missingSince ??= nowTimestamp;
        return StressRules.ElapsedSince(missingSince.Value, nowTimestamp);
    }
}
