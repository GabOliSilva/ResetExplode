using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// MF-DISPATCHER (diagnóstico cruzado Codex × Antigravity, 2026-12-22):
/// o manipulador DispatcherUnhandledException marcava Handled = true
/// incondicionalmente — qualquer exceção da interface era contida,
/// inclusive a mesma falha relançada em laço. Estas guardas fixam a
/// fiação: o manipulador consulta a política de escalonamento e só
/// contém quando ela manda conter.
/// </summary>
public sealed class DispatcherEscalationGuardTests
{
    private static string App() =>
        File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "App.xaml.cs"));

    [Fact]
    public void ManipuladorDaInterface_ConsultaAPoliticaAntesDeConter()
    {
        string app = App();
        int manipulador = app.IndexOf("DispatcherUnhandledException", StringComparison.Ordinal);
        Assert.True(manipulador >= 0);
        int consulta = app.IndexOf("_dispatcherPolicy.Register(args.Exception",
            manipulador, StringComparison.Ordinal);
        int contem = app.IndexOf("args.Handled = true", manipulador, StringComparison.Ordinal);
        Assert.True(consulta >= 0 && consulta < contem,
            "a política precisa ser consultada antes de qualquer contenção");
    }

    [Fact]
    public void Escalonamento_NaoMarcaComoTratada()
    {
        string app = App();
        Assert.Contains("DispatcherExceptionDecision.Escalate", app);
        Assert.Contains("args.Handled = false", app);
    }
}
