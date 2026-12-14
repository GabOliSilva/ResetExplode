using System.Globalization;

namespace ResetExplode;

/// <summary>
/// Vista de cima da simulação de jogo: rasterização mundo→pixels
/// (time A em branco, time B em cinza) e textos ao vivo. Sem UI: a
/// janela entrega o buffer e copia para o bitmap.
/// </summary>
internal static class SimView
{
    internal const int Background = unchecked((int)0xFF050505);
    internal const int TeamA = unchecked((int)0xFFF5F5F5);
    internal const int TeamB = unchecked((int)0xFF5A5A5A);

    /// <summary>
    /// Preenche o fundo e desenha cada entidade no pixel correspondente.
    /// Fora dos limites não desenha; sobreposição: a última vence.
    /// </summary>
    internal static void Render(int[] pixels, int view, float world,
        float[] xs, float[] ys, byte[] team, int count)
    {
        Array.Fill(pixels, Background);
        float k = view / world;
        for (int i = 0; i < count; i++)
        {
            int px = (int)(xs[i] * k), py = (int)(ys[i] * k);
            if ((uint)px < view && (uint)py < view)
                pixels[py * view + px] = team[i] == 0 ? TeamA : TeamB;
        }
    }

    /// <summary>Status enquanto simula, com o progresso em percentual.</summary>
    internal static string RunningText(double progress, CultureInfo culture) =>
        $"Simulando · {FiniteText.Progress(progress).ToString("P0", culture)}";

    /// <summary>FPS atual da simulação (vazio antes da primeira medição).</summary>
    internal static string FpsText(double fps, CultureInfo culture) =>
        double.IsFinite(fps) && fps > 0 ? $"{fps.ToString("0", culture)} FPS" : "";
}
