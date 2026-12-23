using System.Globalization;
using System.Windows.Media;

namespace ResetExplode;

/// <summary>
/// Apresentação e regras puras do RESET JOGOS (launcher): presets de
/// argumentos extras, resumo da varredura, textos do perfil/executável/Steam
/// e normalização do perfil a partir dos controles. Sem UI.
/// </summary>
internal static class LauncherPresentation
{
    /// <summary>Presets de argumentos extras (rótulo, token, dica).</summary>
    internal static readonly (string Label, string Token, string? Hint)[] ExtraPresets =
    {
        ("Pular intro (-novid)", "-novid", null),
        ("Prioridade alta (-high)", "-high", null),
        ("Sem limite de FPS (+fps_max 0)", "+fps_max 0", null),
        ("Sem joystick (-nojoy)", "-nojoy", null),
        ("Abrir console (-console)", "-console", null),
        ("Programas de terceiros (-allow_third_party_software)", "-allow_third_party_software",
         "CS2: libera programas que o modo confiável bloqueia, como a captura de jogo do OBS, ReShade e alguns overlays.\n" +
         "Atenção: a Valve diz que usar esta opção pode reduzir o seu Fator de Confiança (Trust Factor) no matchmaking."),
    };

    /// <summary>Resumo da varredura de jogos por loja.</summary>
    internal static string ScanSummary(IEnumerable<string>? stores)
    {
        var list = stores?.ToList() ?? new List<string>();
        if (list.Count == 0)
            return "Nenhum jogo encontrado. Use + ADICIONAR .EXE para incluir um à mão.";
        var byStore = list.GroupBy(s => s).Select(x => $"{x.Key} {x.Count()}");
        return $"{PluralText.Count(list.Count, "jogo", "jogos")} · {string.Join(" · ", byStore)}";
    }

    /// <summary>Jogo manual já cadastrado (caminho sem diferenciar caixa)?</summary>
    internal static bool IsDuplicateCustom(IEnumerable<string> existingExes, string exe) =>
        existingExes.Any(c => c.Equals(exe, StringComparison.OrdinalIgnoreCase));

    /// <summary>Subtítulo do jogo: loja e pasta de instalação.</summary>
    internal static string Subtitle(string store, string installDir) => $"{store} · {installDir}";

    /// <summary>Opções atuais na Steam (ou nenhuma).</summary>
    internal static string SteamNowText(string? current) =>
        "Opções atuais na Steam: " + (!string.IsNullOrEmpty(current) ? current : "(nenhuma)");

    /// <summary>Nota de como os argumentos valem conforme a loja.</summary>
    internal static string GraphicsNote(bool isSteam, bool hasLaunchUri) =>
        isSteam
            ? "Os argumentos só passam a valer na Steam depois de APLICAR NAS OPÇÕES DA STEAM (a Steam é fechada nessa hora). Depois, o JOGAR abre pela Steam normalmente."
            : hasLaunchUri
            ? "Esta loja abre o jogo por um atalho que não aceita argumentos: use as opções de inicialização da própria loja. Desempenho e programas auxiliares funcionam normalmente."
            : "Os argumentos são enviados direto ao .exe quando você clica em JOGAR.";

    /// <summary>Texto do executável conhecido/detectado/não identificado.</summary>
    internal static string ExeText(string? exe, bool detected) =>
        exe != null
            ? detected ? $"Executável (detectado, confirme): {exe}" : $"Executável: {exe}"
            : "Executável não identificado. Ele é descoberto ao jogar, ou escolha manualmente.";

    /// <summary>Prévia dos argumentos (vazia vira "(nenhum argumento)").</summary>
    internal static string PreviewText(string? args) =>
        !string.IsNullOrEmpty(args) ? args : "(nenhum argumento)";

    /// <summary>
    /// Normaliza os valores brutos dos controles nos campos do perfil,
    /// com os padrões de sempre.
    /// </summary>
    internal static void ApplyControls(
        GameProfile profile, string? priority, bool highPerfPlan, bool gpuHigh,
        bool disableFso, string? winMode, string? res, string? hzTag,
        string? style, string? extra)
    {
        profile.Priority = priority ?? "normal";
        profile.HighPerfPlan = highPerfPlan;
        profile.GpuHigh = gpuHigh;
        profile.DisableFso = disableFso;
        profile.WinMode = winMode ?? "default";
        profile.Res = res ?? "default";
        profile.Hz = int.TryParse(hzTag, NumberStyles.Integer, CultureInfo.InvariantCulture, out int hz) ? hz : 0;
        profile.Style = style ?? "source";
        profile.Extra = (extra ?? "").Trim();
    }

    /// <summary>
    /// Nome acessível contextual do botão JOGAR/PARAR ACOMPANHAMENTO:
    /// começa pelo verbo visível e nomeia o jogo, para o leitor de tela
    /// não ouvir só "JOGAR". Sem jogo, cai no texto genérico.
    /// </summary>
    internal static string PlayName(string? game, bool tracking) =>
        string.IsNullOrWhiteSpace(game)
            ? tracking ? "PARAR ACOMPANHAMENTO" : "JOGAR"
            : tracking ? $"PARAR ACOMPANHAMENTO de {game.Trim()}"
                       : $"JOGAR {game.Trim()}";

    /// <summary>Anúncio imediato ao começar a jogar/acompanhar.</summary>
    internal static string PlayStartAnnounce(string? game) =>
        string.IsNullOrWhiteSpace(game)
            ? "Iniciando o jogo… O botão agora para o acompanhamento."
            : $"Iniciando {game.Trim()}… O botão agora para o acompanhamento.";

    /// <summary>Status do perfil recomendado para mais FPS.</summary>
    internal const string RecommendedStatus =
        "Perfil para mais FPS ligado: prioridade alta, Alto desempenho, GPU dedicada e sem otimizações de tela cheia.";

    /// <summary>Resultado ao gravar as opções na Steam.</summary>
    internal static string SteamAppliedText(string? error, string options) =>
        error ?? (options.Length > 0
            ? $"Opções gravadas na Steam: {options}. Clique em JOGAR (a Steam abre sozinha)."
            : "Opções da Steam limpas para este jogo.");

    /// <summary>O executável descoberto ao jogar é diferente do guardado?</summary>
    internal static bool ExeChanged(string? saved, string discovered) =>
        !string.Equals(saved, discovered, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Filtro da lista de jogos com preservação da seleção: índices que
    /// casam com a busca e índice (na lista filtrada) do jogo que estava
    /// selecionado, ou -1 se ele saiu do filtro.
    /// </summary>
    internal static (List<int> Indices, int SelectedIndex) FilterGames(
        IReadOnlyList<(string Key, string Name)> games, string? query, string? keepKey)
    {
        string q = (query ?? "").Trim();
        var indices = new List<int>();
        int selected = -1;
        for (int i = 0; i < games.Count; i++)
        {
            if (!SearchFilter.TextMatches(q, games[i].Name)) continue;
            if (keepKey != null && selected < 0 && games[i].Key == keepKey)
                selected = indices.Count;
            indices.Add(i);
        }
        return (indices, selected);
    }

    /// <summary>
    /// Chip a marcar: o de tag igual à pedida; sem ele, o primeiro;
    /// painel vazio rende -1.
    /// </summary>
    internal static int ChipIndex(IReadOnlyList<string?> tags, string? wanted)
    {
        for (int i = 0; i < tags.Count; i++)
            if (tags[i] == wanted) return i;
        return tags.Count > 0 ? 0 : -1;
    }

    /// <summary>
    /// Confirmação do Jogar com o app elevado: lista exatamente o que
    /// vai abrir herdando administrador (jogo/URI e auxiliares com
    /// argumentos), para perfil plantado não passar despercebido.
    /// Linha longa é cortada; auxiliar além do teto vira contagem.
    /// </summary>
    internal static string ElevatedPlayConfirmText(
        string target, IEnumerable<string>? helpers)
    {
        static string Line(string value) =>
            value.Length <= 300 ? value : TextCut.Prefix(value, 297) + "...";
        var list = (helpers ?? Enumerable.Empty<string>())
            .Where(h => !string.IsNullOrWhiteSpace(h)).ToList();
        string text =
            "O RESET EXPLODE está aberto como administrador. Estes programas podem herdar esse privilégio, o que não é necessário para jogar:\n\n"
            + "Jogo: " + Line(target);
        foreach (string helper in list.Take(20))
            text += "\nAuxiliar: " + Line(helper);
        if (list.Count > 20)
            text += $"\n... e mais {PluralText.Count(list.Count - 20, "auxiliar", "auxiliares")} do perfil.";
        return text
            + "\n\nAbrir mesmo assim? O recomendado é fechar e abrir sem administrador (os sensores da CPU pedem elevação só quando você quiser).";
    }

    /// <summary>
    /// Texto do painel vazio da lista: busca sem resultado explica e
    /// orienta apagar a busca, em vez de mandar escolher um jogo que
    /// não está na lista. Sem busca, texto padrão de escolha.
    /// </summary>
    /// <summary>Texto genérico do painel da lista (um literal, um dono):
    /// a régua de visibilidade do cartão curto compara contra esta
    /// constante, nunca contra um segundo literal solto.</summary>
    internal const string DefaultEmptyText = "Escolha um jogo na lista.";

    internal static string EmptyListText(string? query, int total, int shown)
    {
        string q = (query ?? "").Trim();
        if (shown > 0 || q.Length == 0) return DefaultEmptyText;
        return total == 0
            ? "Nenhum jogo encontrado ainda. Use + ADICIONAR .EXE para incluir um à mão."
            : $"Nenhum jogo encontrado para \"{q}\". Apague a busca para ver {PluralText.Count(total, "jogo", "jogos")}.";
    }

    /// <summary>
    /// Iniciais do monograma do jogo: duas ou mais palavras rendem a
    /// inicial da primeira e da segunda palavra com letra/dígito;
    /// palavra única rende as duas primeiras letras dela; nome vazio
    /// ou nulo rende "?". Maiúsculas, cultura invariante.
    /// </summary>
    private static readonly char[] WordSeparators = { ' ', '\t' };

    internal static string Initials(string? name)
    {
        var words = (name ?? "").Split(
            WordSeparators, StringSplitOptions.RemoveEmptyEntries);
        var picked = new List<string>();
        foreach (string w in words)
        {
            string letters = new string(w.Where(char.IsLetterOrDigit).ToArray());
            if (letters.Length > 0) picked.Add(letters);
            if (picked.Count == 2) break;
        }
        if (picked.Count == 0) return "?";
        string raw = picked.Count == 2
            ? $"{picked[0][0]}{picked[1][0]}"
            : picked[0][..Math.Min(2, picked[0].Length)];
        return raw.ToUpperInvariant();
    }

    /// <summary>
    /// Índice do monograma na paleta: FNV-1a 32 bits sobre o nome
    /// normalizado (trim + maiúsculas invariantes). Determinístico e
    /// estável entre execuções — NUNCA o hash embutido de string do
    /// .NET, que é randomizado por processo (o mesmo jogo mudaria de
    /// cor a cada abertura do app).
    /// </summary>
    internal static int MonogramIndex(string? name)
    {
        string normalized = (name ?? "").Trim().ToUpperInvariant();
        uint hash = 2166136261u;
        foreach (char c in normalized)
        {
            hash ^= c;
            hash *= 16777619u;
        }
        return (int)(hash % (uint)MonogramPalette.Length);
    }

    /// <summary>Degradês dos ladrilhos da casa (Theme.xaml, NavTile*):
    /// construídos uma vez e congelados.</summary>
    private static readonly (string From, string To)[] MonogramPalette =
    {
        ("#BF5AF2", "#8E2DE2"), // Biblioteca
        ("#FF9F0A", "#E06C00"), // FPS
        ("#FFD60A", "#E0A800"), // Bench
        ("#FF453A", "#C81E12"), // Stress
        ("#FFCC02", "#E09A00"), // Energia
        ("#5E5CE6", "#3634C9"), // Sistema
        ("#FF6482", "#E02A4C"), // Sensores
        ("#8E8E93", "#636366"), // Componentes
    };

    /// <summary>Fundo único dos quadradinhos (MF-HUD-ENFEITE, decisão
    /// de Gabriel no rodízio de 2026-12-22, 23:57): preto translúcido
    /// a 60% (#99 de alfa) para todo programa, construído uma vez e
    /// congelado — a cor vive no ícone real e nas iniciais, não mais
    /// num degradê por nome. A paleta acima fica como registro.</summary>
    private static readonly SolidColorBrush MonogramUniformBrush = BuildMonogramUniformBrush();

    private static SolidColorBrush BuildMonogramUniformBrush()
    {
        var brush = new SolidColorBrush(
            (Color)ColorConverter.ConvertFromString("#99000000"));
        brush.Freeze();
        return brush;
    }

    /// <summary>Fundo do monograma: o mesmo preto translúcido a 60% para todo programa; o nome não muda mais a cor do quadradinho.</summary>
    internal static Brush MonogramBrush(string? name) => MonogramUniformBrush;

    /// <summary>Índice do jogo manual recém-adicionado (loja Manual, Id = exe).</summary>
    internal static int ManualGameIndex(
        IReadOnlyList<(string Store, string Id)> games, string exePath)
    {
        for (int i = 0; i < games.Count; i++)
            if (games[i].Store == "Manual" && games[i].Id == exePath) return i;
        return -1;
    }
}
