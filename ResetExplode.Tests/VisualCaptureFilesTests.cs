using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Contenção da gravação dos PNGs da captura visual (veto do Fiscal
/// 1001, D1): GravarPng usa CreateNew + recusa de link — gravar por
/// cima de um PNG pré-existente na pasta de saída tem de FALHAR, não
/// truncar arquivo alheio. O bitmap de teste é um retângulo sólido
/// renderizado na hora, numa thread STA própria: nenhum recurso do
/// app é tocado (é justamente o toque em recurso pack que não
/// funciona em processo de teste).
/// </summary>
public sealed class VisualCaptureFilesTests
{
    [Fact]
    public void GravarPng_NaoTruncaArquivoExistente()
    {
        string pasta = Path.Combine(Path.GetTempPath(),
            "reset-captura-teste-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(pasta);
        try
        {
            string caminho = Path.Combine(pasta, "PageDash.png");
            File.WriteAllText(caminho, "conteúdo pré-existente");

            Exception? erro = null;
            var fio = new Thread(() =>
            {
                try
                {
                    var borda = new Border
                    {
                        Background = Brushes.DarkSlateBlue,
                        Width = 64,
                        Height = 64,
                    };
                    borda.Measure(new Size(64, 64));
                    borda.Arrange(new Rect(0, 0, 64, 64));
                    borda.UpdateLayout();
                    var bitmap = new RenderTargetBitmap(64, 64, 96, 96, PixelFormats.Pbgra32);
                    bitmap.Render(borda);
                    bitmap.Freeze();
                    MainWindow.GravarPng(bitmap, caminho);
                }
                catch (Exception ex)
                {
                    erro = ex;
                }
            });
            fio.SetApartmentState(ApartmentState.STA);
            fio.IsBackground = true;
            fio.Start();
            Assert.True(fio.Join(TimeSpan.FromSeconds(60)), "A gravação de teste não terminou.");
            Assert.IsType<IOException>(erro);
            Assert.Equal("conteúdo pré-existente", File.ReadAllText(caminho));
        }
        finally
        {
            Directory.Delete(pasta, recursive: true);
        }
    }

    [Fact]
    public void GravarPng_GravaQuandoDestinoLivre()
    {
        string pasta = Path.Combine(Path.GetTempPath(),
            "reset-captura-teste-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(pasta);
        try
        {
            string caminho = Path.Combine(pasta, "PageDash.png");
            Exception? erro = null;
            var fio = new Thread(() =>
            {
                try
                {
                    var borda = new Border
                    {
                        Background = Brushes.DarkSlateBlue,
                        Width = 64,
                        Height = 64,
                    };
                    borda.Measure(new Size(64, 64));
                    borda.Arrange(new Rect(0, 0, 64, 64));
                    borda.UpdateLayout();
                    var bitmap = new RenderTargetBitmap(64, 64, 96, 96, PixelFormats.Pbgra32);
                    bitmap.Render(borda);
                    bitmap.Freeze();
                    MainWindow.GravarPng(bitmap, caminho);
                }
                catch (Exception ex)
                {
                    erro = ex;
                }
            });
            fio.SetApartmentState(ApartmentState.STA);
            fio.IsBackground = true;
            fio.Start();
            Assert.True(fio.Join(TimeSpan.FromSeconds(60)), "A gravação de teste não terminou.");
            Assert.True(erro is null, $"Gravação livre falhou: {erro}");
            Assert.True(new FileInfo(caminho).Length > 0, "PNG gravado vazio.");
        }
        finally
        {
            Directory.Delete(pasta, recursive: true);
        }
    }
}
