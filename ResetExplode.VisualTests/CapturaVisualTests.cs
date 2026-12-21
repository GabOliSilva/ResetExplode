using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Xunit;

namespace ResetExplode.VisualTests;

/// <summary>
/// Captura visual das páginas do app fora de tela (decisão de
/// 2026-12-21): GitHub Actions windows-latest + RenderTargetBitmap numa
/// thread STA, sem abrir janela. Para cada destino de navegação, chama
/// o ShowPage real da MainWindow (via reflexão — o método é privado e
/// esta fatia não muda o app), mede/arranja a página no tamanho de
/// captura e grava um PNG por página no diretório de saída
/// (variável RESET_VISUAL_OUT; o workflow publica a pasta como
/// artefato). Guarda anti-branco: página cujo PNG tem pouquíssimas
/// cores distintas é FALHA nomeada, não captura válida — renderizar
/// vazio em silêncio é o defeito que este arnês existe para não
/// deixar passar. Limites honestos desta rota (pesquisa de
/// 2026-12-21): Loaded não dispara fora de tela, popups/janelas
/// separadas não aparecem, e o PC de Gabriel segue como palavra
/// final no rodízio do pacote fechado.
/// </summary>
public sealed class CapturaVisualTests
{
    // Destinos de navegação: lista FIXA de 20 nomes, cópia de
    // NavigationRules.Pages (internal, outra assembly — o projeto de
    // captura não o referencia direto). A igualdade dos dois conjuntos
    // é travada por guarda na suíte principal
    // (VisualHarnessGuardTests.Captura_ListaDePaginasIgualANavegacao):
    // página nova na navegação sem entrar aqui quebra o CI, não some
    // em silêncio.
    private static readonly string[] Paginas =
    [
        "PageDash", "PageHistory", "PageSettings", "PageReport",
        "PageSystem", "PageEnergy", "PageDriver", "PageInteg",
        "PageLauncher", "PageSensors", "PageComponents", "PageGames",
        "PageOverlay", "PageBench", "PageOptimize", "PageStartup",
        "PageApps", "PageMakerPorts", "PageOc", "PageStress",
    ];

    private const int Largura = 1280;
    private const int Altura = 820;
    private const int MinimoCoresDistintas = 24;

    [Fact]
    public void CapturaTodasAsPaginasForaDeTela()
    {
        string saida = Environment.GetEnvironmentVariable("RESET_VISUAL_OUT")
            ?? Path.Combine(Path.GetTempPath(), "reset-capturas");
        Directory.CreateDirectory(saida);

        var falhas = new List<string>();
        Exception? erroFatal = null;

        var fio = new Thread(() =>
        {
            try
            {
                Capturar(saida, falhas);
            }
            catch (Exception ex)
            {
                erroFatal = ex;
            }
        });
        fio.SetApartmentState(ApartmentState.STA);
        // Background: se a STA travar, a asserção do Join falha o teste
        // e o processo consegue sair — sem isto a thread em primeiro
        // plano seguraria o processo até o timeout do job (30 min).
        fio.IsBackground = true;
        fio.Start();
        bool terminou = fio.Join(TimeSpan.FromMinutes(10));
        Assert.True(terminou, "A captura visual não terminou em 10 minutos (thread STA presa).");
        Assert.True(erroFatal is null, $"Erro fatal na captura visual: {erroFatal}");
        Assert.True(falhas.Count == 0,
            "Páginas com captura inválida: " + string.Join("; ", falhas));
    }

    private static void Capturar(string saida, List<string> falhas)
    {
        // Recursos "pack://application:,,,/..." (ex.: Assets/logo.png do
        // XAML) resolvem contra o assembly de ENTRADA do processo. No
        // app real a entrada é o próprio ResetExplode; no processo de
        // teste a entrada é o testhost, que não tem recurso nenhum — o
        // primeiro dispatch real quebrou na construção da janela com
        // IOException "Cannot locate resource 'assets/logo.png'"
        // (diagnóstico 50869475711). Apontar o ResourceAssembly para o
        // assembly do app antes de criar qualquer janela.
        try
        {
            Application.ResourceAssembly = typeof(MainWindow).Assembly;
        }
        catch (InvalidOperationException)
        {
            // Já definido neste processo: vale o que está lá.
        }

        if (Application.Current is null)
        {
            var app = new App();
            app.InitializeComponent();
        }

        var janela = new MainWindow();
        try
        {
        MethodInfo showPage = typeof(MainWindow).GetMethod(
            "ShowPage", BindingFlags.NonPublic | BindingFlags.Instance)
            ?? throw new InvalidOperationException("ShowPage não encontrado na MainWindow.");

        foreach (string pagina in Paginas)
        {
            try
            {
                showPage.Invoke(janela, [pagina]);
                if (janela.FindName(pagina) is not FrameworkElement elemento)
                {
                    falhas.Add($"{pagina}: elemento não encontrado na MainWindow");
                    continue;
                }

                // A página tem de estar VISÍVEL depois do ShowPage: sem
                // esta asserção, uma página ScrollViewer renderizaria o
                // conteúdo interno (cuja Visibility nunca muda) mesmo
                // com a navegação quebrada e a página Collapsed para
                // sempre — PNG "válido" de página que ninguém vê
                // (veto do Fiscal 1001, D1).
                if (elemento.Visibility != Visibility.Visible)
                {
                    falhas.Add($"{pagina}: página não ficou visível após ShowPage (Visibility={elemento.Visibility})");
                    continue;
                }

                // Nem toda página é Grid: a Visão geral (PageDash) é um
                // ScrollViewer — renderizar o ScrollViewer captura só a
                // viewport; o que interessa é o conteúdo interno dele.
                FrameworkElement grade = elemento is System.Windows.Controls.ScrollViewer sv
                    && sv.Content is FrameworkElement conteudo
                    ? conteudo
                    : elemento;

                // O construtor da MainWindow liga um timer de 1 s que
                // muta textos da interface no mesmo Dispatcher: escoar
                // a fila antes de medir reduz a corrida entre o Tick e
                // a captura (textos dinâmicos seguem não determinísticos
                // e ficam fora de qualquer comparação futura de pixels).
                Dispatcher.CurrentDispatcher.Invoke(
                    DispatcherPriority.ApplicationIdle, new Action(() => { }));

                grade.Measure(new Size(Largura, Altura));
                grade.Arrange(new Rect(0, 0, Largura, Altura));
                grade.UpdateLayout();

                var bitmap = new RenderTargetBitmap(
                    Largura, Altura, 96, 96, PixelFormats.Pbgra32);
                bitmap.Render(grade);

                int distintas = CoresDistintas(bitmap);
                string arquivo = Path.Combine(saida, pagina + ".png");
                var codificador = new PngBitmapEncoder();
                codificador.Frames.Add(BitmapFrame.Create(bitmap));
                using (var fluxo = File.Create(arquivo))
                    codificador.Save(fluxo);

                if (distintas < MinimoCoresDistintas)
                    falhas.Add($"{pagina}: PNG quase em branco ({distintas} cores distintas)");
            }
            catch (Exception ex)
            {
                Exception real = ex is TargetInvocationException { InnerException: not null } tie
                    ? tie.InnerException!
                    : ex;
                falhas.Add($"{pagina}: {real.GetType().Name}: {real.Message}");
            }
        }
        }
        finally
        {
            // Fechar sempre: o handler Closed para o timer do construtor
            // e descarta o monitor; sem o finally, uma exceção fora do
            // laço vazaria timer e dispatcher para o processo de teste.
            janela.Close();
            Dispatcher.CurrentDispatcher.InvokeShutdown();
        }
    }

    // Amostra os pixels do bitmap e conta cores distintas: uma página
    // real (texto, cartões, fundos) tem centenas; uma página vazia ou
    // não renderizada tem 1–2. Amostrar com passo mantém a contagem
    // barata em 1280x820.
    private static int CoresDistintas(BitmapSource bitmap)
    {
        int largura = bitmap.PixelWidth;
        int altura = bitmap.PixelHeight;
        int passoBytes = largura * 4;
        var pixels = new byte[passoBytes * altura];
        bitmap.CopyPixels(pixels, passoBytes, 0);
        var cores = new HashSet<int>();
        for (int y = 0; y < altura; y += 4)
        {
            for (int x = 0; x < largura; x += 4)
            {
                int i = y * passoBytes + x * 4;
                int cor = pixels[i] | (pixels[i + 1] << 8) | (pixels[i + 2] << 16) | (pixels[i + 3] << 24);
                cores.Add(cor);
            }
        }
        return cores.Count;
    }
}
