using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Frente-irmã do P0 Energia (batedor da PR #1274): ScanStartup rodava
/// StartupManager.List SINCRONAMENTE na thread da janela — na abertura
/// da aba Inicialização (PageOpenAction.Startup), no botão Atualizar e
/// ao fim de alternar/remover/restaurar. O List varre 5 fontes em
/// sequência (3 chaves Run do registro, 2 pastas Inicializar), abre a
/// chave StartupApproved por item, lê FileVersionInfo de cada exe e
/// resolve atalhos .lnk via COM WScript.Shell — custo linear sem
/// limite de tempo, congelando a janela. A própria base já lista fora
/// da UI na página Otimização (RefreshHeavyAsync com Task.Run).
/// Estas guardas são estruturais ancoradas: compilam contra a main e
/// falham por asserção sem a correção — (1) a forma síncrona some;
/// (2) a lista roda dentro de Task.Run no método async; (3) geração +
/// janela fechada guardam a aplicação do resultado; (4) a assinatura
/// dos 5 chamadores é preservada via wrapper contido.
/// </summary>
public sealed class InicializacaoForaDaUiGuardTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static string Fonte(string rel) =>
        File.ReadAllText(Path.Combine(Raiz, rel)).Replace("\r\n", "\n");

    private static string CorpoMetodo(string fonte, string assinatura, string proximaAssinatura)
    {
        int inicio = fonte.IndexOf(assinatura, StringComparison.Ordinal);
        Assert.True(inicio >= 0, "assinatura não encontrada: " + assinatura);
        int fim = fonte.IndexOf(proximaAssinatura, inicio, StringComparison.Ordinal);
        Assert.True(fim > inicio, "fim do método não encontrado: " + assinatura);
        return fonte[inicio..fim];
    }

    [Fact]
    public void Varredura_FormaSincronaNaoExisteMais()
    {
        string fonte = Fonte("MainWindow.Startup.cs");
        Assert.DoesNotContain("try { list = StartupManager.List(out failedSources); }", fonte);
    }

    [Fact]
    public void Varredura_ListaForaDaUiNoMetodoAsync()
    {
        string corpo = CorpoMetodo(Fonte("MainWindow.Startup.cs"),
            "private async Task ScanStartupAsync(",
            "private void FocusStartupCheckBox");
        Assert.Contains("list = scan.List;", corpo);
        Assert.Contains("failedSources = scan.Failed;", corpo);
        // Ancoragem de ordem e de lugar (rodada 2, veto 1001 D2):
        // o incremento da geração vem ANTES do await (geração
        // tirada depois faria resultado velho passar na guarda) e
        // a ÚNICA chamada de List do método mora DENTRO da lambda
        // do Task.Run (chamada síncrona fora dela, com a lambda só
        // embrulhando variáveis prontas, congelaria igual).
        int gen = corpo.IndexOf("int gen = ++_startupScanGen;", StringComparison.Ordinal);
        int run = corpo.IndexOf("await Task.Run(() =>", StringComparison.Ordinal);
        Assert.True(gen >= 0 && run > gen,
            "a geração é tirada antes de disparar a leitura de fundo");
        int fimLambda = corpo.IndexOf("});", run, StringComparison.Ordinal);
        Assert.True(fimLambda > run, "fim da lambda do Task.Run não encontrado");
        string lambda = corpo[run..fimLambda];
        Assert.Contains("StartupManager.List(out var f)", lambda);
        Assert.Equal(1, corpo.Split("StartupManager.List(").Length - 1);
    }

    [Fact]
    public void Varredura_GeracaoEJanelaFechadaGuardamOResultado()
    {
        string fonte = Fonte("MainWindow.Startup.cs");
        Assert.Contains("private int _startupScanGen;", fonte);
        string corpo = CorpoMetodo(fonte,
            "private async Task ScanStartupAsync(",
            "private void FocusStartupCheckBox");
        Assert.Contains("int gen = ++_startupScanGen;", corpo);
        int guarda = corpo.IndexOf("if (gen != _startupScanGen || _closed) return;", StringComparison.Ordinal);
        int aplica = corpo.IndexOf("StartupList.ItemsSource = list;", StringComparison.Ordinal);
        Assert.True(guarda >= 0 && aplica > guarda,
            "a guarda de geração/janela fechada precede a aplicação na tela");
        // Ao virar async, o método passou a enxergar CS4014 (erro
        // neste repo) no BeginInvoke pré-existente: o descarte
        // explícito é parte da correção, não enfeite.
        Assert.Contains("_ = Dispatcher.BeginInvoke(DispatcherPriority.Background,", corpo);
        // O caminho de ERRO também é guardado (REWORK do Auditor 13
        // na PR #1281): sem guarda no catch, a falha tardia de uma
        // varredura velha sobrescrevia a tela da nova e escrevia em
        // janela fechada — a guarda aparece DUAS vezes no método
        // (catch e sucesso), a do catch antes do log da falha.
        Assert.Equal(2, corpo.Split("if (gen != _startupScanGen || _closed) return;").Length - 1);
        int cat = corpo.IndexOf("catch (Exception ex)", StringComparison.Ordinal);
        int guardaCatch = corpo.IndexOf("if (gen != _startupScanGen || _closed) return;", cat, StringComparison.Ordinal);
        int logFalha = corpo.IndexOf("AppLog.Warn(\"inicializacao\", \"Falha ao listar", StringComparison.Ordinal);
        Assert.True(cat >= 0 && guardaCatch > cat && logFalha > guardaCatch,
            "a guarda do catch precede o log e a escrita na tela");
    }

    [Fact]
    public void Chamadores_AssinaturaPreservadaViaWrapperContido()
    {
        string fonte = Fonte("MainWindow.Startup.cs");
        Assert.Contains("private void ScanStartup(bool anunciar = false,", fonte);
        Assert.Contains("_ = ScanStartupContidoAsync(anunciar, focusKey, focusIndex);", fonte);
        string contido = CorpoMetodo(fonte,
            "private async Task ScanStartupContidoAsync(",
            "private async Task ScanStartupAsync(");
        Assert.Contains("await ScanStartupAsync(anunciar, focusKey, focusIndex);", contido);
        Assert.Contains("AppLog.Warn(\"inicializacao\"", contido);
    }
}
