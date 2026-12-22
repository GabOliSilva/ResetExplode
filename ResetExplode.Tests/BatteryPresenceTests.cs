using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Sinal rigoroso de presença de bateria (S15 #31 / D-S15-1): a
/// pílula dos Ajustes só afirma o desktop PROVADO. Leitura
/// inconclusiva (0 baterias com falha nas duas fontes) não prova
/// desktop nem apaga um sinal já provado — WMI falhando não
/// transforma notebook em PC de mesa.
/// </summary>
public sealed class BatteryPresenceTests
{
    [Fact]
    public void Pilula_SoDesktopProvadoTemTexto()
    {
        Assert.Equal("Sem bateria", BatteryInfo.SettingsBatteryPillText(BatteryPresence.Desktop));
        Assert.Null(BatteryInfo.SettingsBatteryPillText(BatteryPresence.Present));
        Assert.Null(BatteryInfo.SettingsBatteryPillText(BatteryPresence.Unknown));
    }

    [Fact]
    public void NotePresence_InconclusivaNaoProvaNemApaga()
    {
        // Sequência única de propósito: o cache é compartilhado e a
        // régua é monotônica — inconclusiva nunca sobrescreve provado.
        BatteryInfo.NotePresence(0, readFailed: true);
        Assert.NotEqual(BatteryPresence.Desktop, BatteryInfo.Presence);
        BatteryInfo.NotePresence(2, readFailed: false);
        Assert.Equal(BatteryPresence.Present, BatteryInfo.Presence);
        BatteryInfo.NotePresence(0, readFailed: true);
        Assert.Equal(BatteryPresence.Present, BatteryInfo.Presence);
        BatteryInfo.NotePresence(0, readFailed: false);
        Assert.Equal(BatteryPresence.Desktop, BatteryInfo.Presence);
    }
}
