using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Rodízio de 2026-12-23, defeito 7 (frase duplicada em Minha
/// máquina): na mesma tela saíam "PC de mesa detectado." (linha
/// de status) e "PC de mesa detectado pelo Windows." (cartão de
/// identidade) — a frase curta é a longa truncada, exibida duas
/// vezes; idem no ramo notebook. A frase que fica é a mais
/// informativa, no cartão; a linha de status anuncia a leitura
/// sem repetir o tipo. A guarda lê a fonte da página: as formas
/// curtas autônomas não podem voltar como texto da página, e
/// as formas completas seguem presentes uma vez cada.
/// </summary>
public sealed class RodizioFraseDuplicadaGuardTests
{
    private static string Fonte() => File.ReadAllText(Path.Combine(
        GuardasContencaoTests.RaizPublica(), "MainWindow.Notebook.cs"));

    [Fact]
    public void StatusNaoRepeteAFraseDoCartaoDeIdentidade()
    {
        string fonte = Fonte();
        Assert.DoesNotContain("\"PC de mesa detectado.\"", fonte);
        Assert.DoesNotContain("\"Notebook detectado.\"", fonte);
        Assert.Contains("\"PC de mesa detectado pelo Windows.\"", fonte);
        Assert.Contains("\"Notebook detectado pelo Windows\"", fonte);
    }
}
