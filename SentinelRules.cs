namespace ResetExplode;

/// <summary>
/// Sentinela opt-in: caixa-preta automática da sessão de sensores.
/// Desligada por padrão (grava 1 linha/s em disco, só com o programa
/// aberto). Ligada, arma a gravação ao abrir e, ao encher as 2 horas,
/// guarda o CSV da janela cheia e rearma — sem apagar evidência
/// recuperada aguardando exportação.
/// </summary>
internal static class SentinelRules
{
    /// <summary>CSVs de janelas cheias guardados na rotação.</summary>
    internal const int KeepRotatedCsv = 5;

    internal const string RotatedPrefix = "sessao-sentinela-";

    /// <summary>Status da rotacao: so afirma CSV guardado se gravou.</summary>
    internal static string RotatedStatus(bool saved) => saved
        ? "Sentinela: janela de 2 h guardada em CSV e nova gravação armada."
        : "Sentinela: não consegui guardar o CSV da janela de 2 h; " +
          "nova gravação armada.";

    /// <summary>
    /// Arma sozinho só com opt-in, sem gravação em curso e sem sessão
    /// recuperada aguardando exportação (armar por cima apagaria a
    /// evidência do episódio anterior).
    /// </summary>
    internal static bool ShouldAutoArm(bool enabled, bool isRecording,
        bool recoveredPending) =>
        enabled && !isRecording && !recoveredPending;

    /// <summary>Nome do CSV da janela cheia, ordenável pelo carimbo.</summary>
    internal static string RotatedFileName(DateTimeOffset at) =>
        RotatedPrefix +
        at.ToString("yyyyMMdd-HHmmss",
            System.Globalization.CultureInfo.InvariantCulture) + ".csv";

    /// <summary>
    /// Arquivos de rotação a apagar para manter só os mais recentes.
    /// Só nomes no formato exato da sentinela entram; qualquer outro
    /// arquivo da pasta é ignorado (nunca apagado).
    /// </summary>
    internal static List<string> FilesToPrune(
        IEnumerable<string> fileNames, int keep = KeepRotatedCsv)
    {
        var rotated = fileNames
            .Where(IsRotatedFileName)
            .OrderByDescending(n => n, StringComparer.Ordinal)
            .ToList();
        return rotated.Skip(Math.Max(0, keep)).ToList();
    }

    /// <summary>Teto de nomes examinados na pasta do programa ao
    /// rotacionar (gravável pelo usuário; o normal é dezenas).</summary>
    internal const int MaxFolderScan = 5_000;

    /// <summary>
    /// Como <see cref="FilesToPrune"/>, mas parando de enumerar no
    /// teto: truncando, não apaga nada — sem enxergar todos os
    /// nomes não dá para saber quais são os mais recentes (falha
    /// fechada, igual à limpeza de cópias corrompidas).
    /// </summary>
    internal static List<string> FilesToPruneCapped(
        IEnumerable<string> fileNames, int keep, int maxScan,
        out bool truncated)
    {
        var names = AppInstaller.TakeCapped(
            fileNames, maxScan, out truncated);
        return truncated
            ? new List<string>()
            : FilesToPrune(names, keep);
    }

    internal static bool IsRotatedFileName(string? name)
    {
        if (name == null || !name.StartsWith(RotatedPrefix, StringComparison.Ordinal) ||
            !name.EndsWith(".csv", StringComparison.Ordinal)) return false;
        string stamp = name[RotatedPrefix.Length..^4];
        return stamp.Length == 15 && stamp[8] == '-' &&
            stamp[..8].All(char.IsAsciiDigit) &&
            stamp[9..].All(char.IsAsciiDigit);
    }
}
