namespace ResetExplode;

/// <summary>
/// Categoria fechada de quem acordou o PC. O texto bruto do
/// Power-Troubleshooter 1 ("Wake Source") traz nome de dispositivo,
/// tarefa agendada e caminho: nunca entra no app, no histórico nem no
/// pacote anonimizado — só esta categoria, classificada na origem.
/// </summary>
internal enum WakeSourceCategory
{
    Desconhecida,
    Botao,
    Timer,
    Rede,
    Dispositivo,
    Tampa,
    Sistema,
}

internal static class WakeSource
{
    /// <summary>Classifica o texto bruto e o descarta; sem trecho reproduzido.</summary>
    internal static WakeSourceCategory Classify(string? raw)
    {
        string text = (raw ?? "").Trim().ToLowerInvariant();
        if (text.Length == 0 || text is "unknown" or "desconhecido" or "desconhecida")
            return WakeSourceCategory.Desconhecida;
        if (ContainsAny(text, "power button", "botão de energia", "botao de energia",
                "botão ligar", "botao ligar"))
            return WakeSourceCategory.Botao;
        if (ContainsAny(text, "timer", "scheduled task", "tarefa agendada",
                "wake timer", "temporizador"))
            return WakeSourceCategory.Timer;
        if (ContainsAny(text, "network", "ethernet", "wi-fi", "wifi", "rede",
                "wake on lan", "magic packet"))
            return WakeSourceCategory.Rede;
        if (ContainsAny(text, "lid", "tampa"))
            return WakeSourceCategory.Tampa;
        if (ContainsAny(text, "usb", "keyboard", "mouse", "teclado", "hid",
                "bluetooth", "device", "dispositivo"))
            return WakeSourceCategory.Dispositivo;
        if (ContainsAny(text, "acpi", "system", "sistema", "fixed feature",
                "gpe", "embedded controller"))
            return WakeSourceCategory.Sistema;
        return WakeSourceCategory.Desconhecida;
    }

    /// <summary>Rótulo curto e seguro; desconhecida não inventa causa.</summary>
    internal static string Label(WakeSourceCategory category) => category switch
    {
        WakeSourceCategory.Botao => "botão de energia",
        WakeSourceCategory.Timer => "timer/tarefa agendada",
        WakeSourceCategory.Rede => "rede",
        WakeSourceCategory.Dispositivo => "dispositivo (USB/teclado/mouse)",
        WakeSourceCategory.Tampa => "tampa",
        WakeSourceCategory.Sistema => "sistema/ACPI",
        _ => "",
    };

    private static bool ContainsAny(string text, params string[] needles) =>
        needles.Any(n => text.Contains(n, StringComparison.Ordinal));
}
