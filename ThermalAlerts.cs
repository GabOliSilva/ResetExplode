namespace ResetExplode;

/// <summary>Alerta de temperatura sustentada de um componente.</summary>
public sealed record ThermalAlert(string Component, double Temperature, double Threshold);

/// <summary>
/// Alerta térmico sem spam: só avisa quando CPU ou GPU ficam acima do
/// limiar por pelo menos 30 segundos seguidos, uma vez por episódio (a
/// temperatura precisa cair 5 °C abaixo do limiar para rearmar) e no
/// máximo uma vez a cada 15 minutos por componente. Leitura ausente ou
/// implausível zera a contagem. Sem UI e sem hardware: recebe as
/// temperaturas já lidas e o instante atual.
/// </summary>
public sealed class ThermalAlertTracker
{
    public const double CpuThreshold = 95;
    public const double GpuThreshold = 88;
    public static readonly TimeSpan SustainedFor = TimeSpan.FromSeconds(30);
    public static readonly TimeSpan Cooldown = TimeSpan.FromMinutes(15);
    public const double Hysteresis = 5;

    private sealed class State
    {
        public DateTimeOffset? Since;
        public bool Alerted;
        public DateTimeOffset? LastAlert;
    }

    private readonly State _cpu = new();
    private readonly State _gpu = new();

    /// <summary>Alertas disparados neste instante (0, 1 ou 2).</summary>
    public IReadOnlyList<ThermalAlert> Evaluate(
        double? cpuTemperature, double? gpuTemperature, DateTimeOffset now)
    {
        var alerts = new List<ThermalAlert>();
        if (Check(_cpu, "CPU", cpuTemperature, CpuThreshold, now) is { } cpu)
            alerts.Add(cpu);
        if (Check(_gpu, "GPU", gpuTemperature, GpuThreshold, now) is { } gpu)
            alerts.Add(gpu);
        return alerts;
    }

    /// <summary>Zera episódios (ex.: durante benchmark/stress, calor é esperado).</summary>
    public void Reset()
    {
        _cpu.Since = null; _cpu.Alerted = false;
        _gpu.Since = null; _gpu.Alerted = false;
    }

    private static ThermalAlert? Check(
        State state, string component, double? temperature, double threshold, DateTimeOffset now)
    {
        if (temperature is not double temp || !double.IsFinite(temp) || temp <= 0 || temp > 130)
        {
            state.Since = null;
            return null;
        }
        if (temp < threshold - Hysteresis)
        {
            state.Since = null;
            state.Alerted = false;
            return null;
        }
        if (temp < threshold)
        {
            // Esfriou abaixo do limiar, mas ainda não rearmou: a contagem
            // de sustentação recomeça se voltar a subir.
            state.Since = null;
            return null;
        }
        state.Since ??= now;
        if (state.Alerted || now - state.Since.Value < SustainedFor) return null;
        if (state.LastAlert is { } last && now - last < Cooldown) return null;
        state.Alerted = true;
        state.LastAlert = now;
        return new ThermalAlert(component, temp, threshold);
    }

    /// <summary>Texto do aviso (toast e histórico).
    /// MF-ANCORA-ROTULO-GENERICO (E1-03): os limiares 95/88 °C sao a
    /// faixa de referencia geral da casa, nao o limite oficial do
    /// modelo — o texto diz isso, para o numero nao se apresentar
    /// como especificacao do fabricante ate a tabela por modelo
    /// (MF-ANCORA-TABELA-TJMAX) e os limiares NVML existirem.</summary>
    internal static string Describe(ThermalAlert alert) =>
        $"{alert.Component} a {alert.Temperature:0} °C há pelo menos " +
        $"{SustainedFor.TotalSeconds:0} s (limiar {alert.Threshold:0} °C da faixa de referência geral, " +
        "não o limite oficial do seu modelo). " +
        "Verifique ventilação, poeira e pasta térmica se isso se repetir.";
}
