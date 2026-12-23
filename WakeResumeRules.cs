using Microsoft.Win32;

namespace ResetExplode;

/// <summary>
/// Sinal de retomada do sistema (sono/hibernação/bloqueio de sessão),
/// já traduzido dos eventos do Windows para um vocabulário próprio:
/// a decisão de reler os sensores é pura e testável, e a janela só
/// adapta o evento bruto para este sinal (MF-SONO-RETOMADA-SENSORES,
/// estudo E2-18 da Etapa 2 e item 1 da reanálise fina de 2026-12-23).
/// </summary>
public enum WakeSignal
{
    None,
    Resume,
    Suspend,
    SessionUnlock,
    SessionLogon,
    ConsoleConnect,
    RemoteConnect,
    Other,
}

/// <summary>
/// Regras da retomada: depois de dormir/hibernar ou de bloquear e
/// voltar, o driver de sensores pode devolver cache congelado sem
/// exceção — a leitura ao vivo precisa de um empurrão imediato em vez
/// de esperar o próximo tick e confiar no frescor. Suspender NÃO
/// pede leitura (o sistema está saindo); sinais de retomada que
/// chegam juntos (Resume + desbloqueio) contam como um só.
/// </summary>
public static class WakeResumeRules
{
    /// <summary>Janela de coalescência: Resume, desbloqueio e logon
    /// da mesma retomada chegam em rajada; uma leitura imediata basta.</summary>
    public static readonly TimeSpan DebounceWindow = TimeSpan.FromSeconds(10);

    public static WakeSignal FromPowerMode(PowerModes mode) => mode switch
    {
        PowerModes.Resume => WakeSignal.Resume,
        PowerModes.Suspend => WakeSignal.Suspend,
        _ => WakeSignal.Other,
    };

    public static WakeSignal FromSessionReason(SessionSwitchReason reason) => reason switch
    {
        SessionSwitchReason.SessionUnlock => WakeSignal.SessionUnlock,
        SessionSwitchReason.SessionLogon => WakeSignal.SessionLogon,
        SessionSwitchReason.ConsoleConnect => WakeSignal.ConsoleConnect,
        SessionSwitchReason.RemoteConnect => WakeSignal.RemoteConnect,
        _ => WakeSignal.Other,
    };

    /// <summary>Só retomada de verdade pede leitura imediata:
    /// suspender, travar a sessão ou trocar de usuário, não.</summary>
    public static bool ShouldRefresh(WakeSignal signal) => signal is
        WakeSignal.Resume or WakeSignal.SessionUnlock or WakeSignal.SessionLogon
        or WakeSignal.ConsoleConnect or WakeSignal.RemoteConnect;

    /// <summary>Sinal repetido dentro da janela é a mesma retomada.
    /// Sem leitura anterior (MinValue) nunca é duplicado; relógio que
    /// anda para trás também não (na dúvida, lê de novo).</summary>
    public static bool IsDuplicate(DateTimeOffset lastRefresh, DateTimeOffset now) =>
        lastRefresh != DateTimeOffset.MinValue && now >= lastRefresh &&
        now - lastRefresh < DebounceWindow;
}
