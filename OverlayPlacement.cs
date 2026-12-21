using System.Globalization;

namespace ResetExplode;

/// <summary>
/// Posicionamento e estado de apresentação puros do overlay e do toast.
/// Sem WPF/Win32: as janelas leem monitor/área de trabalho e aplicam.
/// </summary>
internal static class OverlayPlacement
{
    /// <summary>Margem do overlay em pixels: 12 × escala de DPI, arredondada.</summary>
    internal static int Margin(double dpiScale) => (int)Math.Round(12 * dpiScale);

    /// <summary>
    /// Canto do monitor (TL/TR/BL/BR) em pixels do mesmo sistema de
    /// coordenadas. Canto inválido cai para esquerda/topo.
    /// </summary>
    internal static (int X, int Y) Corner(
        string? corner, int left, int top, int right, int bottom,
        int width, int height, int margin)
    {
        int x = corner != null && corner.EndsWith('R') ? right - width - margin : left + margin;
        int y = corner != null && corner.StartsWith('B') ? bottom - height - margin : top + margin;
        return (x, y);
    }

    /// <summary>Segue a janela ativa? Não se for nula ou do próprio processo.</summary>
    internal static bool ShouldTrack(bool hasWindow, uint processId, int ownProcessId) =>
        hasWindow && processId != (uint)ownProcessId;

    /// <summary>Posição do toast: canto inferior direito da área de trabalho, margem 16.</summary>
    internal static (double Left, double Top) Toast(
        double workRight, double workBottom, double width, double height) =>
        (workRight - width - 16, workBottom - height - 16);

    /// <summary>Estado de apresentação do overlay (visibilidades e textos).</summary>
    internal sealed record ViewState(
        bool FpsRow, bool Fps, bool FrameTime, double FrameTimeMarginLeft,
        double FrameTimeMarginBottom, bool Low, bool Graph,
        string FpsText, string FrameTimeText, string LowText,
        string Footer, bool FooterVisible, bool RowsVisible,
        bool DetectionError = false);

    /// <summary>Monta o estado a partir das chaves escolhidas e das estatísticas.</summary>
    internal static ViewState BuildView(
        FrameStats? f, int lineCount, IReadOnlySet<string> show, string? extra,
        CultureInfo culture, string? error = null)
    {
        bool fps = show.Contains("fps"), ft = show.Contains("frametime");
        string fpsText, frameTimeText, lowText;
        if (f != null)
        {
            fpsText = FiniteText.Positive(f.Fps, "0", culture);
            frameTimeText = $"{FiniteText.Positive(f.FrameTimeMs, "0.0", culture)} ms";
            lowText = $"1% low (10 s) {FiniteText.Positive(f.Low1Fps, "0", culture)}";
        }
        else if (error != null)
        {
            // J19 (ficha-overlay): erro de detecção (ETW) não pode ter a
            // mesma cara do "sem jogo" dentro da janela — a linha do 1% low
            // vira o aviso de detecção indisponível e a janela pinta o
            // estado com a cor de erro. Só apresentação: quem detecta o
            // erro é o FrameMonitor, que já expõe FrameMonitor.Error.
            fpsText = "—";
            frameTimeText = fps ? "" : "— ms";
            lowText = "detecção indisponível";
        }
        else
        {
            fpsText = "—";
            frameTimeText = fps ? "" : "— ms";
            lowText = "aguardando jogo";
        }
        var foot = new List<string>();
        if (show.Contains("game") && f != null) foot.Add(f.ProcessName);
        if (extra != null) foot.Add(extra);
        return new ViewState(
            fps || ft, fps, ft, fps ? 12 : 0, fps ? 4 : 0,
            show.Contains("low1"), show.Contains("graph"),
            fpsText, frameTimeText, lowText,
            string.Join("  ·  ", foot), foot.Count > 0, lineCount > 0,
            error != null && f == null);
    }
}

