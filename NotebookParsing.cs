using System.Text.RegularExpressions;

namespace ResetExplode;

/// <summary>
/// Parsing puro dos dados brutos do notebook, separado do
/// NotebookCollector (que fala com o WMI ao vivo): a taxa de
/// atualização do painel a partir do racional do EDID, o DeviceID
/// dentro do caminho de associação WMI e o texto de uma propriedade
/// já lida. Funções puras e testáveis sem WMI, no padrão do
/// MonitorId; ilegível vira ausência (null/0), nunca invenção.
/// Nenhum valor é registrado em log: o DeviceID pode conter o
/// número de série de um dispositivo USB.
/// </summary>
public static class NotebookParsing
{
    /// <summary>Taxa vertical do modo (racional Numerador/Denominador
    /// do EDID); ilegível ou fora da faixa plausível de painel
    /// (1–1000 Hz) vira 0 = sem taxa, nunca invenção.</summary>
    internal static int RefreshHz(object? numerator, object? denominator)
    {
        int num = SystemInfoCollector.SafeInt(numerator);
        int den = SystemInfoCollector.SafeInt(denominator);
        if (num <= 0 || den <= 0) return 0;
        long hz = (long)Math.Round((double)num / den);
        return hz is >= 1 and <= 1000 ? (int)hz : 0;
    }

    /// <summary>
    /// DeviceID dentro do caminho de associação WMI
    /// (...Win32_USBController.DeviceID="PCI\\VEN_..."), já
    /// desescapado para casar com o DeviceID lido direto.
    /// </summary>
    internal static string? DeviceIdFromPath(string? path)
    {
        if (string.IsNullOrEmpty(path)) return null;
        Match m = Regex.Match(path, @"DeviceID=""((?:\\.|[^""])*)""");
        if (!m.Success) return null;
        return m.Groups[1].Value
            .Replace(@"\\", "\0", StringComparison.Ordinal)
            .Replace("\\\"", "\"", StringComparison.Ordinal)
            .Replace("\0", @"\", StringComparison.Ordinal);
    }

    /// <summary>Texto de um valor já lido de uma propriedade WMI:
    /// ausência continua ausência, sem formatação nem cultura.</summary>
    internal static string? PropertyText(object? value) => value?.ToString();
}
