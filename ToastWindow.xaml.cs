using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace ResetExplode;

/// <summary>Aviso no canto inferior direito da tela (dispositivo conectado/removido). Não rouba o foco.</summary>
public partial class ToastWindow : Window
{
    private readonly DispatcherTimer _hide = new();

    public ToastWindow()
    {
        InitializeComponent();
        SourceInitialized += (_, _) =>
        {
            var h = new WindowInteropHelper(this).Handle;
            _ = SetWindowLong(h, -20, GetWindowLong(h, -20) | 0x80 | 0x8000000); // WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE
        };
        SizeChanged += (_, _) => Place();
        _hide.Tick += (_, _) => { _hide.Stop(); FadeOut(() => { Hide(); Slide.Y = 12; }); };
    }

    /// <summary>Mostra (ou atualiza, se já visível) o aviso pelo tempo de leitura do texto. icon: glifo Segoe MDL2.</summary>
    public void Notify(string title, string text, string icon)
    {
        TTitle.Text = title;
        TText.Text = text;
        TIcon.Text = icon;
        if (!IsVisible) { Show(); Place(); }
        FadeIn();
        _hide.Interval = ToastRules.Duration(title, text);
        _hide.Stop();
        _hide.Start();
    }

    private void Place()
    {
        var wa = SystemParameters.WorkArea;
        (Left, Top) = OverlayPlacement.Toast(wa.Right, wa.Bottom, ActualWidth, ActualHeight);
    }

    // Movimento do aviso (estudo v2, secao 6.4.8): entrada em 180 ms com
    // opacidade 0->1 e Y +12->0 (saida suave); saida em 150 ms com
    // opacidade 1->0 e Y 0->+8 (saida discreta). Sem deslize lateral e
    // sem escala. Lido a cada aviso: alternar a preferencia do Windows
    // com o app aberto vale sem reiniciar; com movimento reduzido, a
    // troca e seca (secao 6.7), sem opacidade nem deslocamento.
    private void FadeIn()
    {
        int ms = MotionRules.FadeDurationMs(SystemParameters.ClientAreaAnimation);
        if (ms == 0)
        {
            BeginAnimation(OpacityProperty, null);
            Slide.BeginAnimation(TranslateTransform.YProperty, null);
            Opacity = 1;
            Slide.Y = 0;
            return;
        }
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        BeginAnimation(OpacityProperty,
            new DoubleAnimation(1, TimeSpan.FromMilliseconds(ms)) { EasingFunction = ease });
        Slide.BeginAnimation(TranslateTransform.YProperty,
            new DoubleAnimation(0, TimeSpan.FromMilliseconds(ms)) { EasingFunction = ease });
    }

    private void FadeOut(Action done)
    {
        int gate = MotionRules.FadeDurationMs(SystemParameters.ClientAreaAnimation);
        int ms = gate == 0 ? 0 : 150;
        if (ms == 0)
        {
            BeginAnimation(OpacityProperty, null);
            Slide.BeginAnimation(TranslateTransform.YProperty, null);
            Opacity = 0;
            done();
            return;
        }
        var ease = new QuadraticEase { EasingMode = EasingMode.EaseIn };
        var fade = new DoubleAnimation(0, TimeSpan.FromMilliseconds(ms)) { EasingFunction = ease };
        fade.Completed += (_, _) => done();
        BeginAnimation(OpacityProperty, fade);
        Slide.BeginAnimation(TranslateTransform.YProperty,
            new DoubleAnimation(8, TimeSpan.FromMilliseconds(ms)) { EasingFunction = ease });
    }

    [DllImport("user32.dll")] private static extern int GetWindowLong(IntPtr h, int index);
    [DllImport("user32.dll")] private static extern int SetWindowLong(IntPtr h, int index, int value);
}
