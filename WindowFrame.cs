using System.Runtime.InteropServices;

namespace ResetExplode;

/// <summary>
/// Moldura da janela na Direção A (Onda 0, PR2 — estudo de design
/// 2026-12-24, ficha 06): a janela conversa com o Windows 11 pelo
/// DWM — cantos arredondados do sistema e modo escuro imersivo, para
/// menus e diálogos do sistema acompanharem o app. Cada atributo é
/// tentado uma vez, na criação da janela, e falha em silêncio: build
/// sem suporte degrada para a moldura atual, sem erro visível.
///
/// O backdrop Mica (DWMWA_SYSTEMBACKDROP_TYPE = 38, build ≥ 22523)
/// NÃO é aplicado nesta frente: nesta casca o fundo é sólido em toda
/// a janela, então o Mica não apareceria — ligar o atributo sem
/// caminho de luz seria enfeite invisível. Ele entra com a onda da
/// casca, quando o trilho lateral ganhar fundo transparente de
/// verdade. O portão de build dele já fica decidido e vigiado aqui.
/// </summary>
internal static class WindowFrame
{
    private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
    private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
    private const int DWMWCP_ROUND = 2;

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int atributo, ref int valor, int tamanho);

    /// <summary>O que a moldura pode pedir em cada build do Windows:
    /// cantos do DWM a partir da 22000 (Windows 11 inicial) e o tipo
    /// de backdrop a partir da 22523.</summary>
    public static (bool Cantos, bool Backdrop) Decide(int build) =>
        (build >= 22000, build >= 22523);

    public static void Apply(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return;
        int escuro = 1;
        _ = DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref escuro, sizeof(int));
        if (Decide(Environment.OSVersion.Version.Build).Cantos)
        {
            int canto = DWMWCP_ROUND;
            _ = DwmSetWindowAttribute(hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref canto, sizeof(int));
        }
    }
}
