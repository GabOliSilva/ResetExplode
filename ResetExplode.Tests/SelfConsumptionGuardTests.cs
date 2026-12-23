using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// MF-LEVEZA-MEDIDOR-LOCAL (guarda): a fiacao do medidor — o pacote
/// de diagnostico recebe as linhas do SelfMeter ao ser montado na
/// pagina Relatorio, e o pacote tem a secao condicional de consumo.
/// Sem a fiacao, o medidor seria codigo morto.
/// </summary>
public sealed class SelfConsumptionGuardTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static string Fonte(string arquivo) =>
        File.ReadAllText(Path.Combine(Raiz, arquivo));

    [Fact]
    public void Relatorio_MontaPacoteComLinhasDoMedidor()
    {
        string fonte = Fonte("MainWindow.Report.cs");
        Assert.Contains("SelfMeter.SnapshotLines()", fonte);
    }

    [Fact]
    public void Pacote_TemSecaoDeConsumoCondicional()
    {
        string fonte = Fonte("DiagnosticPack.cs");
        Assert.Contains("Consumo do próprio programa:", fonte);
        Assert.Contains("selfLines", fonte);
    }
}
