using System.Diagnostics;

namespace ResetExplode;

/// <summary>
/// Página oficial só por https absoluto, sem credencial embutida: o
/// Process.Start com UseShellExecute abriria qualquer esquema
/// (file:, ms-*:, caminho executável) se uma fonte futura mudasse.
/// Abrir a partir de instância elevada também não pode entregar
/// administrador ao navegador: nesse caso quem abre é o explorer.exe
/// (processo sem elevação do usuário), como já faz o lançador de
/// jogos — o navegador nasce sem privilégio herdado.
/// </summary>
internal static class OfficialUrl
{
    internal static bool IsAllowed(string? url) =>
        Uri.TryCreate((url ?? "").Trim(), UriKind.Absolute, out Uri? uri)
        && uri.Scheme == Uri.UriSchemeHttps
        && uri.Host.Length > 0
        && uri.UserInfo.Length == 0;

    /// <summary>
    /// Plano puro de abertura: null se a URL não é página oficial
    /// segura (inclusive aspas/espaço/controle, que quebrariam o
    /// argumento do explorer). Elevado: explorer abre a URL sem
    /// herdar administrador. Sem elevação: abertura normal do shell.
    /// </summary>
    internal static (string FileName, string Arguments, bool UseShellExecute)? Plan(
        string? url, bool elevated, string explorerPath)
    {
        string clean = (url ?? "").Trim();
        if (!IsAllowed(clean)) return null;
        if (clean.Any(c => c == '"' || char.IsWhiteSpace(c) || char.IsControl(c)))
            return null;
        return elevated
            ? (explorerPath, "\"" + clean + "\"", false)
            : (clean, "", true);
    }

    /// <summary>Abre a página oficial; false se recusada pela regra.</summary>
    internal static bool Open(string? url)
    {
        var plan = Plan(url, Privilege.IsElevated,
            ExternalProcess.ResolveSystemTool("explorer.exe"));
        if (plan == null) return false;
        Process.Start(new ProcessStartInfo(plan.Value.FileName, plan.Value.Arguments)
        {
            UseShellExecute = plan.Value.UseShellExecute,
        })?.Dispose();
        return true;
    }
}
