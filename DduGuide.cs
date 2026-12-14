namespace ResetExplode;

/// <summary>
/// Assistente guiado do DDU (Display Driver Uninstaller, da Wagnardsoft)
/// sem embutir, baixar ou redistribuir o DDU: a licença dele restringe a
/// distribuição ao site oficial. O programa só explica, abre a página
/// oficial no navegador, ajuda a localizar o executável que o próprio
/// usuário baixou e extraiu, confere nome/caminho/assinatura antes de
/// abrir e registra o passo no histórico sem caminho pessoal.
/// Este módulo é puro: textos, checklist e validações de caminho.
/// </summary>
internal static class DduGuide
{
    /// <summary>Página oficial de download do DDU (única fonte indicada).</summary>
    internal const string OfficialPage =
        "https://www.wagnardsoft.com/display-driver-uninstaller-ddu";

    /// <summary>Guia oficial de uso do DDU.</summary>
    internal const string OfficialGuide =
        "https://www.wagnardsoft.com/content/How-use-Display-Driver-Uninstaller-DDU-Guide-Tutorial";

    /// <summary>Nome exato do executável extraído do pacote oficial.</summary>
    internal const string ExecutableName = "Display Driver Uninstaller.exe";

    internal const string WhenToUse =
        "Use quando a desinstalação normal falhar, quando trocar de marca " +
        "de placa de vídeo (AMD para NVIDIA ou o contrário) ou quando o " +
        "driver estiver corrompido e reinstalar por cima não resolver. " +
        "Para atualização comum de driver, não precisa: instale por cima " +
        "pelo instalador oficial. O DDU apaga também perfis e ajustes do " +
        "painel da placa (cor, taxa de atualização, SLI/CrossFire).";

    internal const string NotOurs =
        "O DDU é um programa de terceiros, da Wagnardsoft. Ele não vem " +
        "dentro do RESET EXPLODE e este programa não baixa o DDU por você: " +
        "baixe somente da página oficial, extraia numa pasta local " +
        "(por exemplo na Área de Trabalho) e volte aqui para localizar o " +
        "executável extraído.";

    /// <summary>Itens do checklist de preparo, na ordem da tela.</summary>
    internal static readonly string[] Checklist =
    {
        "Já baixei o driver novo da minha placa (página oficial do fabricante) e sei onde ele está — sem instalar ainda.",
        "Fiz backup do importante e/ou criei um ponto de restauração (botão FAZER BACKUP acima ajuda com os drivers).",
        "Se uso BitLocker, tenho a chave de recuperação em mãos; também sei minha senha do Windows (o PIN pode não funcionar no modo de segurança).",
        "Vou desconectar a internet antes de limpar e só reconectar depois de instalar o driver novo, para o Windows não baixar um driver genérico no meio.",
        "Entendi que o recomendado é rodar o DDU em modo de segurança, escolher GPU e a marca certa, e usar \"Clean and restart\" (ou \"Clean and shutdown\" só se for trocar a placa fisicamente).",
    };

    /// <summary>Passos depois de abrir o DDU, na ordem.</summary>
    internal static readonly string[] Steps =
    {
        "1. No DDU, em Options, ative \"Enable Safe Mode dialog\" só se você já entrou no modo de segurança alguma vez pelo caminho normal; feche e reabra o DDU para ele oferecer reiniciar em modo de segurança. Sem isso, reinicie pelo Windows: Configurações > Sistema > Recuperação > Inicialização avançada, depois Solução de Problemas > Opções avançadas > Configurações de Inicialização > Reiniciar e tecle 4.",
        "2. Já em modo de segurança, abra o DDU, escolha o tipo GPU e a marca do driver que vai sair (NVIDIA, AMD ou Intel). Se já teve as duas marcas neste Windows, limpe uma, use \"Clean and do NOT restart\" e limpe a outra.",
        "3. Clique em \"Clean and restart\" (recomendado). \"Clean and shutdown\" é só para quando vai trocar a placa fisicamente. A tela pode apagar por alguns segundos; é normal.",
        "4. De volta ao Windows normal, instale o driver novo que você baixou antes, reinicie se o instalador pedir e só então reconecte a internet.",
        "5. Volte a esta página e clique em VERIFICAR TUDO para conferir a placa e a versão instalada; o passo fica registrado no histórico.",
    };

    /// <summary>Checklist completo libera abrir o DDU localizado.</summary>
    internal static bool Ready(IReadOnlyList<bool> checks)
    {
        if (checks == null || checks.Count != Checklist.Length) return false;
        foreach (bool done in checks)
            if (!done) return false;
        return true;
    }

    /// <summary>Texto do que falta, para a tela e para o leitor de tela.</summary>
    internal static string MissingText(IReadOnlyList<bool> checks, bool located)
    {
        var missing = new List<string>();
        for (int i = 0; i < Checklist.Length; i++)
            if (checks == null || i >= checks.Count || !checks[i])
                missing.Add($"item {i + 1} do preparo");
        if (!located) missing.Add("localizar o DDU baixado");
        return missing.Count == 0
            ? "Preparo completo. Confira a marca no DDU antes de limpar."
            : "Falta: " + string.Join("; ", missing) + ".";
    }

    /// <summary>
    /// Caminho aceito para abrir: nome exato do executável oficial, em
    /// disco local (sem UNC/rede, sem caminho relativo). Não prova
    /// origem — quem prova é a assinatura conferida antes de abrir.
    /// </summary>
    internal static bool IsCandidatePath(string? path, out string error)
    {
        error = "";
        string p = (path ?? "").Trim();
        if (p.Length == 0)
        {
            error = "Nenhum arquivo localizado ainda.";
            return false;
        }
        if (p.StartsWith(@"\\", StringComparison.Ordinal))
        {
            error = "O DDU precisa estar extraído num disco local, não numa pasta de rede.";
            return false;
        }
        if (!Path.IsPathFullyQualified(p))
        {
            error = "Escolha o arquivo pelo botão LOCALIZAR, com caminho completo.";
            return false;
        }
        if (!string.Equals(Path.GetFileName(p), ExecutableName,
                StringComparison.OrdinalIgnoreCase))
        {
            error = $"O arquivo precisa se chamar \"{ExecutableName}\" (o executável extraído do pacote oficial, não o instalador nem um atalho).";
            return false;
        }
        return true;
    }

    /// <summary>
    /// Pastas comuns onde o usuário costuma extrair o DDU, para a
    /// detecção assistida (somente leitura, um nível de subpasta).
    /// </summary>
    internal static IEnumerable<string> SearchFolders(
        string desktop, string downloads, string documents, string userProfile)
    {
        foreach (string folder in new[] { desktop, downloads, documents, userProfile })
            if (!string.IsNullOrWhiteSpace(folder))
                yield return folder.Trim();
    }

    /// <summary>
    /// Confirmação antes de abrir: padrão Não na tela; o texto lembra
    /// marca, modo de segurança e que a limpeza é feita pelo DDU.
    /// </summary>
    internal static string OpenConfirm(string signer)
    {
        string who = string.IsNullOrWhiteSpace(signer)
            ? "assinatura digital válida"
            : $"assinado por {signer.Trim()}";
        return $"Abrir o DDU localizado ({who})?\n\n" +
               "Ele é um programa de terceiros (Wagnardsoft) e quem limpa " +
               "o driver é ele, não o RESET EXPLODE. Confira no DDU o " +
               "tipo GPU e a marca certa antes de qualquer limpeza, de " +
               "preferência em modo de segurança.\n\nAbrir agora?";
    }

    /// <summary>Resumo para o histórico: sem caminho nem dado pessoal.</summary>
    internal static string HistorySummary(bool opened) => opened
        ? "Assistente DDU guiado: preparo conferido e DDU baixado pelo usuário aberto (assinatura válida). Limpeza e reinstalação seguem o guia oficial."
        : "Assistente DDU guiado: página oficial aberta para baixar o DDU pelo próprio usuário.";
}
