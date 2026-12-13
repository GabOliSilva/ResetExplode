namespace ResetExplode;

/// <summary>
/// Quadro de iluminação puro: cor de cada LED por efeito e política de
/// reenvio aos dispositivos. Sem UI, relógio nem backend: a janela coleta
/// tempo, brilho e sensor, e só envia quando a política permite.
/// </summary>
internal static class LightFrame
{
    /// <summary>Intervalo máximo sem reenviar cores iguais (o fabricante retoma as luzes).</summary>
    internal const long ResendSameColorsMs = 2000;

    /// <summary>Efeito dirigido por sensor ao vivo (temperatura ou carga).</summary>
    internal static bool IsLiveEffect(string? effect) => effect is "cpu" or "gpu" or "load";

    /// <summary>
    /// Cor "ao vivo" e texto de estado a partir do valor do sensor.
    /// Sensor indisponível: azul escuro de aviso, como antes.
    /// </summary>
    internal static ((byte R, byte G, byte B) Color, string Text) Live(string effect, float? value)
    {
        if (value == null) return ((0, 0, 40), "Sensor indisponível.");
        float v = value.Value;
        return effect == "load"
            ? (LightEffects.Hsv(LightEffects.HueForLoad(v), 1, 1), $"CPU {v:0}% de carga")
            : (LightEffects.Hsv(LightEffects.HueForTemperature(v), 1, 1),
               $"{(effect == "cpu" ? "CPU" : "GPU")} {v:0} °C");
    }

    /// <summary>
    /// Cor final de um LED: efeito aplicado sobre a cor base (ou a cor ao
    /// vivo) e depois o brilho. Efeito desconhecido cai na cor estática;
    /// "off" apaga mesmo com brilho alto. Comparação ordinal, como antes.
    /// </summary>
    internal static (byte R, byte G, byte B) ColorFor(
        string? effect,
        (byte R, byte G, byte B) baseColor,
        (byte R, byte G, byte B)? live,
        double ledX, double seconds, double speed, double bright)
    {
        (byte R, byte G, byte B) color = effect switch
        {
            "breath" => LightEffects.Scale(baseColor, LightEffects.BreathFactor(seconds, speed)),
            "rainbow" => LightEffects.Hsv(LightEffects.RainbowHue(ledX, seconds, speed), 1, 1),
            "cpu" or "gpu" or "load" => live ?? (0, 0, 0),
            "off" => (0, 0, 0),
            _ => baseColor,
        };
        return LightEffects.Scale(color, bright);
    }

    /// <summary>
    /// Intervalo mínimo do backend ainda não vencido: nem montar as cores.
    /// Sem envio anterior nunca bloqueia; fronteira exata libera.
    /// </summary>
    internal static bool IsThrottled(bool haveLast, long elapsedMs, long minIntervalMs) =>
        haveLast && elapsedMs < minIntervalMs;

    /// <summary>
    /// Cores iguais às do último envio há menos de
    /// <see cref="ResendSameColorsMs"/>: não reenviar. Na fronteira reenvia,
    /// para o programa do fabricante não retomar as luzes.
    /// </summary>
    internal static bool IsDuplicateWithinWindow(bool haveLast, long elapsedMs, bool colorsEqual) =>
        haveLast && elapsedMs < ResendSameColorsMs && colorsEqual;
}
