using System.Management;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Sinal rigoroso de presença de bateria (S15 #31 / D-S15-1): a
/// pílula dos Ajustes só afirma o desktop PROVADO. Leitura
/// inconclusiva (0 baterias com falha nas duas fontes) não prova
/// desktop nem apaga um sinal já provado — WMI falhando não
/// transforma notebook em PC de mesa.
/// </summary>
[Collection("BatteryPresenceState")]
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
    public void ClasseInexistente_EhAusenciaProvadaNaoFalha()
    {
        // MF-PILULA-BATERIA-WMI (rodízio de 2026-12-22): no PC de
        // mesa do Gabriel, a BatteryStaticData nem é registrada —
        // "Classe inválida" nas duas leituras contava como FALHA e a
        // pílula "Sem bateria" nunca aparecia.
        Assert.True(BatteryInfo.IsInvalidClassStatus(ManagementStatus.InvalidClass));
        Assert.False(BatteryInfo.IsInvalidClassStatus(ManagementStatus.Failed));
        Assert.False(BatteryInfo.IsInvalidClassError(
            new InvalidOperationException("Classe inválida")));

        // PC de mesa do rodízio: Win32_Battery respondeu vazia e a
        // fonte root\WMI nem tem a classe — desktop PROVADO.
        Assert.False(BatteryInfo.IsBatteryReadFailed(
            winFailed: false, winClassAbsent: false, statFailed: true, statClassAbsent: true));
        // Idem com a Win32_Battery estourando o tempo: a classe
        // ausente na outra fonte continua provando a ausência.
        Assert.False(BatteryInfo.IsBatteryReadFailed(
            winFailed: true, winClassAbsent: false, statFailed: true, statClassAbsent: true));
        // Notebook com WMI falhando de verdade nas duas fontes:
        // leitura inconclusiva, nada de desktop inventado.
        Assert.True(BatteryInfo.IsBatteryReadFailed(
            winFailed: true, winClassAbsent: false, statFailed: true, statClassAbsent: false));
        // Repositório WMI quebrado (a própria Win32_Battery sem
        // classe registrada): nada provado, conta como falha.
        Assert.True(BatteryInfo.IsBatteryReadFailed(
            winFailed: true, winClassAbsent: true, statFailed: true, statClassAbsent: true));
        // Uma fonte só falhando e a outra respondendo: sem falha.
        Assert.False(BatteryInfo.IsBatteryReadFailed(
            winFailed: true, winClassAbsent: false, statFailed: false, statClassAbsent: false));
        Assert.False(BatteryInfo.IsBatteryReadFailed(
            winFailed: false, winClassAbsent: false, statFailed: false, statClassAbsent: false));
    }

    [Fact]
    public void NotePresence_InconclusivaNaoProvaNemApaga()
    {
        // MF-BATERIA-PRESENCA-FLAKY: a sequência parte do estado
        // inicial (Unknown) de forma explícita. Sem o reset, ela
        // herdava o sinal gravado por outro teste do mesmo processo
        // (ex.: o caminho feliz de BatteryAsyncTests grava Desktop
        // via ReadAsync) e a primeira asserção nascia falsa conforme
        // a ordem paralela do xUnit — flaky provado na CI da PR
        // #1387 e no push da main f8e8ce2 (attempt 1 dos dois).
        BatteryInfo.ResetPresenceForTests();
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
        // Higiene: devolve o processo ao estado inicial para nenhum
        // outro teste herdar o Desktop gravado aqui.
        BatteryInfo.ResetPresenceForTests();
        Assert.Equal(BatteryPresence.Unknown, BatteryInfo.Presence);
    }
}
