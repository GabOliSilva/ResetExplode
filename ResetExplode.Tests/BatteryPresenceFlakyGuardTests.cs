using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// MF-BATERIA-PRESENCA-FLAKY — guarda textual da correcao do teste
/// intermitente de presenca de bateria. O defeito: BatteryInfo.Presence
/// e estatico compartilhado e monotonico; BatteryAsyncTests (caminho
/// feliz do ReadAsync) grava Desktop no mesmo processo, e
/// BatteryPresenceTests.NotePresence_InconclusivaNaoProvaNemApaga
/// partia supondo o estado inicial — com o paralelismo entre classes
/// do xUnit, a primeira assercao nascia falsa de forma intermitente
/// (falhou na PR #1387 attempt 1 e no push da main f8e8ce2 attempt 1;
/// passou nas reexecucoes). Esta guarda impede a regressao silenciosa
/// das tres pecas da correcao: (1) a costura de reset em producao,
/// (2) a colecao que serializa as duas classes, (3) o reset explicito
/// no inicio da sequencia.
/// </summary>
public sealed class BatteryPresenceFlakyGuardTests
{
    private static string Fonte(string caminhoRelativo) =>
        File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), caminhoRelativo))
            .Replace("\r\n", "\n");

    [Fact]
    public void Producao_ExpoeCosturaDeResetSoParaTeste()
    {
        string fonte = Fonte("BatteryInfo.cs");
        Assert.Contains("internal static void ResetPresenceForTests()", fonte, StringComparison.Ordinal);
        Assert.Contains("Volatile.Write(ref _presenceCode, (int)BatteryPresence.Unknown)", fonte, StringComparison.Ordinal);
    }

    [Fact]
    public void Colecao_SerializaQuemTocaOSinalCompartilhado()
    {
        string colecao = Fonte(Path.Combine("ResetExplode.Tests", "BatteryPresenceCollection.cs"));
        Assert.Contains("[CollectionDefinition(\"BatteryPresenceState\", DisableParallelization = true)]", colecao, StringComparison.Ordinal);

        string presenca = Fonte(Path.Combine("ResetExplode.Tests", "BatteryPresenceTests.cs"));
        Assert.Contains("[Collection(\"BatteryPresenceState\")]", presenca, StringComparison.Ordinal);

        string assincrona = Fonte(Path.Combine("ResetExplode.Tests", "BatteryAsyncTests.cs"));
        Assert.Contains("[Collection(\"BatteryPresenceState\")]", assincrona, StringComparison.Ordinal);
    }

    [Fact]
    public void Sequencia_ResetaAntesDeComecar_EDevolveUnknownNoFim()
    {
        string presenca = Fonte(Path.Combine("ResetExplode.Tests", "BatteryPresenceTests.cs"));
        int inicio = presenca.IndexOf("NotePresence_InconclusivaNaoProvaNemApaga", StringComparison.Ordinal);
        Assert.True(inicio >= 0);
        string corpo = presenca[inicio..];
        int reset = corpo.IndexOf("BatteryInfo.ResetPresenceForTests();", StringComparison.Ordinal);
        int primeiraNota = corpo.IndexOf("BatteryInfo.NotePresence(0, readFailed: true);", StringComparison.Ordinal);
        Assert.True(reset >= 0 && primeiraNota > reset,
            "a sequencia precisa resetar o sinal ANTES da primeira NotePresence");
        Assert.Contains("Assert.Equal(BatteryPresence.Unknown, BatteryInfo.Presence);", corpo, StringComparison.Ordinal);
    }
}
