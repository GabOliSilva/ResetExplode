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
/// que ela ficou visível, mede/arranja no tamanho de captura e grava
/// um PNG com RenderTargetBitmap. A janela NUNCA é mostrada: sem
/// Show(), o Loaded não dispara (nada de driver de sensores, WMI,
/// update ou hotkey) e as páginas vêm no estado inicial — serve para
/// conferir casca, layout, tipografia e espaçamento, não página
/// povoada. Guarda anti-branco: PNG com menos de
/// MinimoCoresDistintas cores distintas amostradas é falha nomeada
/// da página, nunca captura válida. Páginas ScrollViewer têm o
/// conteúdo interno renderizado (a viewport cortaria a página);
/// conteúdo mais alto que a captura é cortado, limite conhecido.
/// Quem chama é o modo headless --capturar-paginas do App, DENTRO do
/// processo do app: recurso pack://application resolve contra o
/// assembly de entrada, e num processo de teste (testhost) a janela
/// nem constrói — provado nos dispatches de 2026-12-21.
/// </summary>
public partial class MainWindow
{
    private const int CapturaLargura = 1280;
    private const int CapturaAltura = 820;
    private const int MinimoCoresDistintas = 24;

    internal (List<string> Capturadas, List<string> Falhas) CapturarPaginas(string pasta)
    {
        Directory.CreateDirectory(pasta);
        var capturadas = new List<string>();
        var falhas = new List<string>();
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

                // O construtor liga um timer de 1 s que muta textos no
                // mesmo Dispatcher: escoar a fila antes de medir reduz
                // a corrida entre o Tick e a captura.
                Dispatcher.Invoke(DispatcherPriority.ApplicationIdle, new Action(() => { }));

                alvo.Measure(new Size(CapturaLargura, CapturaAltura));
                alvo.Arrange(new Rect(0, 0, CapturaLargura, CapturaAltura));
                alvo.UpdateLayout();

                var bitmap = new RenderTargetBitmap(
                    CapturaLargura, CapturaAltura, 96, 96, PixelFormats.Pbgra32);
                bitmap.Render(alvo);

                int distintas = CoresDistintas(bitmap);
                var codificador = new PngBitmapEncoder();
                codificador.Frames.Add(BitmapFrame.Create(bitmap));
                using (var fluxo = File.Create(Path.Combine(pasta, pagina + ".png")))
                    codificador.Save(fluxo);

                if (distintas < MinimoCoresDistintas)
                    falhas.Add($"{pagina}: PNG quase em branco ({distintas} cores distintas)");
                else
                    capturadas.Add(pagina);
            }
            catch (Exception ex)
            {
                falhas.Add($"{pagina}: {ex.GetType().Name}: {ex.Message}");
            }
        }
        return (capturadas, falhas);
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
