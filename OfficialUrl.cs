namespace ResetExplode;

/// <summary>
/// Página oficial só por https absoluto, sem credencial embutida: o
/// Process.Start com UseShellExecute abriria qualquer esquema
/// (file:, ms-*:, caminho executável) se uma fonte futura mudasse.
/// </summary>
internal static class OfficialUrl
{
    internal static bool IsAllowed(string? url) =>
        Uri.TryCreate((url ?? "").Trim(), UriKind.Absolute, out Uri? uri)
        && uri.Scheme == Uri.UriSchemeHttps
        && uri.Host.Length > 0
        && uri.UserInfo.Length == 0;
}
