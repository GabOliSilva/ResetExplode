namespace ResetExplode;

/// <summary>
/// Regras do aviso de canto (toast): quanto tempo fica na tela e o texto
/// anunciado ao leitor de tela. O aviso some sozinho e não recebe foco,
/// então texto longo precisa de mais tempo e o anúncio vai pela região
/// ao vivo da janela principal, não pelo contêiner do toast.
/// </summary>
internal static class ToastRules
{
    internal const int MinSeconds = 5;
    internal const int MaxSeconds = 15;

    /// <summary>5 s até 80 caracteres; depois +60 ms por caractere, teto de 15 s.</summary>
    internal static TimeSpan Duration(string? title, string? text)
    {
        int chars = (title?.Length ?? 0) + (text?.Length ?? 0);
        double seconds = MinSeconds + Math.Max(0, chars - 80) * 0.06;
        return TimeSpan.FromSeconds(Math.Min(MaxSeconds, seconds));
    }

    internal static string Announcement(string? title, string? text)
    {
        string t = (title ?? "").Trim();
        string body = (text ?? "").Trim();
        if (t.Length == 0) return body;
        if (body.Length == 0) return t;
        return t.EndsWith('.') ? $"{t} {body}" : $"{t}. {body}";
    }
}
