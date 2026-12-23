using Microsoft.Win32;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// MF-SONO-RETOMADA-SENSORES (E2-18 da Etapa 2; item 1 da reanálise
/// fina de 2026-12-23): o programa não assinava NENHUM evento de
/// energia/sessão — depois do sono, da hibernação ou do bloqueio, os
/// sensores podiam voltar congelados (cache do driver, sem exceção)
/// e nada pedia uma leitura nova: a tela seguia com o lote vencido
/// até o frescor expirar, e a sessão em gravação ganhava um buraco
/// sem marca. A guarda prende a decisão pura (WakeResumeRules) e a
/// fiação da janela (assinatura na abertura, desinscrição no
/// fechamento, guarda de janela fechada e marcador da lacuna).
/// </summary>
public sealed class WakeResumeGuardTests
{
    private static string Fonte(string arquivo) => File.ReadAllText(
        Path.Combine(GuardasContencaoTests.RaizPublica(), arquivo));

    [Theory]
    [InlineData(PowerModes.Resume, WakeSignal.Resume)]
    [InlineData(PowerModes.Suspend, WakeSignal.Suspend)]
    [InlineData(PowerModes.StatusChange, WakeSignal.Other)]
    public void PowerMode_ViraSinal(PowerModes mode, WakeSignal esperado) =>
        Assert.Equal(esperado, WakeResumeRules.FromPowerMode(mode));

    [Theory]
    [InlineData(SessionSwitchReason.SessionUnlock, WakeSignal.SessionUnlock)]
    [InlineData(SessionSwitchReason.SessionLogon, WakeSignal.SessionLogon)]
    [InlineData(SessionSwitchReason.ConsoleConnect, WakeSignal.ConsoleConnect)]
    [InlineData(SessionSwitchReason.RemoteConnect, WakeSignal.RemoteConnect)]
    [InlineData(SessionSwitchReason.SessionLock, WakeSignal.Other)]
    [InlineData(SessionSwitchReason.SessionLogoff, WakeSignal.Other)]
    [InlineData(SessionSwitchReason.SessionRemoteControl, WakeSignal.Other)]
    public void SessionReason_ViraSinal(SessionSwitchReason reason, WakeSignal esperado) =>
        Assert.Equal(esperado, WakeResumeRules.FromSessionReason(reason));

    [Theory]
    [InlineData(WakeSignal.Resume, true)]
    [InlineData(WakeSignal.SessionUnlock, true)]
    [InlineData(WakeSignal.SessionLogon, true)]
    [InlineData(WakeSignal.ConsoleConnect, true)]
    [InlineData(WakeSignal.RemoteConnect, true)]
    [InlineData(WakeSignal.Suspend, false)]
    [InlineData(WakeSignal.None, false)]
    [InlineData(WakeSignal.Other, false)]
    public void SoRetomadaPedeLeitura(WakeSignal signal, bool esperado) =>
        Assert.Equal(esperado, WakeResumeRules.ShouldRefresh(signal));

    [Fact]
    public void Duplicado_SoDentroDaJanela()
    {
        DateTimeOffset t0 = new(2026, 12, 23, 12, 0, 0, TimeSpan.FromHours(-3));
        Assert.False(WakeResumeRules.IsDuplicate(DateTimeOffset.MinValue, t0));
        Assert.True(WakeResumeRules.IsDuplicate(t0, t0));
        Assert.True(WakeResumeRules.IsDuplicate(t0, t0 + WakeResumeRules.DebounceWindow - TimeSpan.FromSeconds(1)));
        Assert.False(WakeResumeRules.IsDuplicate(t0, t0 + WakeResumeRules.DebounceWindow));
        Assert.False(WakeResumeRules.IsDuplicate(t0, t0 - TimeSpan.FromMinutes(1)));
    }

    [Fact]
    public void Janela_AssinaEDesinscreveEnergiaESessao()
    {
        string janela = Fonte("MainWindow.xaml.cs");
        Assert.Contains("SystemEvents.PowerModeChanged += OnPowerModeChanged", janela);
        Assert.Contains("SystemEvents.SessionSwitch += OnSessionSwitch", janela);
        Assert.Contains("SystemEvents.PowerModeChanged -= OnPowerModeChanged", janela);
        Assert.Contains("SystemEvents.SessionSwitch -= OnSessionSwitch", janela);
    }

    [Fact]
    public void Retomada_RespeitaJanelaFechadaCoalesceEMarcaLacuna()
    {
        string janela = Fonte("MainWindow.xaml.cs");
        Assert.Contains("WakeResumeRules.ShouldRefresh(signal)", janela);
        Assert.Contains("WakeResumeRules.IsDuplicate(_lastWakeRefresh, now)", janela);
        Assert.Contains("RefreshSensorsAfterWakeAsync", janela);
        // A lacuna do sono entra na sessão em gravação como marcador,
        // pelo mesmo caminho de diário dos marcadores manuais.
        Assert.Contains("_session.Mark(\"Retomada do sistema (sono/bloqueio)\"", janela);
    }
}
