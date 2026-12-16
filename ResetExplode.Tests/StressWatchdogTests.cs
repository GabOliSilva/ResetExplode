using System.Diagnostics;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>Watchdog de silêncio da supervisão: relógio falso, sem carga real.</summary>
public sealed class StressWatchdogTests
{
    private static long Sec(double s) => (long)(s * Stopwatch.Frequency);

    [Fact]
    public void ShouldFire_Fronteiras()
    {
        long now = Sec(1000);
        Assert.False(StressWatchdog.ShouldFire(true, false, now - Sec(9.9), now, StressWatchdog.SilenceLimit));
        Assert.True(StressWatchdog.ShouldFire(true, false, now - Sec(10), now, StressWatchdog.SilenceLimit));
        Assert.False(StressWatchdog.ShouldFire(false, false, now - Sec(60), now, StressWatchdog.SilenceLimit));
        Assert.False(StressWatchdog.ShouldFire(true, true, now - Sec(60), now, StressWatchdog.SilenceLimit));
        Assert.False(StressWatchdog.ShouldFire(true, false, 0, now, StressWatchdog.SilenceLimit));
        Assert.False(StressWatchdog.ShouldFire(true, false, now + Sec(60), now, StressWatchdog.SilenceLimit));
    }

    [Fact]
    public void Check_DisparaUmaVezEGuardaMotivo()
    {
        using var watchdog = new StressWatchdog();
        int aborts = 0;
        watchdog.Arm(() => aborts++);
        long later = Stopwatch.GetTimestamp() + Sec(11);
        watchdog.Check(later);
        watchdog.Check(later + Sec(11));
        Assert.Equal(1, aborts);
        Assert.True(watchdog.Fired);
        Assert.Equal(StressWatchdog.AbortReason, watchdog.TakePendingReason());
        Assert.Null(watchdog.TakePendingReason());
    }

    [Fact]
    public void Check_HeartbeatRecenteNaoDisparaEDesarmadoTambemNao()
    {
        using var watchdog = new StressWatchdog();
        int aborts = 0;
        watchdog.Arm(() => aborts++);
        watchdog.Check(Stopwatch.GetTimestamp() + Sec(5));
        Assert.Equal(0, aborts);
        watchdog.Disarm();
        watchdog.Check(Stopwatch.GetTimestamp() + Sec(60));
        Assert.Equal(0, aborts);
    }

    [Fact]
    public void Check_FalhaNoAbortPermiteTentarDeNovo()
    {
        using var watchdog = new StressWatchdog();
        int attempts = 0;
        watchdog.Arm(() => { if (++attempts == 1) throw new InvalidOperationException("x"); });
        long later = Stopwatch.GetTimestamp() + Sec(11);
        watchdog.Check(later);
        Assert.False(watchdog.Fired);
        watchdog.Check(later);
        Assert.Equal(2, attempts);
        Assert.True(watchdog.Fired);
    }

    [Fact]
    public void Check_RearmeDuranteAbort_NaoGravaNaSessaoNova()
    {
        // Sessão nova armada durante o disparo da antiga (janela voltou
        // e um novo stress começou): o disparo velho não pode marcar a
        // nova como disparada nem deixar motivo pendente para ela.
        using var watchdog = new StressWatchdog();
        int abortsNovos = 0;
        watchdog.Arm(() => watchdog.Arm(() => abortsNovos++));
        watchdog.Check(Stopwatch.GetTimestamp() + Sec(11));
        Assert.False(watchdog.Fired);
        Assert.Null(watchdog.TakePendingReason());
        // E a sessão nova ainda dispara por conta própria se travar.
        watchdog.Check(Stopwatch.GetTimestamp() + Sec(11));
        Assert.Equal(1, abortsNovos);
        Assert.True(watchdog.Fired);
        Assert.Equal(StressWatchdog.AbortReason, watchdog.TakePendingReason());
    }

    [Fact]
    public void SignalStop_SemRodarEIdempotente()
    {
        using var stress = new StressTester();
        stress.SignalStop();
        stress.SignalStop();
        var burn = new GpuBurn();
        burn.SignalStop();
        Assert.True(burn.Stop());
    }
}
