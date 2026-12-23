namespace ResetExplode;

/// <summary>Resumo de saúde em linguagem comum, para o modo Low.</summary>
internal enum LowHealth
{
    /// <summary>Ainda não deu para ler o suficiente.</summary>
    Unknown,
    /// <summary>Nada pedindo atenção.</summary>
    Good,
    /// <summary>O que foi lido está bem, mas falta verificar parte.</summary>
    Incomplete,
    /// <summary>Algo merece atenção.</summary>
    Attention,
}

/// <summary>
/// Modo Low (pedido de Gabriel em 2026-12-17, reforçado pelo retorno
/// de um usuário leigo na v0.17.89): apresentação simples para quem
/// está no primeiro PC. É só apresentação — não muda coleta, sensores
/// nem comportamento; muda o que aparece e como é explicado.
///
/// Este módulo é o mapa puro do modo: quais páginas aparecem (poucas,
/// com nomes simples), quais ficam fora (as avançadas, que continuam
/// no modo completo), o veredito de saúde em linguagem comum e a
/// explicação curta dos termos que não dá para evitar. A janela só
/// executa o mapa; desligado, nada muda (o modo completo é o padrão).
/// </summary>
internal static class LowMode
{
    /// <summary>Páginas visíveis no Low, na ordem do menu.</summary>
    internal static readonly string[] Pages =
    {
        "PageDash", "PageSettings", "PageReport", "PageSystem", "PageSensors", "PageComponents",
        "PageEnergy", "PageHistory", "PageGames",
    };

    /// <summary>Nome simples da página no Low; null = fora do Low.</summary>
    internal static string? SimpleName(string? page) => page switch
    {
        "PageDash" => "Minha máquina",
        "PageReport" => "Relatório",
        "PageSystem" => "Meu computador",
        "PageSensors" => "Temperatura",
        "PageComponents" => "Componentes",
        "PageEnergy" => "Energia e bateria",
        "PageHistory" => "Histórico",
        "PageSettings" => "Ajustes",
        "PageGames" => "Jogos",
        _ => null,
    };

    /// <summary>A página aparece na navegação do Low?</summary>
    internal static bool IsPageVisible(string? page) => SimpleName(page) != null;

    /// <summary>Título da barra superior: no Low, só o nome simples
    /// da página — a categoria técnica do grupo ("RESET EXPLODE ·",
    /// "RESET JOGOS ·") é justamente o que o Low esconde, e os grupos
    /// ficam recolhidos (P-20). Fora do Low, o título completo com a
    /// categoria, como antes. Puro.</summary>
    internal static string TitleText(
        bool low, string? groupContent, string? pageName) =>
        low ? pageName ?? ""
            : ShellPresentation.TitleText(groupContent, pageName);

    /// <summary>Nota exibida na navegação do Low sobre o que ficou fora.</summary>
    internal const string HiddenAreasNote =
        "Modo Low: só o essencial. O resto fica no modo completo.";

    /// <summary>Pergunta da tela inicial do Low.</summary>
    internal const string HomeQuestion = "Está tudo bem com o meu PC?";

    /// <summary>Pergunta de perfil da primeira abertura: oferece o
    /// Low em vez de escondê-lo nas configurações. O padrão é a
    /// escolha da pessoa, lembrada entre sessões.</summary>
    internal const string ChoiceQuestion =
        "Como você prefere usar o RESET EXPLODE?";
    internal const string ChoiceSimpleLabel = "Modo simples (Low)";
    internal const string ChoiceFullLabel = "Modo completo";

    /// <summary>
    /// Catálogo da busca (Ctrl+K) no Low: só as páginas visíveis,
    /// com o nome simples no lugar do título — página avançada não
    /// aparece nem por palavra-chave, e o resultado já anuncia o
    /// nome que a navegação mostra.
    /// </summary>
    internal static IReadOnlyList<PageSearchEntry> SearchCatalog { get; } =
        PageSearch.Catalog
            .Where(e => IsPageVisible(e.PageTag))
            .Select(e => e with { Title = SimpleName(e.PageTag)! })
            .ToList();

    /// <summary>
    /// Veredito do Low a partir do checklist de saúde do painel,
    /// na mesma régua honesta do veredito principal: sem item lido
    /// não afirma nada (Unknown); item em atenção real leva a
    /// Attention; item ilegível (Unreadable) ou checklist mais curto
    /// que o esperado (expectedCount) leva a Incomplete — nunca a
    /// Good; todos OK e completos, Good. expectedCount &lt;= 0
    /// significa "o checklist presente é o completo".
    /// </summary>
    internal static LowHealth HealthFromChecks(
        IEnumerable<DashCheck>? checks, int expectedCount = 0)
    {
        if (checks == null) return LowHealth.Unknown;
        int count = 0;
        bool incomplete = false;
        foreach (DashCheck check in checks)
        {
            count++;
            if (!check.Ok && !check.Unreadable)
                return LowHealth.Attention;
            if (check.Unreadable) incomplete = true;
        }
        if (count == 0) return LowHealth.Unknown;
        if (incomplete || (expectedCount > 0 && count < expectedCount))
            return LowHealth.Incomplete;
        return LowHealth.Good;
    }

    /// <summary>Veredito de saúde em linguagem comum, sem termo técnico.</summary>
    internal static string HealthText(LowHealth health) => health switch
    {
        LowHealth.Good => "Está tudo bem com o seu PC.",
        LowHealth.Attention => "Seu PC merece atenção: veja o item marcado abaixo.",
        LowHealth.Incomplete => "Quase tudo bem — ainda não consegui verificar tudo.",
        _ => "Ainda não consegui ler tudo. Espere um pouco e confira de novo.",
    };

    /// <summary>Termos canonicos da superficie do glossario (MF-LOW-
    /// EXPLAIN-LIGACAO): sao os botoes que o cartao inicial do Low
    /// mostra; cada um tem Explain nao nulo. Os sinonimos do
    /// glossario (processador, memoria RAM, HD, disco, placa de
    /// video como termo de busca) seguem respondendo pelo Explain,
    /// sem duplicar botao na superficie.</summary>
    internal static readonly string[] ExplainableTerms =
    {
        "CPU", "GPU", "placa de vídeo", "RAM", "SSD", "FPS",
        "driver", "sensor", "temperatura",
    };

    private static readonly (string Term, string Text)[] Glossary =
    {
        ("CPU", "É o cérebro do computador: faz as contas e roda os programas."),
        ("processador", "É o cérebro do computador: faz as contas e roda os programas."),
        ("GPU", "É a parte que desenha a tela e os jogos. Também chamada de placa de vídeo."),
        ("placa de vídeo", "É a parte que desenha a tela e os jogos."),
        ("RAM", "É a memória de trabalho: guarda o que está aberto agora. Desligou, apagou."),
        ("memória RAM", "É a memória de trabalho: guarda o que está aberto agora. Desligou, apagou."),
        ("SSD", "É onde ficam guardados o Windows, os programas e os seus arquivos."),
        ("HD", "É onde ficam guardados o Windows, os programas e os seus arquivos."),
        ("disco", "É onde ficam guardados o Windows, os programas e os seus arquivos."),
        ("FPS", "É quantas imagens o jogo mostra por segundo. Mais é mais suave."),
        ("driver", "É o programa que ensina o Windows a conversar com cada peça do PC."),
        ("sensor", "É a pecinha que mede temperatura e outras leituras do computador."),
        ("temperatura", "É o calor das peças. Calor demais deixa o PC lento ou desliga."),
    };

    /// <summary>
    /// Explicação curta de um termo inevitável ("o que é isso?");
    /// null para termo desconhecido, vazio ou nulo — quem chama decide
    /// se mostra algo. Comparação sem acento e sem caixa, como a busca.
    /// </summary>
    internal static string? Explain(string? term)
    {
        if (string.IsNullOrWhiteSpace(term)) return null;
        string wanted = PageSearch.Normalize(term);
        foreach ((string key, string text) in Glossary)
            if (PageSearch.Normalize(key) == wanted)
                return text;
        return null;
    }
}


