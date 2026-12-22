using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// MF-FECHAMENTO (diagnóstico cruzado Codex × Antigravity,
/// 2026-12-22): fechar gravando uma sessão esperava a fila do
/// diário com _journalQueue.Wait(2s) DENTRO do Closed — ou seja,
/// na thread da janela, que ficava congelada por até 2 s no
/// fechamento (e a escrita durável da parada também rodava nela).
/// Estas guardas fixam: a drenagem mora no Closing, cancela o
/// fechamento, espera FORA da thread da janela com o mesmo teto
/// de 2 s, grava a parada em Task.Run e só então fecha de verdade;
/// o Closed não espera fila nenhuma e libera os drivers COM do
/// Windows Update (_drvWu) que antes só eram liberados na troca
/// da lista ou na instalação.
/// </summary>
public sealed class JournalCloseGuardTests
{
    private static string Ler(string arquivo) =>
        File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), arquivo));

    private static string Corpo(string fonte, string assinatura)
    {
        int i = fonte.IndexOf(assinatura, StringComparison.Ordinal);
        Assert.True(i >= 0, assinatura);
        int abre = fonte.IndexOf('{', i);
        int prof = 0;
        for (int j = abre; j < fonte.Length; j++)
        {
            if (fonte[j] == '{') prof++;
            else if (fonte[j] == '}' && --prof == 0) return fonte[abre..(j + 1)];
        }
        throw new InvalidOperationException(assinatura);
    }

    [Fact]
    public void FechamentoDoDiario_NaoEsperaFilaEmNenhumMetodo()
    {
        string history = Ler("MainWindow.History.cs");
        Assert.DoesNotContain("_journalQueue.Wait(", history);
    }

    [Fact]
    public void Closing_DrenaForaDaUiComTetoERegravaParadaForaDaUi()
    {
        string history = Ler("MainWindow.History.cs");
        string corpo = Corpo(history,
            "private async void OnJournalClosing");
        Assert.Contains("e.Cancel = true", corpo);
        Assert.Contains("Task.WhenAny", corpo);
        Assert.Contains("TimeSpan.FromSeconds(2)", corpo);
        Assert.Contains("SessionJournal.StopLine", corpo);
        Assert.Contains("Task.Run", corpo);
        Assert.Contains("_journalCloseReady = true", corpo);
        Assert.Contains("Close();", corpo);
    }

    [Fact]
    public void Closing_SemGravacaoEFilaDrenada_NaoCancela()
    {
        string history = Ler("MainWindow.History.cs");
        string corpo = Corpo(history,
            "private async void OnJournalClosing");
        int pronto = corpo.IndexOf("_journalCloseReady", StringComparison.Ordinal);
        int cancela = corpo.IndexOf("e.Cancel = true", StringComparison.Ordinal);
        Assert.True(pronto >= 0 && cancela > pronto,
            "o caminho rápido (sem gravação e fila drenada) precisa " +
            "marcar pronto antes de qualquer cancelamento");
        Assert.Contains("_journalQueue.IsCompleted", corpo);
    }

    [Fact]
    public void Janela_RegistraOClosingDoDiario()
    {
        string janela = Ler("MainWindow.xaml.cs");
        Assert.Contains("Closing += OnJournalClosing", janela);
    }

    [Fact]
    public void Closed_LiberaDriversDoWindowsUpdate()
    {
        string janela = Ler("MainWindow.xaml.cs");
        Assert.Contains("ReleaseWuDrivers(_drvWu)", janela);
        Assert.Contains("_drvWu = new();", janela);
    }
}
