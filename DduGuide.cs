using System.IO;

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

    /// <summary>
    /// Fabricantes aceitos na assinatura (palavra inteira em CN/O).
    /// Lista fechada e falha fechada: assinatura válida de outro
    /// fabricante não abre pelo programa. Se o certificado oficial
    /// mudar, a tela mostra o assinante para conferência manual e o
    /// usuário ainda pode abrir o DDU fora do programa.
    /// </summary>
    internal static readonly string[] Publishers =
        { "Wagnardsoft", "Wagnard", "Ghislain Harvey" };

    /// <summary>Nome exato do executável extraído do pacote oficial.</summary>
    internal const string ExecutableName = "Display Driver Uninstaller.exe";

    internal const string WhenToUse =
        "Use quando a desinstalação normal falhar, quando trocar de marca " +
        "de placa de vídeo (AMD para NVIDIA ou o contrário) ou quando o " +
        "driver estiver corrompido e reinstalar por cima não resolver. " +
        "Para atualização comum de driver, não precisa: instale por cima " +
        "pelo instalador oficial. O DDU (Display Driver Uninstaller, " +
        "o programa de limpeza completa do driver da placa de vídeo) " +
        "apaga também perfis e ajustes do " +
        "painel da placa (cor, taxa de atualização, SLI/CrossFire).";

    internal const string NotOurs =
        "O DDU é um programa de terceiros, criado por Ghislain Harvey " +
        "(Wagnardsoft). Ele não vem " +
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
        "Salvei meu trabalho, fechei os programas e, se for notebook, ele está na tomada. Entendi que o recomendado é rodar o DDU em modo de segurança, escolher só GPU e a marca certa sem mexer nas opções, e usar \"Clean and restart\" (ou \"Clean and shutdown\" só se for trocar a placa fisicamente).",
    };

    /// <summary>Passos depois de abrir o DDU, na ordem.</summary>
    internal static readonly string[] Steps =
    {
        "1. No DDU, em Options, ative \"Enable Safe Mode dialog\" só se você já entrou no modo de segurança alguma vez pelo caminho normal; feche e reabra o DDU para ele oferecer reiniciar em modo de segurança. Sem isso, reinicie pelo Windows: Configurações > Sistema > Recuperação > Inicialização avançada, depois Solução de Problemas > Opções avançadas > Configurações de Inicialização > Reiniciar e tecle 4.",
        "2. Já em modo de segurança, abra o DDU, escolha o tipo GPU e a marca do driver que vai sair (NVIDIA, AMD ou Intel). Se já teve as duas marcas neste Windows, limpe uma, use \"Clean and do NOT restart\" e limpe a outra.",
        "3. Clique em \"Clean and restart\" (recomendado). \"Clean and shutdown\" é só para quando vai trocar a placa fisicamente. A tela pode apagar por alguns segundos; é normal.",
        "4. De volta ao Windows normal (não instale driver em modo de segurança), instale o driver novo que você baixou antes, reinicie se o instalador pedir e só então reconecte a internet.",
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

    /// <summary>Texto do que falta, para a tela e para o leitor de tela.
    /// Os itens do preparo são CONTADOS ("Faltam 2 itens do preparo");
    /// localizar o DDU baixado NÃO é item do preparo e entra como
    /// acréscimo fora da contagem, nunca somado aos itens.</summary>
    internal static string MissingText(IReadOnlyList<bool> checks, bool located)
    {
        int missing = 0;
        for (int i = 0; i < Checklist.Length; i++)
            if (checks == null || i >= checks.Count || !checks[i])
                missing++;
        if (missing == 0 && located)
            return "Preparo completo. Confira a marca no DDU antes de limpar.";
        string preparo = missing == 0
            ? ""
            : missing == 1
                ? "Falta 1 item do preparo"
                : $"Faltam {missing} itens do preparo";
        if (located) return preparo + ".";
        return preparo.Length == 0
            ? "Falta localizar o DDU baixado."
            : preparo + " e localizar o DDU baixado.";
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
        if (p.StartsWith(@"\\", StringComparison.Ordinal) ||
            p.StartsWith(@"\\?\", StringComparison.Ordinal) ||
            p.StartsWith(@"\\.\", StringComparison.Ordinal))
        {
            error = "O DDU precisa estar extraído num disco local, não numa pasta de rede.";
            return false;
        }
        if (!Path.IsPathFullyQualified(p))
        {
            error = "Escolha o arquivo pelo botão LOCALIZAR, com caminho completo.";
            return false;
        }
        string full;
        try { full = Path.GetFullPath(p); }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            error = "Caminho inválido. Escolha o arquivo pelo botão LOCALIZAR.";
            return false;
        }
        // ADS (arquivo:fluxo) e ponto/espaço final escondem o nome real.
        string name = Path.GetFileName(full);
        if (name.Contains(':', StringComparison.Ordinal) ||
            name.EndsWith('.') ||
            name.EndsWith(' '))
        {
            error = "Nome de arquivo suspeito. Baixe de novo da página oficial e extraia numa pasta local limpa.";
            return false;
        }
        if (!string.Equals(name, ExecutableName,
                StringComparison.OrdinalIgnoreCase))
        {
            error = $"O arquivo precisa se chamar \"{ExecutableName}\" (o executável extraído do pacote oficial, não o instalador nem um atalho).";
            return false;
        }
        return true;
    }

    /// <summary>Teto de subpastas examinadas por pasta comum na
    /// detecção assistida (o normal é dezenas a centenas).</summary>
    internal const int MaxFolderScan = 2_000;

    /// <summary>Primeiros <paramref name="max"/> itens da fonte,
    /// parando de enumerar ao detectar o excedente. Teto
    /// zero/negativo não examina nada. Se truncar, a detecção não
    /// pode autoselecionar: pode haver outro DDU além do teto.</summary>
    internal static List<string> TakeCapped(
        IEnumerable<string> source, int max, out bool truncated)
    {
        truncated = false;
        var list = new List<string>();
        foreach (string item in source)
        {
            if (list.Count >= max) { truncated = true; break; }
            list.Add(item);
        }
        return list;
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
    /// marca, modo de segurança e que a limpeza é feita pelo DDU. Com o
    /// programa elevado, avisa que o DDU herdará administrador sem a
    /// tela do Windows (UAC) mostrar o publicador — a decisão que o UAC
    /// tomaria volta para o usuário, com a saída de reabrir sem
    /// administrador (o DDU pede elevação sozinho).
    /// </summary>
    internal static string OpenConfirm(string signer, bool isElevated = false)
    {
        string who = string.IsNullOrWhiteSpace(signer)
            ? "assinatura digital válida"
            : $"assinado por {signer.Trim()}";
        string elevated = isElevated
            ? "\n\nAtenção: o RESET EXPLODE está aberto como administrador, " +
              "então o DDU herdará administrador sem a tela do Windows " +
              "(UAC) mostrar o publicador. Se preferir essa conferência, " +
              "cancele, reabra o RESET EXPLODE sem administrador e abra " +
              "o DDU de novo: ele pede administrador sozinho."
            : "";
        return $"Abrir o DDU localizado ({who})?\n\n" +
               "Ele é um programa de terceiros (Wagnardsoft) e quem limpa " +
               "o driver é ele, não o RESET EXPLODE. Confira no DDU o " +
               "tipo GPU e a marca certa antes de qualquer limpeza, de " +
               $"preferência em modo de segurança.{elevated}\n\nAbrir agora?";
    }

    /// <summary>
    /// Ordem segura do lançamento: reconferir (hash + assinatura) e só
    /// então lançar, sem diálogo nem espera entre os dois. A confirmação
    /// do usuário vem ANTES desta chamada — ela pode ficar aberta por
    /// tempo ilimitado, e arquivo trocado nesse intervalo não passa.
    /// Devolve o erro da reconferência (sem lançar) ou null após lançar.
    /// </summary>
    internal static string? RecheckThenLaunch(Func<string?> recheck, Action launch)
    {
        string? error = recheck();
        if (error != null) return error;
        launch();
        return null;
    }

    /// <summary>URL oficial exata (host e caminho), não qualquer https.</summary>
    internal static bool IsOfficialUrl(string? url)
    {
        string u = (url ?? "").Trim();
        return string.Equals(u, OfficialPage, StringComparison.Ordinal) ||
               string.Equals(u, OfficialGuide, StringComparison.Ordinal);
    }

    /// <summary>
    /// Assinante para exibição: só CN/O, sem caracteres de controle ou
    /// de direção de texto, com teto de tamanho. Nunca vai ao histórico.
    /// </summary>
    internal static string SignerDisplay(string? signer)
    {
        string s = signer ?? "";
        var parts = new List<string>();
        foreach (string field in SplitDnFields(s))
        {
            string f = field.Trim();
            if (f.StartsWith("CN=", StringComparison.OrdinalIgnoreCase) ||
                f.StartsWith("O=", StringComparison.OrdinalIgnoreCase))
                parts.Add(UnquoteDnValue(f));
        }
        string joined = string.Join(", ", parts);
        var clean = new System.Text.StringBuilder();
        foreach (char c in joined)
        {
            if (char.IsControl(c)) continue;
            if (c is '\u202A' or '\u202B' or '\u202C' or '\u202D' or '\u202E'
                or '\u2066' or '\u2067' or '\u2068' or '\u2069') continue;
            clean.Append(c);
            if (clean.Length >= 120) break;
        }
        return clean.ToString().Trim();
    }

    /// <summary>Campos do DN separados por vírgula fora de aspas:
    /// valor entre aspas pode conter vírgula (CN="Exemplo, Inc.") e
    /// partir na vírgula crua mutilava o nome exibido justamente na
    /// mensagem de recusa de assinatura. Barra escapa o próximo
    /// caractere, como no formato X.500.</summary>
    private static List<string> SplitDnFields(string s)
    {
        var fields = new List<string>();
        var current = new System.Text.StringBuilder();
        bool inQuotes = false;
        for (int i = 0; i < s.Length; i++)
        {
            char c = s[i];
            if (c == '\\' && i + 1 < s.Length)
            {
                current.Append(c).Append(s[++i]);
                continue;
            }
            if (c == '"') inQuotes = !inQuotes;
            if (c == ',' && !inQuotes)
            {
                fields.Add(current.ToString());
                current.Clear();
                continue;
            }
            current.Append(c);
        }
        fields.Add(current.ToString());
        return fields;
    }

    /// <summary>Valor entre aspas exibido sem as aspas (aspas dobradas
    /// internas viram uma); sem aspas, volta como veio.</summary>
    private static string UnquoteDnValue(string field)
    {
        int eq = field.IndexOf('=', StringComparison.Ordinal);
        if (eq < 0) return field;
        string value = field[(eq + 1)..].Trim();
        if (value.Length >= 2 && value[0] == '"' && value[^1] == '"')
            value = value[1..^1].Replace("\"\"", "\"", StringComparison.Ordinal);
        return field[..(eq + 1)] + value;
    }

    /// <summary>Resumo para o histórico: sem caminho nem dado pessoal.</summary>
    internal static string HistorySummary(bool opened) => opened
        ? "Assistente DDU guiado: preparo conferido e DDU baixado pelo usuário aberto (assinatura válida). Limpeza e reinstalação seguem o guia oficial."
        : "Assistente DDU guiado: página oficial aberta para baixar o DDU pelo próprio usuário.";
}
