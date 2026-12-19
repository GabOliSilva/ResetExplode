using System.Globalization;
using System.Text;

namespace ResetExplode;

/// <summary>Página encontrável pela busca da barra superior.</summary>
public sealed record PageSearchEntry(
    string Title, string PageTag, string NavName, string Keywords)
{
    public string Headline => Title;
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
        new PageSearchEntry("Sistema", "PageSystem", "NavSystem", "hardware cpu memoria placa mae relatorio"),
        new PageSearchEntry("Sensores", "PageSensors", "NavSensors", "temperatura voltagem ventoinha fan"),
        new PageSearchEntry("Placa de vídeo", "PageGpu", "NavGpu", "gpu video vram driver"),
        new PageSearchEntry("Discos", "PageDisks", "NavDisks", "ssd hdd nvme smart saude armazenamento"),
        new PageSearchEntry("Energia", "PageEnergy", "NavEnergy", "bateria plano consumo"),
        new PageSearchEntry("Meu notebook", "PageNotebook", "NavNotebook", "notebook modelo limites capacidades comprar recomendar bateria laptop usb usb-c conectores portas thunderbolt type-c"),
        new PageSearchEntry("Rede", "PageNet", "NavNet", "internet ping dns download upload latencia"),
        new PageSearchEntry("Relatório", "PageReport", "NavReport", "relatorio exportar enviar ajuda pacote tudo arquivo"),
        new PageSearchEntry("Histórico", "PageHistory", "NavHistory", "eventos recomendacoes antes depois importar exportar"),
        new PageSearchEntry("Ajustes", "PageSettings", "NavSettings", "alertas atualizacao modo low preferencias configuracoes notificacoes sentinela"),
        new PageSearchEntry("Biblioteca", "PageLauncher", "NavLauncher", "jogos steam epic gog ubisoft perfis"),
        new PageSearchEntry("FPS estimado", "PageGames", "NavGames", "jogos desempenho fps catalogo"),
        new PageSearchEntry("Gargalo", "PageBottleneck", "NavBottleneck", "sessao cpu gpu limitador jogo"),
        new PageSearchEntry("Overlay", "PageOverlay", "NavOverlay", "fps temperatura sobre jogo"),
        new PageSearchEntry("Benchmark", "PageBench", "NavBench", "teste desempenho cpu gpu disco memoria ray tracing"),
        new PageSearchEntry("Teste de estresse", "PageStress", "NavStress", "estabilidade temperatura carga stress"),
        new PageSearchEntry("Overclock", "PageOc", "NavOc", "gpu clock energia limite desligando cortando fonte checklist diagnostico travando"),
        new PageSearchEntry("Otimização", "PageOptimize", "NavOptimize", "ajustes limpeza desempenho"),
        new PageSearchEntry("Inicialização", "PageStartup", "NavStartup", "boot programas windows iniciar"),
        new PageSearchEntry("Instalar apps", "PageApps", "NavApps", "programas aplicativos winget"),
        new PageSearchEntry("Drivers", "PageDriver", "NavDriver", "atualizar gpu chipset rede audio ddu limpeza desinstalar driver video wagnardsoft"),
        new PageSearchEntry("Integração", "PageInteg", "NavInteg", "rgb luz dispositivos"),
        new PageSearchEntry("Portas COM", "PageMakerPorts", "NavMakerPorts", "serial usb maker"),
        new PageSearchEntry("Drivers seriais", "PageMakerDrv", "NavMakerDrv", "serial usb maker com"),
    };

    /// <summary>
    /// Catálogo que a busca pode mostrar nesta máquina: a regra de
    /// formato (NavigationRules.NotebookEntryVisible) tira a entrada
    /// do notebook quando a mesa está comprovada — nem pelo nome nem
    /// por palavra-chave ela aparece. As demais entradas passam
    /// intactas, na mesma ordem.
    /// </summary>
    internal static IReadOnlyList<PageSearchEntry> VisibleEntries(
        NotebookKind? kind, IReadOnlyList<PageSearchEntry>? source = null) =>
        (source ?? Catalog)
            .Where(e => e.PageTag != "PageNotebook" ||
                        NavigationRules.NotebookEntryVisible(kind))
            .ToList();

    /// <summary>
    /// Atalho da busca é Ctrl+K exato: Ctrl+Shift+K e AltGr+K (Ctrl+Alt
    /// em layout ABNT) pertencem ao campo de texto, não à busca.
    /// </summary>
    internal static bool IsSearchShortcut(
        bool isK, bool control, bool shift, bool alt, bool windows) =>
        isK && control && !shift && !alt && !windows;

    internal static IReadOnlyList<PageSearchEntry> Filter(string? query, int take = 8) =>
        Filter(query, Catalog, take);

    /// <summary>Mesmo filtro sobre um catálogo dado (o modo Low usa
    /// o catálogo reduzido dele, sem páginas avançadas).</summary>
    internal static IReadOnlyList<PageSearchEntry> Filter(
        string? query, IReadOnlyList<PageSearchEntry> source, int take = 8)
    {
        if (take <= 0) return Array.Empty<PageSearchEntry>();
        string normalized = Normalize(query);
        if (normalized.Length == 0) return source.Take(take).ToList();
        string[] terms = normalized.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return source
            .Select(entry => (Entry: entry, Score: Score(entry, normalized, terms)))
            .Where(x => x.Score >= 0)
            .OrderByDescending(x => x.Score)
            .ThenBy(x => x.Entry.Title, StringComparer.CurrentCultureIgnoreCase)
            .Take(take)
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


