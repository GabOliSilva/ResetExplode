namespace ResetExplode;

/// <summary>
/// Geometria pura dos gráficos desenhados à mão (temperatura do stress e
/// frametime do overlay): escala, grade, limites e pontos das séries.
/// Sem WPF: as janelas só criam linhas/polígonos com as coordenadas.
/// Valor não finito de sensor cai na base, nunca vira coordenada NaN.
/// </summary>
internal static class ChartGeometry
{
    /// <summary>Layout do gráfico de temperatura pronto para desenhar.</summary>
    internal sealed record TempLayout(
        double Left, double Top, double PlotHeight,
        IReadOnlyList<(double Value, double Y)> Ticks,
        double CpuLimitY, double GpuLimitY,
        IReadOnlyList<(double X, double Y)> Cpu,
        IReadOnlyList<(double X, double Y)> Gpu);

    /// <summary>
    /// Gráfico de temperatura: escala de 20 °C até pelo menos 110 °C (ou
    /// maior limite + 10), grade a cada 20 °C e séries alinhadas à direita
    /// numa janela de <paramref name="capacity"/> amostras. Área pequena
    /// demais rende null (nada a desenhar). Série com menos de 2 pontos
    /// vem vazia.
    /// </summary>
    internal static TempLayout? Temperature(
        double width, double height, double cpuLimit, double gpuLimit,
        IReadOnlyList<double> cpu, IReadOnlyList<double> gpu, int capacity)
    {
        if (width < 50 || height < 40 || capacity < 2) return null;
        const double left = 36, top = 6, bottom = 6;
        double plotW = width - left, plotH = height - top - bottom;
        double limit = Math.Max(Finite(cpuLimit), Finite(gpuLimit));
        double yMin = 20, yMax = Math.Max(110, limit + 10);
        double Y(double v)
        {
            double clamped = double.IsFinite(v) ? Math.Clamp(v, yMin, yMax) : yMin;
            return top + plotH * (1 - (clamped - yMin) / (yMax - yMin));
        }

        var ticks = new List<(double, double)>();
        for (double v = yMin; v <= yMax; v += 20) ticks.Add((v, Y(v)));

        double step = plotW / (capacity - 1);
        List<(double, double)> Series(IReadOnlyList<double> data)
        {
            var points = new List<(double, double)>();
            if (data.Count < 2) return points;
            int offset = capacity - data.Count; // alinha à direita
            for (int i = 0; i < data.Count; i++)
                points.Add((left + (offset + i) * step, Y(data[i])));
            return points;
        }

        return new TempLayout(left, top, plotH, ticks, Y(cpuLimit), Y(gpuLimit),
                              Series(cpu), Series(gpu));
    }

    /// <summary>
    /// Pontos do gráfico de frametime do overlay: escala pelo maior valor
    /// ou pelo dobro da média (mostra picos sem achatar o normal), pico
    /// acima da escala cortado no topo. Menos de 2 amostras, ou série sem
    /// valor positivo finito, rende lista vazia.
    /// </summary>
    internal static List<(double X, double Y)> FrameTimes(
        IReadOnlyList<double>? frameTimes, double width, double height)
    {
        var points = new List<(double, double)>();
        if (frameTimes == null || frameTimes.Count < 2) return points;
        var finite = frameTimes.Where(double.IsFinite).ToList();
        if (finite.Count == 0) return points;
        double max = Math.Max(finite.Max(), finite.Average() * 2);
        if (max <= 0) return points;
        double step = width / (frameTimes.Count - 1);
        for (int i = 0; i < frameTimes.Count; i++)
        {
            double ratio = double.IsFinite(frameTimes[i])
                ? Math.Clamp(frameTimes[i] / max, 0, 1)
                : 0;
            points.Add((i * step, height - 1 - (height - 2) * ratio));
        }
        return points;
    }

    private static double Finite(double v) => double.IsFinite(v) ? v : 0;
}
