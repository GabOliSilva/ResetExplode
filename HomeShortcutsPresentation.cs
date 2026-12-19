namespace ResetExplode;

/// <summary>Atalho vivo da Visão geral: título da área, o dado real dela e a página de destino.</summary>
public sealed record HomeShortcut(string Key, string Title, string Detail, string Page);

/// <summary>
/// Apresentação pura da faixa 4 da Visão geral (repaginação "Azul
/// Sinal" aprovada por Gabriel em 2026-12-18,
/// files/design-elite/03-proposta-por-tela.md §01): atalhos vivos
/// para Jogos, Histórico e Cuidados, cada um com o dado real da sua
/// área. A regra da proposta é dura: cartão sem conteúdo real não
/// entra — detalhe nulo, vazio ou só com espaços deixa o cartão fora
/// da lista, e sem nenhum cartão a faixa inteira some. A janela só
/// coleta os textos (último teste de jogo salvo, evento mais
/// recente, disco C:) e atribui; nenhuma coleta nova nasce aqui.
/// </summary>
internal static class HomeShortcutsPresentation
{
    internal static List<HomeShortcut> Build(
        string? jogosDetail, string? historicoDetail, string? cuidadosDetail)
    {
        var list = new List<HomeShortcut>();
        if (!string.IsNullOrWhiteSpace(jogosDetail))
            list.Add(new HomeShortcut("jogos", "Jogos", jogosDetail.Trim(), "PageGames"));
        if (!string.IsNullOrWhiteSpace(historicoDetail))
            list.Add(new HomeShortcut("historico", "Histórico", historicoDetail.Trim(), "PageHistory"));
        if (!string.IsNullOrWhiteSpace(cuidadosDetail))
            list.Add(new HomeShortcut("cuidados", "Cuidados", cuidadosDetail.Trim(), "PageComponents"));
        return list;
    }
}
