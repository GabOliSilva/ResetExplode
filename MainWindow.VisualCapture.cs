using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace ResetExplode;

/// <summary>
/// Captura visual das páginas fora de tela (arnês de conferência
/// visual, decisão de 2026-12-21): para cada destino de
/// NavigationRules.Pages, mostra a página pelo ShowPage real, confere
/// que ela e o alvo renderizado ficaram visíveis, mede/arranja no
/// tamanho de captura e grava um PNG com RenderTargetBitmap. O PNG é
/// o CONTEÚDO da página, sem a casca da janela (sem lateral nem barra
/// de título) — é o que o manifesto declara. A janela NUNCA é
/// mostrada: sem Show(), o Loaded não dispara (nada de driver de
/// sensores, WMI, update ou hotkey) e as páginas vêm no estado
/// inicial — serve para conferir layout, tipografia e espaçamento do
/// conteúdo, não página povoada nem a casca. Guarda anti-branco: PNG
/// com menos de MinimoCoresDistintas cores distintas amostradas é
/// falha nomeada da página e NÃO é gravado (a contagem vem antes da
/// gravação); anti-branco prova só "não está em branco", nunca que a
/// página é a certa. Contenção de escrita, mesmo padrão do resumo
/// headless: pasta que é link (reparse) é recusada, e cada PNG é
/// gravado com CreateNew + EnsureNotLinkFile — destino existente ou
/// link vira falha nomeada da página, nunca truncagem de arquivo
/// alheio. Quem chama é o modo headless --capturar-paginas do App,
/// DENTRO do processo do app: recurso pack://application resolve
/// contra o assembly de entrada, e num processo de teste (testhost)
/// a janela nem constrói — provado nos dispatches de 2026-12-21.
/// </summary>
public partial class MainWindow
{
    private const int CapturaLargura = 1280;
    private const int CapturaAltura = 820;
    private const int MinimoCoresDistintas = 24;

    internal (List<string> Capturadas, List<string> Falhas) CapturarPaginas(string pasta)
    {
        var capturadas = new List<string>();
        var falhas = new List<string>();
        var info = new DirectoryInfo(pasta);
        if (info.Exists && (info.Attributes & FileAttributes.ReparsePoint) != 0)
        {
            falhas.Add($"pasta: '{pasta}' é um link (reparse) — recusada, nada foi gravado");
            return (capturadas, falhas);
        }
        Directory.CreateDirectory(pasta);
        foreach (string pagina in NavigationRules.Pages)
        {
            try
            {
                ShowPage(pagina);
                if (FindName(pagina) is not FrameworkElement elemento)
                {
                    falhas.Add($"{pagina}: elemento não encontrado na MainWindow");
                    continue;
                }
                if (elemento.Visibility != Visibility.Visible)
                {
                    falhas.Add($"{pagina}: página não ficou visível após ShowPage (Visibility={elemento.Visibility})");
                    continue;
                }

                FrameworkElement alvo = elemento is ScrollViewer sv
                    && sv.Content is FrameworkElement conteudo
                    ? conteudo
                    : elemento;
                if (alvo.Visibility != Visibility.Visible)
                {
                    falhas.Add($"{pagina}: conteúdo a renderizar não está visível (Visibility={alvo.Visibility})");
                    continue;
                }

                // O construtor liga um timer de 1 s que muta textos no
                // mesmo Dispatcher: escoar a fila antes de medir reduz
                // a corrida entre o Tick e a captura (não elimina:
                // textos dinâmicos seguem não determinísticos).
                Dispatcher.Invoke(DispatcherPriority.ApplicationIdle, new Action(() => { }));

                alvo.Measure(new Size(CapturaLargura, CapturaAltura));
                alvo.Arrange(new Rect(0, 0, CapturaLargura, CapturaAltura));
                alvo.UpdateLayout();

                var bitmap = new RenderTargetBitmap(
                    CapturaLargura, CapturaAltura, 96, 96, PixelFormats.Pbgra32);
                bitmap.Render(alvo);

                // Anti-branco ANTES de gravar: página reprovada não
                // vira arquivo (veto do Fiscal 1001, D2).
                int distintas = CoresDistintas(bitmap);
                if (distintas < MinimoCoresDistintas)
                {
                    falhas.Add($"{pagina}: PNG quase em branco ({distintas} cores distintas) — não gravado");
                    continue;
                }

                GravarPng(bitmap, Path.Combine(pasta, pagina + ".png"));
                capturadas.Add(pagina);
            }
            catch (Exception ex)
            {
                // Só o TIPO da exceção: mensagem crua de exceção não
                // vai para texto exibido/gravado (regra da casa,
                // UserErrorTextTests); o detalhe fica no log do app
                // quando o modo inteiro falha.
                falhas.Add($"{pagina}: {ex.GetType().Name}");
            }
        }
        return (capturadas, falhas);
    }

    // Gravação contida de um PNG da captura: recusa link no destino e
    // nunca trunca arquivo existente (CreateNew) — o mesmo padrão do
    // resumo headless. Separada para ser testável sem janela.
    internal static void GravarPng(BitmapSource bitmap, string caminho)
    {
        AppSettings.EnsureNotLinkFile(caminho);
        var codificador = new PngBitmapEncoder();
        codificador.Frames.Add(BitmapFrame.Create(bitmap));
        using var fluxo = new FileStream(caminho,
            FileMode.CreateNew, FileAccess.Write, FileShare.None);
        codificador.Save(fluxo);
    }

    // Amostra os pixels e conta cores distintas: página real (texto,
    // cartões, fundos) tem centenas; página vazia ou não renderizada
    // tem 1–2. O passo mantém a contagem barata em 1280x820.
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
                cores.Add(pixels[i] | (pixels[i + 1] << 8) | (pixels[i + 2] << 16) | (pixels[i + 3] << 24));
            }
        }
        return cores.Count;
    }
}
