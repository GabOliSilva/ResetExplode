using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;

// P/Invoke só procura DLL em System32: nvml.dll/user32.dll plantadas ao
// lado do .exe não carregam dentro do processo (inclusive elevado).
[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32)]

namespace ResetExplode;

public partial class App : Application
{
    // Uma única instância: abrir o RESET EXPLODE de novo só traz a janela que já está aberta para a frente.
    private static Mutex? _single;

    // MF-DISPATCHER: contenção de exceções da interface com
    // escalonamento — falha crítica ou repetida em laço não é contida
    // em silêncio (ver DispatcherExceptionPolicy).
    private readonly DispatcherExceptionPolicy _dispatcherPolicy = new();

    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr FindWindow(string? cls, string title);
    [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr h, int cmd);
    [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr h);

    protected override void OnStartup(StartupEventArgs e)
    {
        // Contenção de falhas: exceção inesperada na interface ou em tarefa
        // de fundo é registrada e o programa continua aberto, em vez de
        // fechar sem explicação (visto em validação no PC).
        DispatcherUnhandledException += (_, args) =>
        {
            // Contenção não é incondicional: a política escalona a
            // falha crítica ou repetida em laço, que conter esconderia
            // (programa "aberto" mas quebrado, girando na mesma
            // exceção). Escalonada, a exceção segue o curso normal do
            // WPF em vez de ser marcada como tratada.
            if (_dispatcherPolicy.Register(args.Exception, DateTimeOffset.UtcNow)
                == DispatcherExceptionDecision.Escalate)
            {
                AppLog.Error("interface", "Falha inesperada crítica ou repetida em laço; não contida para não esconder a falha.", args.Exception);
                args.Handled = false;
                return;
            }
            AppLog.Error("interface", "Falha inesperada contida; o programa continua aberto.", args.Exception);
            args.Handled = true;
        };
        System.Threading.Tasks.TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            AppLog.Error("tarefa", "Falha inesperada em tarefa de fundo contida.", args.Exception);
            args.SetObserved();
        };

        // Smoke do binário publicado: --versao imprime e sai antes do
        // mutex/janela (não interfere numa instância já aberta).
        if (StartupArgs.IsVersionRequest(e.Args))
        {
            Console.WriteLine(StartupArgs.VersionText(
                System.Reflection.Assembly.GetExecutingAssembly().GetName().Version));
            Console.Out.Flush();
            Shutdown(0);
            return;
        }

        // Resumo de suporte sem janela: grava o texto do histórico local
        // no caminho pedido e sai, antes do mutex (não interfere numa
        // instância já aberta). Falha de gravação sai com código 2 e
        // mensagem no erro padrão, nunca finge sucesso.
        if (StartupArgs.TryParseHeadlessReport(e.Args, out string reportPath))
        {
            // Caminho vem da linha de comando (área gravável): a
            // contenção é extensão .txt fechada no parse, CreateNew
            // sem truncar destino existente e recusa de link — mesmo
            // elevado, atalho adulterado não sobrescreve arquivo
            // alheio. (Recusar elevação quebraria o smoke do CI, cujo
            // runner roda elevado, sem fechar a truncagem.)
            try
            {
                string text = HeadlessReport.Build(
                    History.QuerySafe(take: HistoryStore.MaxEvents), DateTimeOffset.UtcNow);
                string? folder = System.IO.Path.GetDirectoryName(
                    System.IO.Path.GetFullPath(reportPath));
                if (!string.IsNullOrEmpty(folder))
                    System.IO.Directory.CreateDirectory(folder);
                // CreateNew: destino existente nunca é truncado; link
                // no destino também é recusado antes de gravar.
                AppSettings.EnsureNotLinkFile(reportPath);
                using (var stream = new System.IO.FileStream(reportPath,
                    System.IO.FileMode.CreateNew, System.IO.FileAccess.Write,
                    System.IO.FileShare.None))
                using (var writer = new System.IO.StreamWriter(stream))
                    writer.Write(text);
                Console.WriteLine("Resumo do histórico gravado em " + reportPath);
                Shutdown(0);
            }
            catch (Exception ex) when (ex is System.IO.IOException
                or UnauthorizedAccessException or ArgumentException
                or NotSupportedException)
            {
                Console.Error.WriteLine(
                    "Não foi possível gravar o resumo do histórico: " + UserErrorText.From(ex));
                Shutdown(2);
            }
            return;
        }

        // Captura visual das páginas sem mostrar a janela (arnês de
        // conferência visual no CI, decisão de 2026-12-21): grava um
        // PNG por página na pasta pedida e o manifesto capturas.txt, e
        // sai antes do mutex (não interfere numa instância já aberta).
        // Roda DENTRO do processo do app de propósito: recurso
        // pack://application (ex.: Assets/logo.png do XAML) resolve
        // contra o assembly de entrada — num processo de teste a
        // entrada é o testhost e a janela nem constrói (provado nos
        // dispatches do arnês em projeto separado, 2026-12-21).
        // Código de saída: 0 = todas as páginas capturadas; 2 = falha
        // nomeada no manifesto/erro padrão, nunca sucesso fingido.
        if (StartupArgs.TryParseVisualCapture(e.Args, out string captureDir))
        {
            try
            {
                var janela = new MainWindow();
                (var capturadas, var falhas) = janela.CapturarPaginas(captureDir);
                janela.Close();
                string manifestoPath = System.IO.Path.Combine(captureDir, "capturas.txt");
                AppSettings.EnsureNotLinkFile(manifestoPath);
                using (var stream = new System.IO.FileStream(manifestoPath,
                    System.IO.FileMode.CreateNew, System.IO.FileAccess.Write,
                    System.IO.FileShare.None))
                using (var writer = new System.IO.StreamWriter(stream))
                {
                    writer.WriteLine("Nota: cada PNG é o conteúdo interno da página, sem a casca da janela (sem lateral nem barra de título), no estado inicial (janela nunca mostrada, sem Loaded).");
                    writer.WriteLine($"Páginas capturadas: {capturadas.Count}");
                    foreach (string nome in capturadas)
                        writer.WriteLine("OK " + nome);
                    foreach (string falha in falhas)
                        writer.WriteLine("FALHA " + falha);
                }
                Console.WriteLine(
                    $"Captura visual: {capturadas.Count} páginas em {captureDir}; {falhas.Count} falhas.");
                Shutdown(falhas.Count == 0 ? 0 : 2);
            }
            catch (Exception ex) when (ex is System.IO.IOException
                or UnauthorizedAccessException or ArgumentException
                or NotSupportedException)
            {
                // Falha esperada do modo (pasta, link, manifesto já
                // existente): saída 2, como nos demais modos headless.
                Console.Error.WriteLine(
                    "Não foi possível capturar as páginas: " + UserErrorText.From(ex));
                Shutdown(2);
            }
            catch (Exception ex)
            {
                // Bug nosso, não falha do modo: registra com tipo e
                // pilha no log do app e sai com código DISTINTO (3),
                // para ninguém confundir "modo quebrado" com "página
                // falhou". Sem o registro, a exceção subiria ao
                // manipulador da interface, que manteria o processo
                // aberto sem janela nenhuma.
                AppLog.Error("captura-visual",
                    "Falha inesperada no modo de captura visual.", ex);
                Console.Error.WriteLine(
                    "Falha inesperada na captura visual: " + ex.GetType().Name);
                Shutdown(3);
            }
            return;
        }

        // Ajudante da atualização automática: cópia do executável anterior
        // trocando o arquivo com rollback, sem janela e sem mutex (ele
        // espera o app fechar). Só o token exato entra; os caminhos vêm
        // do journal gravado pelo próprio programa, nunca da linha de
        // comando.
        if (StartupArgs.IsUpdateHelperRequest(e.Args))
        {
            Shutdown(AppUpdateSwap.RunHelper());
            return;
        }

        // Modo-serviço de sensores (fatia 3C-F1): o próprio binário
        // hospedando o serviço leitor, lançado pelo gerenciador de
        // serviços do Windows com o token fechado. Sem janela e sem
        // mutex — o serviço e a instância do usuário coexistem (é
        // ela quem lê o pipe que o serviço publica). Se o
        // despachante falhar (token lançado à mão, fora do SCM), o
        // host registra o motivo e devolve o código de falha dos
        // modos sem janela: nunca cai para abrir a janela com esse
        // argumento.
        if (StartupArgs.IsSensorServiceRequest(e.Args))
        {
            Shutdown(SensorServiceHost.Run());
            return;
        }

        // Só o token tipado da lista fechada vira contexto; qualquer outro argumento é ignorado.
        AdminAction? pending = Privilege.ParseRelaunchAction(e.Args);
        bool updatedNotice = StartupArgs.TryParseUpdatedNotice(
            e.Args, out string updatedVersion, out string updatedNonce);
        bool revertedNotice = StartupArgs.TryParseRevertedNotice(
            e.Args, out string revertedVersion);

        bool first;
        try { _single = new Mutex(true, @"Local\ResetExplode.SingleInstance", out first); }
        catch (UnauthorizedAccessException) { first = false; } // criado por outra instância com outro nível de permissão

        if (!first && (pending != null || updatedNotice || revertedNotice) && _single != null)
        {
            // Relançamento elevado: a instância antiga ainda está fechando.
            // Esperar o mutex liberar em vez de sair e deixar o app fechado.
            try { first = _single.WaitOne(TimeSpan.FromSeconds(10)); }
            catch (AbandonedMutexException) { first = true; }
        }

        // Identidade da abertura no log local (sem dado pessoal): versão,
        // processo e elevação. Em validação, build novo e instância
        // antiga aberta eram indistinguíveis na tela (GAB-6); o log e a
        // versão completa da lateral provam qual binário abriu.
        string identidade = "versão "
            + (System.Reflection.Assembly.GetExecutingAssembly()
                .GetName().Version?.ToString(3) ?? "?")
            + ", processo " + Environment.ProcessId
            + (Privilege.IsElevated ? ", elevado" : ", sem elevação");
        if (!first)
        {
            AppLog.Info("abertura", "Segunda abertura (" + identidade
                + ") apenas focou a instância já aberta; nenhum código novo entrou.");
            IntPtr h = FindWindow(null, "RESET EXPLODE");
            if (h != IntPtr.Zero)
            {
                if (IsIconic(h)) ShowWindow(h, 9); // SW_RESTORE
                SetForegroundWindow(h);
            }
            Shutdown();
            return;
        }
        AppLog.Info("abertura", "Programa aberto (" + identidade + ").");
        // Fechamento anterior com jogo aberto pode ter deixado plano
        // de energia/auxiliares para trás: desfaz em segundo plano
        // (sem diário pendente, não faz nada).
        GameLauncher.StartRecovery();
        base.OnStartup(e);
        new MainWindow(pending,
            updatedNotice ? (updatedVersion, updatedNonce) : null,
            revertedNotice ? revertedVersion : null).Show();
    }
}
