using System.Globalization;
using System.Text;

namespace ResetExplode;

/// <summary>Página encontrável pela busca da barra superior.</summary>
public sealed record PageSearchEntry(
    string Title, string PageTag, string NavName, string Keywords)
{
    public string Headline => Title;

    /// <summary>Glifo (fonte de ícones) do destino: o mesmo caractere
    /// do ladrilho colorido dele na lateral, para a paleta Ctrl+K
    /// desenhar o item com a identidade da casca (pele Mac). A guarda
    /// CtrlKMacTests confere os dois lados contra a lateral.</summary>
    public string Glyph =>
        Glyphs.TryGetValue(NavName, out string? glyph) ? glyph : "";

    /// <summary>Destino com glifo Lucide (geometria vetorial no tema),
    /// nao caractere de fonte: a paleta desenha a geometria e o Glyph
    /// fica vazio. Hoje so o NavMyHome (decisao de Gabriel de
    /// 2026-12-21: icones Lucide oficiais; a migracao dos demais
    /// destinos e frente propria).</summary>
    public bool IsLucide => LucideNavs.Contains(NavName);

    private static readonly HashSet<string> LucideNavs = new() { "NavMyHome" };

    /// <summary>Chave do estilo de ladrilho colorido do destino no
    /// tema (os NavTile… da lateral, reaproveitados pela paleta —
    /// nenhuma cor paralela nasce aqui).</summary>
    public string TileStyleKey =>
        TileStyleKeys.TryGetValue(NavName, out string? key) ? key : "NavTile";

    /// <summary>Grupo da lateral a que o destino pertence, no caso
    /// normal ("Meu PC", "Jogos"…): é o caminho discreto do item na
    /// paleta. Vazio nos dois destinos do topo (Visão geral e
    /// Ajustes), que na lateral não moram em grupo nenhum.</summary>
    public string GroupLabel =>
        GroupLabels.TryGetValue(NavName, out string? group) ? group : "";

    private static readonly Dictionary<string, string> Glyphs =
        new Dictionary<string, string>
        {
            ["NavDash"] = "\uE80F",
            ["NavSettings"] = "\uE713",
            ["NavSystem"] = "\uE7F8",
            ["NavSensors"] = "\uE9D9",
            ["NavComponents"] = "\uE7F4",
            ["NavEnergy"] = "\uE7E8",
            ["NavLauncher"] = "\uE8F1",
            ["NavGames"] = "\uEC49",
            ["NavOverlay"] = "\uE81E",
            ["NavBench"] = "\uE8B9",
            ["NavStress"] = "\uE945",
            ["NavOc"] = "\uEC4A",
            ["NavOptimize"] = "\uE9F3",
            ["NavStartup"] = "\uE823",
            ["NavReport"] = "\uE8A5",
            ["NavHistory"] = "\uE81C",
            ["NavDriver"] = "\uE896",
            ["NavApps"] = "\uE719",
            ["NavInteg"] = "\uE790",
            ["NavMakerPorts"] = "\uE88E",
        };

    private static readonly Dictionary<string, string> TileStyleKeys =
        new Dictionary<string, string>
        {
            ["NavDash"] = "NavTileDash",
            ["NavSettings"] = "NavTileSettings",
            ["NavSystem"] = "NavTileSystem",
            ["NavSensors"] = "NavTileSensors",
            ["NavComponents"] = "NavTileComponents",
            ["NavEnergy"] = "NavTileEnergy",
            ["NavLauncher"] = "NavTileLauncher",
            ["NavGames"] = "NavTileGames",
            ["NavOverlay"] = "NavTileOverlay",
            ["NavBench"] = "NavTileBench",
            ["NavStress"] = "NavTileStress",
            ["NavOc"] = "NavTileOc",
            ["NavOptimize"] = "NavTileOptimize",
            ["NavStartup"] = "NavTileStartup",
            ["NavReport"] = "NavTileReport",
            ["NavHistory"] = "NavTileHistory",
            ["NavDriver"] = "NavTileDriver",
            ["NavApps"] = "NavTileApps",
            ["NavInteg"] = "NavTileInteg",
            ["NavMakerPorts"] = "NavTilePorts",
            ["NavMyHome"] = "NavTileMyHome",
        };

    private static readonly Dictionary<string, string> GroupLabels =
        new Dictionary<string, string>
        {
            ["NavMyHome"] = "Meu PC",
            ["NavSystem"] = "Meu PC",
            ["NavSensors"] = "Meu PC",
            ["NavComponents"] = "Meu PC",
            ["NavEnergy"] = "Meu PC",
            ["NavLauncher"] = "Jogos",
            ["NavGames"] = "Jogos",
            ["NavOverlay"] = "Jogos",
            ["NavBench"] = "Desempenho",
            ["NavStress"] = "Desempenho",
            ["NavOc"] = "Desempenho",
            ["NavOptimize"] = "Desempenho",
            ["NavStartup"] = "Desempenho",
            ["NavReport"] = "Cuidados",
            ["NavHistory"] = "Cuidados",
            ["NavDriver"] = "Cuidados",
            ["NavApps"] = "Cuidados",
            ["NavInteg"] = "Avançado",
            ["NavMakerPorts"] = "Avançado",
        };
}

/// <summary>
/// Catálogo e filtro da busca de páginas: sem diferenciar acento/caixa,
/// todos os termos precisam casar e título exato/inicial vem primeiro.
/// </summary>
internal static class PageSearch
{
    internal static readonly IReadOnlyList<PageSearchEntry> Catalog = new[]
    {
        new PageSearchEntry("Visão geral", "PageDash", "NavDash", "painel dashboard inicio resumo saude"),
        new PageSearchEntry("My Home", "PageMyHome", "NavMyHome", "casa maquina gabinete notebook desenho pecas dentro componentes vista"),
        new PageSearchEntry("Minha máquina", "PageSystem", "NavSystem", "sistema hardware cpu memoria placa mae relatorio notebook modelo limites capacidades comprar recomendar bateria laptop usb usb-c conectores portas thunderbolt type-c"),
        new PageSearchEntry("Sensores", "PageSensors", "NavSensors", "temperatura voltagem ventoinha fan"),
        new PageSearchEntry("Componentes", "PageComponents", "NavComponents", "gpu placa de video video vram driver discos ssd hdd nvme smart saude armazenamento rede internet ping dns download upload latencia"),
        new PageSearchEntry("Energia", "PageEnergy", "NavEnergy", "bateria plano consumo"),
        new PageSearchEntry("Relatório", "PageReport", "NavReport", "relatorio exportar enviar ajuda pacote tudo arquivo"),
        new PageSearchEntry("Histórico", "PageHistory", "NavHistory", "eventos recomendacoes antes depois importar exportar"),
        new PageSearchEntry("Ajustes", "PageSettings", "NavSettings", "alertas atualizacao modo low preferencias configuracoes notificacoes sentinela"),
        new PageSearchEntry("Biblioteca", "PageLauncher", "NavLauncher", "jogos steam epic gog ubisoft perfis"),
        new PageSearchEntry("FPS e gargalo", "PageGames", "NavGames", "jogos desempenho fps catalogo estimativa estimado sessao cpu gpu limitador jogo gargalo"),
        new PageSearchEntry("Overlay", "PageOverlay", "NavOverlay", "fps temperatura sobre jogo"),
        new PageSearchEntry("Benchmark", "PageBench", "NavBench", "teste desempenho cpu gpu disco memoria ray tracing"),
        new PageSearchEntry("Teste de estresse", "PageStress", "NavStress", "estabilidade temperatura carga stress"),
        new PageSearchEntry("Overclock", "PageOc", "NavOc", "gpu clock energia limite desligando cortando fonte checklist diagnostico travando"),
        new PageSearchEntry("Otimização", "PageOptimize", "NavOptimize", "ajustes limpeza desempenho"),
        new PageSearchEntry("Inicialização", "PageStartup", "NavStartup", "boot programas windows iniciar"),
        new PageSearchEntry("Instalar apps", "PageApps", "NavApps", "programas aplicativos winget"),
        new PageSearchEntry("Drivers", "PageDriver", "NavDriver", "atualizar gpu chipset rede audio ddu limpeza desinstalar driver video wagnardsoft"),
        new PageSearchEntry("Integração", "PageInteg", "NavInteg", "rgb luz dispositivos"),
        new PageSearchEntry("Portas e dispositivos seriais", "PageMakerPorts", "NavMakerPorts", "serial usb maker com drivers arduino esp32 portas"),
    };

    /// <summary>
    /// Catálogo que a busca pode mostrar nesta máquina. Desde a fusão
    /// Sistema + Meu notebook em "Minha máquina" (proposta §02/§07),
    /// o destino único existe em qualquer formato de máquina — mesa,
    /// notebook ou desconhecido —, então nenhum formato esconde a
    /// entrada: o que muda com o formato é o conteúdo da ficha (as
    /// seções próprias de notebook somem numa mesa, na própria página),
    /// nunca o endereço. O parâmetro fica pela assinatura dos chamadores.
    /// </summary>
    internal static IReadOnlyList<PageSearchEntry> VisibleEntries(
        NotebookKind? kind, IReadOnlyList<PageSearchEntry>? source = null) =>
        (source ?? Catalog).ToList();

    /// <summary>
    /// Atalho da busca é Ctrl+K exato: Ctrl+Shift+K e AltGr+K (Ctrl+Alt
    /// em layout ABNT) pertencem ao campo de texto, não à busca.
    /// </summary>
    internal static bool IsSearchShortcut(
        bool isK, bool control, bool shift, bool alt, bool windows) =>
        isK && control && !shift && !alt && !windows;

    internal static IReadOnlyList<PageSearchEntry> Filter(string? query) =>
        Filter(query, Catalog);

    /// <summary>Mesmo filtro sobre um catálogo dado (o modo Low usa
    /// o catálogo reduzido dele, sem páginas avançadas). SEM CORTE
    /// (T8): devolve TODOS os que casam — sem busca, o catálogo dado
    /// inteiro, na ordem dele; com busca, todos os que casam, na ordem
    /// de relevância. A paleta Ctrl+K rola (MaxHeight com a barra
    /// vertical em Auto) e o status anuncia o total que recebe, então
    /// um teto aqui mutilava os dois catálogos sem sinal nenhum
    /// (8 de 20 no completo, 8 de 9 no Low). Nenhum chamador passava
    /// teto: o parâmetro sai de verdade, sem teto escondido.</summary>
    internal static IReadOnlyList<PageSearchEntry> Filter(
        string? query, IReadOnlyList<PageSearchEntry> source)
    {
        string normalized = Normalize(query);
        if (normalized.Length == 0) return source.ToList();
        string[] terms = normalized.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return source
            .Select(entry => (Entry: entry, Score: Score(entry, normalized, terms)))
            .Where(x => x.Score >= 0)
            .OrderByDescending(x => x.Score)
            .ThenBy(x => x.Entry.Title, StringComparer.CurrentCultureIgnoreCase)
            .Select(x => x.Entry)
            .ToList();
    }

    private static int Score(PageSearchEntry entry, string query, string[] terms)
    {
        string title = Normalize(entry.Title);
        string haystack = title + " " + Normalize(entry.Keywords);
        if (terms.Any(term => !haystack.Contains(term, StringComparison.Ordinal)))
            return -1;
        if (title == query) return 100;
        if (title.StartsWith(query, StringComparison.Ordinal)) return 80;
        if (title.Contains(query, StringComparison.Ordinal)) return 60;
        return 40;
    }

    /// <summary>Texto ao vivo da busca: contagem e página selecionada
    /// (as setas mudam a seleção sem mover o foco, então o leitor só
    /// sabe onde está se o status disser).</summary>
    internal static string StatusText(int count, string? selectedTitle)
    {
        if (count <= 0) return "Nenhuma página encontrada.";
        string selected = string.IsNullOrWhiteSpace(selectedTitle)
            ? "" : $" Selecionada: {selectedTitle.Trim()}.";
        return $"{PluralText.Count(count, "página encontrada", "páginas encontradas")}.{selected} Use as setas e Enter.";
    }

    internal static string Normalize(string? value)
    {
        string decomposed = (value ?? "").Trim().ToLowerInvariant()
            .Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(decomposed.Length);
        foreach (char c in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark)
                continue;
            sb.Append(char.IsLetterOrDigit(c) ? c : ' ');
        }
        return string.Join(" ", sb.ToString()
            .Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }
}


