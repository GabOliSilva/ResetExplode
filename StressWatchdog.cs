using System.Diagnostics;

namespace ResetExplode;

/// <summary>
/// Watchdog de silêncio da supervisão do stress: se a thread da
/// janela travar (driver de sensor lento, paging do próprio stress
/// de RAM, GC), o tick de 1 s para e com ele a parada térmica, a
/// duração e o botão PARAR — a carga seguiria sem supervisão por
/// tempo indeterminado. Este timer roda fora da janela, não toca
/// interface nem sensores e só sinaliza a parada das cargas; o
/// motivo fica guardado para o tick finalizar quando a janela
/// voltar. Se ela nunca voltar, a carga já parou.
///
/// Armar, desarmar e disparar passam pela mesma trava: sem isso, um
/// disparo da sessão antiga podia cair no meio do rearme e gravar
/// "disparado"/motivo na sessão nova (que nasceria abortada sem ter
/// travado) ou sinalizar a carga nova antes da hora. O abort só
/// sinaliza parada (flag/cancelamento, sem esperar), então rodar
/// dentro da trava não segura a janela; e se o próprio abort
/// rearmar/desarmar na mesma thread, a geração muda e o disparo
/// velho não grava nada na sessão nova.
/// </summary>
internal sealed class StressWatchdog : IDisposable
{
    /// <summary>Silêncio máximo da supervisão antes de abortar.
    /// Tick de 1 s + carência de sensor de 5 s já toleram atraso;
    /// 10 s evita falso positivo sob paging e limita a carga sem
    /// supervisão a ~10 s além da última leitura.</summary>
    internal static readonly TimeSpan SilenceLimit = TimeSpan.FromSeconds(10);

    internal const string AbortReason =
        "ABORTADO: a janela parou de responder e a supervisão do stress " +
        "ficou sem rodar; a carga foi interrompida por segurança";

    private readonly Timer _timer;
    private readonly object _gate = new();
    private Action? _abort;
    private long _lastHeartbeat;
    private bool _armed;
    private bool _fired;
    private int _generation;
    private string? _pendingReason;

    internal StressWatchdog()
    {
        _timer = new Timer(_ => Check(Stopwatch.GetTimestamp()),
                           null, Timeout.Infinite, Timeout.Infinite);
    }

    /// <summary>Regra pura: dispara só armado, ainda não disparado e
    /// com silêncio maior ou igual ao limite (carimbo regressivo
    /// nunca dispara).</summary>
    internal static bool ShouldFire(bool armed, bool fired, long lastHeartbeat,
                                    long nowTimestamp, TimeSpan limit) =>
        armed && !fired && lastHeartbeat > 0 && nowTimestamp >= lastHeartbeat &&
        Stopwatch.GetElapsedTime(lastHeartbeat, nowTimestamp) >= limit;

    internal void Arm(Action abort)
    {
        lock (_gate)
        {
            _generation++;
            _abort = abort;
            _pendingReason = null;
            _fired = false;
            Heartbeat();
            _armed = true;
        }
        _timer.Change(TimeSpan.FromMilliseconds(500), TimeSpan.FromMilliseconds(500));
    }

    internal void Disarm()
    {
        lock (_gate)
        {
            _armed = false;
            _generation++;
        }
        _timer.Change(Timeout.Infinite, Timeout.Infinite);
    }

    /// <summary>Prova de que a supervisão rodou (chamar depois dela,
    /// não no início do tick).</summary>
    internal void Heartbeat() =>
        Interlocked.Exchange(ref _lastHeartbeat, Stopwatch.GetTimestamp());

    /// <summary>Motivo do disparo ainda não consumido pela janela.</summary>
    internal string? TakePendingReason()
    {
        lock (_gate)
        {
            string? reason = _pendingReason;
            _pendingReason = null;
            return reason;
        }
    }

    internal bool Fired
    {
        get { lock (_gate) return _fired; }
    }

    /// <summary>Verificação (timer ou teste com relógio falso).</summary>
    internal void Check(long nowTimestamp)
    {
        try
        {
            bool firedNow = false;
            lock (_gate)
            {
                if (!ShouldFire(_armed, _fired,
                                Interlocked.Read(ref _lastHeartbeat),
                                nowTimestamp, SilenceLimit))
                    return;
                int generation = _generation;
                try
                {
                    _abort?.Invoke();
                }
                catch (Exception ex)
                {
                    // Falha ao sinalizar não marca como disparado: o
                    // próximo callback tenta de novo. Nada é gravado,
                    // então uma sessão rearmada durante a falha não
                    // herda estado da antiga.
                    AppLog.Error("stress",
                        "Watchdog não conseguiu sinalizar a parada do stress; tentando de novo.", ex);
                    return;
                }
                // O abort rearmou/desarmou (mesma thread): este
                // disparo era da sessão velha e não grava na nova.
                if (generation != _generation) return;
                _fired = true;
                _pendingReason = AbortReason;
                firedNow = true;
            }
            if (firedNow) AppLog.Error("stress", AbortReason + ".");
        }
        catch (Exception ex)
        {
            // O watchdog nunca morre em silêncio.
            AppLog.Error("stress", "Falha na verificação do watchdog do stress.", ex);
        }
    }

    public void Dispose()
    {
        Disarm();
        _timer.Dispose();
    }
}
