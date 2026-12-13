using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Contenção de falhas e elevação dos sensores: o programa nunca fecha por
/// falta de administrador nem por exceção inesperada da leitura ao vivo
/// (defeito visto em validação no PC de Gabriel).
/// </summary>
public sealed class CrashContainmentTests
{
    private static string Ler(string arquivo) =>
        File.ReadAllText(Path.Combine(GuardasContencaoTests.RaizPublica(), arquivo));

    [Fact]
    public void App_ContemExcecoesInesperadasSemFechar()
    {
        string app = Ler("App.xaml.cs");
        Assert.Contains("DispatcherUnhandledException", app);
        Assert.Contains("args.Handled = true", app);
        Assert.Contains("UnobservedTaskException", app);
        // Relançamento elevado espera a instância antiga liberar o mutex.
        Assert.Contains("WaitOne(TimeSpan.FromSeconds(10))", app);
    }

    [Fact]
    public void LeituraAoVivo_FalhaContidaNoTick()
    {
        string main = Ler("MainWindow.xaml.cs");
        Assert.Contains("leitura-ao-vivo", main);
        Assert.Contains("_tickFalhou", main);
    }

    [Fact]
    public void SensoresCpu_SemAdminNaoMandaFecharEOfereceElevacao()
    {
        string explain = SensorMonitor.Explain(SensorMonitor.CpuSensorProblem.NotElevated);
        Assert.Contains("continua aberto", explain);
        Assert.DoesNotContain("Feche e abra de novo", explain);
        string main = Ler("MainWindow.xaml.cs");
        Assert.Contains("AdminAction.ReadCpuSensors", main);
        Assert.Equal(AdminAction.ReadCpuSensors,
            Privilege.ParseRelaunchAction(new[] { Privilege.RelaunchArgument(AdminAction.ReadCpuSensors) }));
    }
}
