namespace ResetExplode;

/// <summary>
/// Argumentos de arranque em lista fechada: --versao (smoke do binário
/// publicado: imprime a versão e sai) e --resumo-historico &lt;arquivo&gt;
/// (resumo de suporte em texto, sem janela). Nenhum dos dois usa rede ou
/// administrador. Qualquer outra coisa segue o fluxo normal.
/// </summary>
internal static class StartupArgs
{
    internal const string VersionArgument = "--versao";
    internal const string HeadlessReportArgument = "--resumo-historico";

    internal static bool IsVersionRequest(IReadOnlyList<string> args) =>
        args.Count == 1 &&
        string.Equals(args[0], VersionArgument, StringComparison.Ordinal);

    /// <summary>
    /// Só exatamente "--resumo-historico &lt;caminho&gt;" com caminho não
    /// vazio e sem curinga vira pedido headless; o resto abre a janela.
    /// </summary>
    internal static bool TryParseHeadlessReport(
        IReadOnlyList<string> args, out string path)
    {
        path = "";
        if (args.Count != 2 ||
            !string.Equals(args[0], HeadlessReportArgument, StringComparison.Ordinal))
            return false;
        string candidate = args[1].Trim();
        if (candidate.Length == 0 || candidate.Length > 1024 ||
            candidate.Contains('*', StringComparison.Ordinal) ||
            candidate.Contains('?', StringComparison.Ordinal) ||
            candidate.StartsWith("--", StringComparison.Ordinal))
            return false;
        path = candidate;
        return true;
    }

    internal static string VersionText(Version? version) =>
        version == null ? "RESET EXPLODE" : $"RESET EXPLODE {version.ToString(3)}";
}
