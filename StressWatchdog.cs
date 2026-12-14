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
    private Action? _abort;
    private long _lastHeartbeat;
    private int _armed;
    private int _fired;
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
        Interlocked.Increment(ref _generation);
        Volatile.Write(ref _abort, abort);
        Volatile.Write(ref _pendingReason, null);
        Interlocked.Exchange(ref _fired, 0);
        Heartbeat();
        Volatile.Write(ref _armed, 1);
        _timer.Change(TimeSpan.FromMilliseconds(500), TimeSpan.FromMilliseconds(500));
    }

    internal void Disarm()
    {
        Volatile.Write(ref _armed, 0);
        Interlocked.Increment(ref _generation);
        _timer.Change(Timeout.Infinite, Timeout.Infinite);
    }

    /// <summary>Prova de que a supervisão rodou (chamar depois dela,
    /// não no início do tick).</summary>
    internal void Heartbeat() =>
        Interlocked.Exchange(ref _lastHeartbeat, Stopwatch.GetTimestamp());

    /// <summary>Motivo do disparo ainda não consumido pela janela.</summary>
    internal string? TakePendingReason() =>
        Interlocked.Exchange(ref _pendingReason, null);

    internal bool Fired => Volatile.Read(ref _fired) == 1;

    /// <summary>Verificação (timer ou teste com relógio falso).</summary>
    internal void Check(long nowTimestamp)
    {
        try
        {
            int generation = Volatile.Read(ref _generation);
            if (!ShouldFire(Volatile.Read(ref _armed) == 1, Fired,
                            Interlocked.Read(ref _lastHeartbeat),
                            nowTimestamp, SilenceLimit))
                return;
            if (generation != Volatile.Read(ref _generation)) return;
            if (Interlocked.CompareExchange(ref _fired, 1, 0) != 0) return;
            try
            {
                Volatile.Read(ref _abort)?.Invoke();
            }
            catch (Exception ex)
            {
                // Falha ao sinalizar não marca como disparado: o
                // próximo callback tenta de novo.
                Interlocked.Exchange(ref _fired, 0);
                AppLog.Error("stress",
                    "Watchdog não conseguiu sinalizar a parada do stress; tentando de novo.", ex);
                return;
            }
            Volatile.Write(ref _pendingReason, AbortReason);
            AppLog.Error("stress", AbortReason + ".");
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
