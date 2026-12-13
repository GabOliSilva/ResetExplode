namespace ResetExplode;

/// <summary>
/// Matemática dos efeitos de iluminação (HSV, matiz por carga/temperatura,
/// respiração, arco-íris, brilho e suavização do sensor), sem interface.
/// </summary>
internal static class LightEffects
{
    /// <summary>HSV para RGB; matiz em graus (dá a volta), saturação e valor limitados a 0–1.</summary>
    internal static (byte R, byte G, byte B) Hsv(double h, double s, double v)
    {
        if (!double.IsFinite(h)) h = 0;
        s = double.IsFinite(s) ? Math.Clamp(s, 0, 1) : 0;
        v = double.IsFinite(v) ? Math.Clamp(v, 0, 1) : 0;
        h = ((h % 360) + 360) % 360;
        double c = v * s, x = c * (1 - Math.Abs(h / 60 % 2 - 1)), m = v - c;
        (double r, double g, double b) = h switch
        {
            < 60 => (c, x, 0.0), < 120 => (x, c, 0.0), < 180 => (0.0, c, x),
            < 240 => (0.0, x, c), < 300 => (x, 0.0, c), _ => (c, 0.0, x)
        };
        return ((byte)Math.Round((r + m) * 255), (byte)Math.Round((g + m) * 255), (byte)Math.Round((b + m) * 255));
    }

    /// <summary>Matiz da carga: verde (120°) sem carga, vermelho (0°) a 100%.</summary>
    internal static double HueForLoad(double loadPercent) =>
        120 * (1 - Math.Clamp(double.IsFinite(loadPercent) ? loadPercent / 100.0 : 0, 0, 1));

    /// <summary>Matiz da temperatura: azul (240°) a 35 °C ou menos, vermelho (0°) a 85 °C ou mais.</summary>
    internal static double HueForTemperature(double celsius) =>
        240 * (1 - Math.Clamp(double.IsFinite(celsius) ? (celsius - 35) / 50.0 : 0, 0, 1));

    /// <summary>Fator da respiração no instante t (nunca apaga de vez: mínimo de 4%).</summary>
    internal static double BreathFactor(double seconds, double speed)
    {
        double k = 0.5 - 0.5 * Math.Cos(2 * Math.PI * (0.1 * speed) * seconds);
        return 0.04 + 0.96 * k;
    }

    /// <summary>Matiz do arco-íris de um LED pela posição dele no dispositivo e pelo tempo.</summary>
    internal static double RainbowHue(double ledX, double seconds, double speed) =>
        ledX * 360 + seconds * speed * 36;

    /// <summary>Cor multiplicada por um fator de brilho limitado a 0–1.</summary>
    internal static (byte R, byte G, byte B) Scale((byte R, byte G, byte B) color, double factor)
    {
        double k = double.IsFinite(factor) ? Math.Clamp(factor, 0, 1) : 0;
        return ((byte)(color.R * k), (byte)(color.G * k), (byte)(color.B * k));
    }

    /// <summary>Suavização exponencial do valor do sensor; primeira leitura entra direto.</summary>
    internal static float Smooth(float current, float raw) =>
        float.IsNaN(current) ? raw : current + (raw - current) * 0.08f;
}
