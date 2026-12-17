namespace ResetExplode;

/// <summary>Alerta de ventoinha da GPU parada sob carga.</summary>
internal sealed record FanAlert(double? GpuLoad, double? GpuTemperature, double? CommandPercent);

/// <summary>
/// Ventoinha da GPU a 0 rpm quando deveria girar: comando de pelo menos
/// 30%, ou carga de pelo menos 60% com GPU a pelo menos 70 °C, sustentado
/// por 30 s. RPM ausente (sensor não expõe) nunca alerta; 0 rpm em
/// repouso é modo semi-passivo legítimo e também não alerta. Um aviso
/// por episódio, rearma quando a ventoinha volta a girar ou a condição
/// some, e no máximo um a cada 30 minutos. Só lê sensores já expostos:
/// nunca comanda ventoinha nem clock. Sem UI e sem hardware.
/// </summary>
internal sealed class FanAlertTracker
{
    internal const double MinCommandPercent = 30;
    internal const double MinLoadPercent = 60;
    internal const double MinTemperature = 70;
    internal static readonly TimeSpan SustainedFor = TimeSpan.FromSeconds(30);
    internal static readonly TimeSpan Cooldown = TimeSpan.FromMinutes(30);

    private DateTimeOffset? _since;
    private bool _alerted;
    private DateTimeOffset? _lastAlert;

    internal FanAlert? Evaluate(
        double? fanRpm, double? commandPercent,
        double? gpuLoad, double? gpuTemperature, DateTimeOffset now)
    {
        bool stopped = fanRpm is double rpm && double.IsFinite(rpm) && rpm <= 0;
        bool commanded = commandPercent is double cmd && double.IsFinite(cmd) &&
                         cmd >= MinCommandPercent && cmd <= 100;
        bool underLoad = gpuLoad is double load && double.IsFinite(load) &&
                         load >= MinLoadPercent && load <= 100 &&
                         gpuTemperature is double temp && double.IsFinite(temp) &&
                         temp >= MinTemperature && temp <= 130;
        if (!stopped || !(commanded || underLoad))
        {
            _since = null;
            _alerted = false;
            return null;
        }
        _since ??= now;
        if (_alerted || now - _since.Value < SustainedFor) return null;
        if (_lastAlert is { } last && now - last < Cooldown) return null;
        _alerted = true;
        _lastAlert = now;
        // Sem leitura (ou fora da faixa) fica null: inventar 0% a 0 °C
        // no alerta e no histórico gravava medição que não houve.
        return new FanAlert(
            gpuLoad is double l && double.IsFinite(l) && l is >= 0 and <= 100 ? l : null,
            gpuTemperature is double t && double.IsFinite(t) && t is >= 0 and <= 130 ? t : null,
            commanded ? commandPercent : null);
    }

    internal void Reset()
    {
        _since = null;
        _alerted = false;
    }

    internal static string Describe(FanAlert alert)
    {
        var parts = new List<string>();
        if (alert.GpuLoad is { } load) parts.Add($"GPU {load:0}%");
        if (alert.GpuTemperature is { } temp) parts.Add($"{temp:0} °C");
        if (alert.CommandPercent is { } cmd) parts.Add($"comando de {cmd:0}%");
        string detail = parts.Count > 0
            ? " (" + string.Join(" a ", parts.Take(2)) +
              (parts.Count > 2 ? ", " + parts[2] : "") + ")"
            : "";
        return "A ventoinha da GPU está a 0 rpm sob carga" + detail +
        $" há pelo menos {SustainedFor.TotalSeconds:0} s. " +
        "Verifique se a ventoinha gira, poeira e o conector de alimentação " +
        "da placa; se houver cheiro de queimado ou cliques repetidos da " +
        "fonte, desligue e não insista em religar sob carga.";
    }
}

/// <summary>Alerta de ventoinha da placa-mãe parada (1 = primeira, 2 = segunda).</summary>
internal sealed record BoardFanAlert(int FanIndex, bool NeverSpun);

/// <summary>
/// Ventoinha da placa-mãe a 0 rpm sustentado por 60 s. Header vazio
/// também lê 0 rpm, então há duas vias: ventoinha que já girou nesta
/// sessão e parou alerta sempre; ventoinha que nunca girou só alerta
/// com a sentinela ligada (opt-in de quem sabe o que está plugado) e o
/// texto manda conferir qual ventoinha é. Sensor ausente nunca alerta.
/// Um aviso por episódio e por ventoinha, cooldown de 30 minutos.
/// Só lê sensores já expostos: nunca comanda ventoinha.
/// </summary>
internal sealed class BoardFanAlertTracker
{
    internal static readonly TimeSpan SustainedFor = TimeSpan.FromSeconds(60);
    internal static readonly TimeSpan Cooldown = TimeSpan.FromMinutes(30);

    private sealed class FanState
    {
        internal bool SeenSpinning;
        internal DateTimeOffset? Since;
        internal bool Alerted;
        internal DateTimeOffset? LastAlert;
    }

    private readonly FanState[] _fans = { new(), new() };

    internal List<BoardFanAlert> Evaluate(double? fan1Rpm, double? fan2Rpm,
        bool allowNeverSpun, DateTimeOffset now)
    {
        var alerts = new List<BoardFanAlert>();
        EvaluateOne(0, fan1Rpm, allowNeverSpun, now, alerts);
        EvaluateOne(1, fan2Rpm, allowNeverSpun, now, alerts);
        return alerts;
    }

    private void EvaluateOne(int index, double? rpm, bool allowNeverSpun,
        DateTimeOffset now, List<BoardFanAlert> alerts)
    {
        FanState state = _fans[index];
        if (rpm is double value && double.IsFinite(value) && value > 0)
        {
            state.SeenSpinning = true;
            state.Since = null;
            state.Alerted = false;
            return;
        }
        bool stopped = rpm is double stoppedValue &&
            double.IsFinite(stoppedValue) && stoppedValue <= 0;
        if (!stopped || (!state.SeenSpinning && !allowNeverSpun))
        {
            state.Since = null;
            state.Alerted = false;
            return;
        }
        state.Since ??= now;
        if (state.Alerted || now - state.Since.Value < SustainedFor) return;
        if (state.LastAlert is { } last && now - last < Cooldown) return;
        state.Alerted = true;
        state.LastAlert = now;
        alerts.Add(new BoardFanAlert(index + 1, NeverSpun: !state.SeenSpinning));
    }

    internal void Reset()
    {
        foreach (FanState state in _fans)
        {
            state.Since = null;
            state.Alerted = false;
        }
    }

    internal static string Describe(BoardFanAlert alert) =>
        $"A ventoinha {alert.FanIndex} da placa-mãe está a 0 rpm há pelo " +
        $"menos {SustainedFor.TotalSeconds:0} s" +
        (alert.NeverSpun
            ? " e não girou desde que o programa abriu. Confira qual " +
              "ventoinha é essa: pode ser header vazio, ventoinha " +
              "desconectada ou morta. "
            : ", depois de já ter girado nesta sessão. ") +
        "Verifique se ela gira, o conector na placa e poeira; ventoinha " +
        "exaustora parada esquenta o gabinete inteiro sob carga.";
}
