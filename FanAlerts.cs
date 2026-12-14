namespace ResetExplode;

/// <summary>Alerta de ventoinha da GPU parada sob carga.</summary>
internal sealed record FanAlert(double GpuLoad, double GpuTemperature, double? CommandPercent);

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
        return new FanAlert(
            gpuLoad is double l && double.IsFinite(l) ? l : 0,
            gpuTemperature is double t && double.IsFinite(t) ? t : 0,
            commanded ? commandPercent : null);
    }

    internal void Reset()
    {
        _since = null;
        _alerted = false;
    }

    internal static string Describe(FanAlert alert) =>
        "A ventoinha da GPU está a 0 rpm sob carga " +
        $"(GPU {alert.GpuLoad:0}% a {alert.GpuTemperature:0} °C" +
        (alert.CommandPercent is { } cmd ? $", comando de {cmd:0}%" : "") +
        $") há pelo menos {SustainedFor.TotalSeconds:0} s. " +
        "Verifique se a ventoinha gira, poeira e o conector de alimentação " +
        "da placa; se houver cheiro de queimado ou cliques repetidos da " +
        "fonte, desligue e não insista em religar sob carga.";
}
