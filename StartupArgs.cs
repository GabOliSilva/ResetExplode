namespace ResetExplode;

/// <summary>
/// Argumentos de arranque em lista fechada. Hoje só --versao (smoke do
/// binário publicado: imprime a versão e sai, sem janela, rede ou
/// administrador). Qualquer outra coisa segue o fluxo normal.
/// </summary>
internal static class StartupArgs
{
    internal const string VersionArgument = "--versao";

    internal static bool IsVersionRequest(IReadOnlyList<string> args) =>
        args.Count == 1 &&
        string.Equals(args[0], VersionArgument, StringComparison.Ordinal);

    internal static string VersionText(Version? version) =>
        version == null ? "RESET EXPLODE" : $"RESET EXPLODE {version.ToString(3)}";
}
