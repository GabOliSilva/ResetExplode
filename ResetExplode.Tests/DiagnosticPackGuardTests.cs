using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// MF-PACOTE-DIAGNOSTICO: a fiacao do pacote geral na pagina
/// Relatorio — item no catalogo (entra no "exportar tudo" como
/// diagnostico.txt), botao proprio com nome acessivel no primeiro
/// cartao, handler com os tres desfechos pela pilula e o braco do
/// pacote montando pelo DiagnosticPack a partir do registro real.
/// </summary>
public sealed class DiagnosticPackGuardTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static string Fonte(string arquivo) =>
        File.ReadAllText(Path.Combine(Raiz, arquivo));

    [Fact]
    public void Catalogo_TemPacoteDeDiagnostico()
    {
        string reportPage = Fonte("ReportPage.cs");
        Assert.Contains("ReportExportKind.DiagnosticPack", reportPage);
        Assert.Contains("\"diagnostico.txt\"", reportPage);
        Assert.Contains("DiagnosticButtonText = \"Exportar diagnóstico\"",
            reportPage);
    }

    [Fact]
    public void Pagina_TemBotaoDeDiagnosticoComNomeAcessivel()
    {
        string janela = Fonte("MainWindow.xaml");
        Assert.Contains("x:Name=\"BtnReportDiagnostic\"", janela);
        Assert.Contains("Click=\"BtnReportDiagnostic_Click\"", janela);
        Assert.Contains(
            "AutomationProperties.Name=\"Exportar diagnóstico para pedir ajuda\"",
            janela);
    }

    [Fact]
    public void Handler_MontaPeloDiagnosticPack_EFechaNosTresDesfechos()
    {
        string report = Fonte("MainWindow.Report.cs");
        Assert.Contains("BtnReportDiagnostic_Click", report);
        Assert.Contains("DiagnosticPack.Build(", report);
        Assert.Contains("DiagnosticPack.ReadRecentLogLines(", report);
        Assert.Contains("AppLog.FilePath", report);
        Assert.Contains("[ReportExportKind.DiagnosticPack] = true", report);
        Assert.Contains("ReportExportKind.DiagnosticPack =>", report);
    }
}
