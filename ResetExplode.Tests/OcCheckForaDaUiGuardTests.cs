using System.Linq;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Frente-irmã do P0 Energia (batedor da PR #1274): OcCheck.ErrorsSince
/// varre o registro de eventos do Windows (EventLogReader sobre o log
/// System, 2 consultas, até 1001 registros por consulta) e era chamado
/// SINCRONAMENTE na thread da janela em 4 pontos da main 3d9e7d7:
/// (1) MainWindow.Dash.cs — prefixo síncrono de UpdateDashHealthAsync,
/// antes do primeiro await, recorrente a cada ~60 s no painel;
/// (2) MainWindow.Oc.cs — UpdateRecentErrors, na abertura da aba OC,
/// na inicialização e ao fim da verificação de estabilidade;
/// (3) MainWindow.Oc.cs — sondagem de 5 s em 5 s dentro do laço da
/// verificação (a continuação do await volta à thread da janela);
/// (4) MainWindow.Oc.cs — leitura final após WaitStoppedAsync.
/// O próprio OcCheck reconhece o custo ("tempestade WHEA não pode
/// congelar quem chama na thread da janela"), mas o teto limita
/// registros, não o tempo de abrir/varrer o log. Estas guardas são
/// estruturais ancoradas: compilam contra a main e falham por
/// asserção sem a correção — nenhuma chamada nua de ErrorsSince pode
/// restar nas janelas; toda chamada mora dentro de Task.Run.
/// </summary>
public sealed class OcCheckForaDaUiGuardTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static string Fonte(string rel) =>
        File.ReadAllText(Path.Combine(Raiz, rel)).Replace("\r\n", "\n");

    private static int Ocorrencias(string texto, string trecho) =>
        texto.Split(trecho).Length - 1;

    [Fact]
    public void NenhumaChamadaNuaDeErrorsSinceNasJanelas()
    {
        // D2 da #1280 (MF-OC-GUARDA-AMPLA): a varredura cobria só
        // Oc/Dash; agora cobre TODOS os arquivos MainWindow.*.cs da
        // raiz (o glob inclui MainWindow.xaml.cs) — uma chamada nua
        // nova em qualquer arquivo da janela quebra esta guarda.
        // Presença continua exigida só onde a chamada é esperada
        // (Oc/Dash); nos demais arquivos, basta não haver chamada nua.
        string[] arquivos = Directory.GetFiles(Raiz, "MainWindow.*.cs")
            .Select(caminho => Path.GetFileName(caminho)!)
            .OrderBy(nome => nome, StringComparer.Ordinal)
            .ToArray();
        Assert.Contains("MainWindow.Oc.cs", arquivos);
        Assert.Contains("MainWindow.Dash.cs", arquivos);
        Assert.Contains("MainWindow.xaml.cs", arquivos);
        foreach (string rel in arquivos)
        {
            string fonte = Fonte(rel);
            int total = Ocorrencias(fonte, "OcCheck.ErrorsSince(");
            int foraDaUi = Ocorrencias(fonte, "Task.Run(() => OcCheck.ErrorsSince(");
            if (rel is "MainWindow.Oc.cs" or "MainWindow.Dash.cs")
                Assert.True(total > 0, rel + ": nenhuma chamada de ErrorsSince encontrada");
            Assert.Equal(total, foraDaUi);
        }
    }

    [Fact]
    public void ErrosRecentes_LeForaDaUiEGuardaJanelaFechada()
    {
        string oc = Fonte("MainWindow.Oc.cs");
        Assert.DoesNotContain("private void UpdateRecentErrors()", oc);
        Assert.Contains("private async Task UpdateRecentErrorsAsync()", oc);
        int inicio = oc.IndexOf("private async Task UpdateRecentErrorsAsync()", StringComparison.Ordinal);
        int fim = oc.IndexOf("private void UpdateOcHistory()", StringComparison.Ordinal);
        Assert.True(inicio >= 0 && fim > inicio, "corpo de UpdateRecentErrorsAsync não delimitado");
        string corpo = oc[inicio..fim];
        Assert.Contains("await Task.Run(() => OcCheck.ErrorsSince(", corpo);
        // Emenda declarada da MF-OC-GERACAO (D4): a guarda pós-await
        // ganhou a geração — a forma antiga virou caso particular da
        // nova ("_closed" continua barrando a escrita).
        Assert.Contains("if (_closed || gen != _recentErrorsGen) return;", corpo);
        Assert.Contains("OcRecentErrors.Text = OcPresentation.RecentErrorsText(errs);", corpo);
    }

    [Fact]
    public void Chamadores_UsamOAsyncSemChamadaSincronaRestante()
    {
        string oc = Fonte("MainWindow.Oc.cs");
        string xaml = Fonte("MainWindow.xaml.cs");
        Assert.Equal(2, Ocorrencias(oc, "_ = UpdateRecentErrorsAsync();"));
        Assert.Contains("case PageOpenAction.RecentErrors: _ = UpdateRecentErrorsAsync(); break;", xaml);
        Assert.DoesNotContain("UpdateRecentErrors();", oc);
        Assert.DoesNotContain("UpdateRecentErrors();", xaml);
    }

    [Fact]
    public void Painel_LeErrosForaDaUiAntesDeMontarASaude()
    {
        string dash = Fonte("MainWindow.Dash.cs");
        int inicio = dash.IndexOf("private async Task UpdateDashHealthAsync()", StringComparison.Ordinal);
        Assert.True(inicio >= 0, "UpdateDashHealthAsync não encontrado");
        string corpo = dash[inicio..];
        Assert.Contains(
            "var errs = await Task.Run(() => OcCheck.ErrorsSince(DateTime.Now.AddDays(-7)));",
            corpo);
    }
}
