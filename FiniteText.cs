using System.Globalization;

namespace ResetExplode;

/// <summary>
/// Formatação de números exibíveis: valor não finito ou negativo nunca
/// vira "NaN"/"∞" na tela, no relatório ou no histórico — vira "—".
/// </summary>
internal static class FiniteText
{
    /// <summary>Valor é uma nota/medição exibível (finito e não negativo).</summary>
    internal static bool IsScore(double? value) =>
        value is double v && double.IsFinite(v) && v >= 0;

    /// <summary>Número formatado, ou "—" quando não finito/negativo.</summary>
    internal static string Num(double value, string format, CultureInfo culture) =>
        double.IsFinite(value) && value >= 0 ? value.ToString(format, culture) : "—";

    /// <summary>Medição que só existe positiva (FPS, frametime, 1% low,
    /// nota): zero é "sem leitura", nunca medição exibida.</summary>
    internal static string Positive(double value, string format, CultureInfo culture) =>
        double.IsFinite(value) && value > 0 ? value.ToString(format, culture) : "—";

    /// <summary>Nota opcional formatada, ou "—" quando ausente/inválida.</summary>
    internal static string Score(double? value, string format, CultureInfo culture) =>
        IsScore(value) ? value!.Value.ToString(format, culture) : "—";

    /// <summary>
    /// Variação com sinal ("+3,5", "-2,0") sem sinal em zero
    /// arredondado: variação de -0,04% exibida com uma casa virava
    /// "-0,0%" (e +0,04% virava "+0,0%"), sugerindo movimento onde a
    /// própria exibição diz zero. Arredondando para zero nas casas
    /// exibidas, o sinal some; fora isso, formato e sinal são os de
    /// sempre. Valor não finito vira "—".
    /// </summary>
    internal static string SignedDelta(double value, int decimals,
        string format, CultureInfo culture)
    {
        if (!double.IsFinite(value)) return "—";
        if (Math.Round(value, decimals, MidpointRounding.AwayFromZero) == 0)
            return 0.0.ToString(format, culture);
        return (value > 0 ? "+" : "") + value.ToString(format, culture);
    }

    /// <summary>
    /// Duração "minutos:segundos" com minutos TOTAIS e sem negativo:
    /// o formato mm:ss do TimeSpan usa o componente 0–59, então
    /// 65 min exibiam "05:00" (volta a zero na hora cheia) e duração
    /// negativa de relógio ajustado exibiam "-59:xx".
    /// </summary>
    internal static string MinutesSeconds(TimeSpan duration, bool padMinutes = false)
    {
        if (duration < TimeSpan.Zero) duration = TimeSpan.Zero;
        long minutes = (long)duration.TotalMinutes;
        return padMinutes
            ? $"{minutes:00}:{duration.Seconds:00}"
            : $"{minutes}:{duration.Seconds:00}";
    }

    /// <summary>Progresso saneado 0–1 (não finito vira 0).</summary>
    internal static double Progress(double progress) =>
        double.IsFinite(progress) ? Math.Clamp(progress, 0, 1) : 0;
}
