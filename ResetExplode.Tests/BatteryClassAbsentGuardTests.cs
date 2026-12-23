using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Frente MF-PILULA-BATERIA-WMI (rodízio de 2026-12-22): a pílula
/// "Sem bateria" dos Ajustes não aparecia no PC de mesa do Gabriel
/// porque a classe BatteryStaticData, inexistente sem bateria,
/// contava como FALHA de leitura nas duas fontes. Guardas de
/// fiação: a classificação "classe inválida" precisa existir, a
/// consulta precisa devolver o selo de classe inexistente e o
/// Read precisa decidir a falha pela função pura — sem ela, a
/// guarda falha por asserção. O comportamento da decisão é
/// coberto em BatteryPresenceTests.
/// </summary>
public sealed class BatteryClassAbsentGuardTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static string Fonte(string rel) =>
        File.ReadAllText(Path.Combine(Raiz, rel)).Replace("\r\n", "\n");

    [Fact]
    public void ClasseInvalida_ClassificadaComoAusencia()
    {
        string fonte = Fonte("BatteryInfo.cs");
        Assert.Contains("ManagementStatus.InvalidClass", fonte, StringComparison.Ordinal);
        Assert.Contains("internal static bool IsInvalidClassError", fonte, StringComparison.Ordinal);
    }

    [Fact]
    public void Consulta_DevolveSeloDeClasseInexistente()
    {
        string fonte = Fonte("BatteryInfo.cs");
        Assert.Contains("out bool classAbsent", fonte, StringComparison.Ordinal);
        Assert.Contains("bool ClassAbsent", fonte, StringComparison.Ordinal);
    }

    [Fact]
    public void Read_DecideFalhaPelaFuncaoPura()
    {
        string fonte = Fonte("BatteryInfo.cs");
        Assert.Contains("internal static bool IsBatteryReadFailed", fonte, StringComparison.Ordinal);
        Assert.Contains("batteryReadFailed = IsBatteryReadFailed(", fonte, StringComparison.Ordinal);
        Assert.Contains("NotePresence(count, batteryReadFailed)", fonte, StringComparison.Ordinal);
    }
}
