namespace ResetExplode;

/// <summary>
/// Argumentos de arranque em lista fechada: --versao (smoke do binário
/// publicado: imprime a versão e sai), --resumo-historico &lt;arquivo&gt;
/// (resumo de suporte em texto, sem janela), --capturar-paginas &lt;pasta&gt;
/// (captura visual das páginas em PNG, sem mostrar a janela) e os tokens da atualização
/// automática (ajudante que troca o executável, confirmação da versão
/// nova e aviso de reversão) e o modo-serviço de sensores
/// (--sensor-service: o próprio binário hospedando o serviço leitor,
/// lançado pelo gerenciador de serviços do Windows). Nenhum usa rede
/// ou administrador. Os
/// tokens da atualização não aceitam caminho nem comando da linha de
/// comando (o ajudante lê o journal gravado pelo próprio programa);
/// os modos headless aceitam só o caminho de saída fechado de cada
/// um, com a contenção descrita no parse. Qualquer outra coisa segue
/// o fluxo normal.
/// </summary>
internal static class StartupArgs
{
    internal const string VersionArgument = "--versao";
    internal const string HeadlessReportArgument = "--resumo-historico";
    internal const string VisualCaptureArgument = "--capturar-paginas";
    internal const string SensorServiceArgument = "--sensor-service";

    internal static bool IsVersionRequest(IReadOnlyList<string> args) =>
        args.Count == 1 &&
        string.Equals(args[0], VersionArgument, StringComparison.Ordinal);

    /// <summary>
    /// Só exatamente "--resumo-historico &lt;caminho&gt;.txt" com caminho
    /// não vazio e sem curinga vira pedido headless; o resto abre a
    /// janela. Extensão fechada: atalho/script adulterado não aponta o
    /// resumo para cima de executável, configuração ou documento alheio.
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
            candidate.StartsWith("--", StringComparison.Ordinal) ||
            !candidate.EndsWith(".txt", StringComparison.OrdinalIgnoreCase) ||
            System.IO.Path.GetFileNameWithoutExtension(candidate).Length == 0)
            return false;
        path = candidate;
        return true;
    }

    /// <summary>
    /// Só exatamente "--capturar-paginas &lt;pasta&gt;" com pasta não
    /// vazia e sem curinga vira pedido de captura visual; o resto abre
    /// a janela. A pasta é de SAÍDA (o modo cria a pasta e grava um
    /// PNG por página e o manifesto capturas.txt dentro dela).
    /// </summary>
    internal static bool TryParseVisualCapture(
        IReadOnlyList<string> args, out string dir)
    {
        dir = "";
        if (args.Count != 2 ||
            !string.Equals(args[0], VisualCaptureArgument, StringComparison.Ordinal))
            return false;
        string candidate = args[1].Trim();
        if (candidate.Length == 0 || candidate.Length > 1024 ||
            candidate.Contains('*', StringComparison.Ordinal) ||
            candidate.Contains('?', StringComparison.Ordinal) ||
            candidate.StartsWith("--", StringComparison.Ordinal))
            return false;
        dir = candidate;
        return true;
    }

    /// <summary>Ajudante da atualização: exatamente um token, sem parâmetros.</summary>
    internal static bool IsUpdateHelperRequest(IReadOnlyList<string> args) =>
        args.Count == 1 &&
        string.Equals(args[0], AppUpdateSwap.HelperArgument, StringComparison.Ordinal);

    /// <summary>
    /// Modo-serviço de sensores: exatamente um token, sem
    /// parâmetros — quem lança é o gerenciador de serviços do
    /// Windows (o ImagePath registrado na instalação), nunca o
    /// relançamento elevado (o token fica fora de Privilege de
    /// propósito: não é ação administrativa de usuário).
    /// </summary>
    internal static bool IsSensorServiceRequest(IReadOnlyList<string> args) =>
        args.Count == 1 &&
        string.Equals(args[0], SensorServiceArgument, StringComparison.Ordinal);

    /// <summary>
    /// Token da versão nova recém-instalada:
    /// "--apos-atualizacao=&lt;versão estrita&gt;:&lt;nonce hex de 32&gt;".
    /// Só vira confirmação se a versão for a desta instalação (quem
    /// confere é a janela, ao gravar o marcador).
    /// </summary>
    internal static bool TryParseUpdatedNotice(
        IReadOnlyList<string> args, out string version, out string nonce)
    {
        version = "";
        nonce = "";
        if (args.Count != 1 ||
            !args[0].StartsWith(AppUpdateSwap.UpdatedArgumentPrefix,
                StringComparison.Ordinal))
            return false;
        string rest = args[0][AppUpdateSwap.UpdatedArgumentPrefix.Length..];
        string[] parts = rest.Split(':');
        if (parts.Length != 2 ||
            !AppUpdate.TryParseVersion(parts[0], out _) ||
            parts[1].Length != 32 ||
            !parts[1].All(c => c is >= '0' and <= '9' or >= 'a' and <= 'f'))
            return false;
        version = parts[0];
        nonce = parts[1];
        return true;
    }

    /// <summary>Token da versão anterior restaurada após reversão.</summary>
    internal static bool TryParseRevertedNotice(
        IReadOnlyList<string> args, out string version)
    {
        version = "";
        if (args.Count != 1 ||
            !args[0].StartsWith(AppUpdateSwap.RevertedArgumentPrefix,
                StringComparison.Ordinal))
            return false;
        string rest = args[0][AppUpdateSwap.RevertedArgumentPrefix.Length..];
        if (!AppUpdate.TryParseVersion(rest, out _)) return false;
        version = rest;
        return true;
    }

    internal static string VersionText(Version? version) =>
        version == null ? "RESET EXPLODE" : $"RESET EXPLODE {version.ToString(3)}";
}
