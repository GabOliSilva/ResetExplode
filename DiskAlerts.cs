namespace ResetExplode;

/// <summary>
/// Alerta de disco crítico no histórico, sem spam: o mesmo disco só gera
/// um evento a cada 24 horas. O evento nunca carrega número de série —
/// só o título do cartão (modelo) e os motivos já mostrados na tela.
/// Como é erro de diagnóstico, a central de recomendações o destaca.
/// MF-ALERTA-DISCO-IDENTIDADE (item 13 da rodada 2): a deduplicação
/// era só pelo modelo, e dois discos físicos do mesmo modelo se
/// bloqueavam — o segundo nunca ganhava registro próprio. A identidade
/// do registro é o índice físico do disco (o Windows numera cada
/// unidade física; não é dado pessoal nem série), que entra no título
/// a partir do segundo disco (índice 1 em diante; o disco 0 mantém o
/// título histórico). O serial segue fora do evento.
/// </summary>
internal static class DiskAlerts
{
    internal static string TitleFor(string? cardTitle) =>
        "Disco crítico: " + (string.IsNullOrWhiteSpace(cardTitle)
            ? "disco sem nome" : cardTitle.Trim());

    /// <summary>Título do registro de um cartão: modelo + índice
    /// físico quando ele separa este disco dos demais.</summary>
    internal static string TitleForCard(DiskHealthCard card) =>
        card.Index > 0
            ? TitleFor(card.Title) + $" (disco {card.Index})"
            : TitleFor(card.Title);

    internal static bool ShouldRecord(
        IReadOnlyList<HistoryEvent> events, string cardTitle, DateTimeOffset nowUtc) =>
        ShouldRecordByTitle(events, TitleFor(cardTitle), nowUtc);

    internal static bool ShouldRecord(
        IReadOnlyList<HistoryEvent> events, DiskHealthCard card, DateTimeOffset nowUtc) =>
        ShouldRecordByTitle(events, TitleForCard(card), nowUtc);

    private static bool ShouldRecordByTitle(
        IReadOnlyList<HistoryEvent> events, string title, DateTimeOffset nowUtc) =>
        !events.Any(e =>
            string.Equals(e.Title, title, StringComparison.OrdinalIgnoreCase)
            && e.TimestampUtc >= nowUtc.AddHours(-24)
            && e.TimestampUtc <= nowUtc.AddMinutes(5));

    /// <summary>Registra os cartões críticos ainda não registrados hoje. Devolve quantos entraram.</summary>
    internal static int RecordCritical(
        IReadOnlyList<DiskHealthCard> cards,
        IReadOnlyList<HistoryEvent> existing,
        DateTimeOffset nowUtc,
        Action<string, string> record)
    {
        int recorded = 0;
        var known = existing.ToList();
        foreach (DiskHealthCard card in cards.Where(c => c.Verdict == DiskVerdict.Critical))
        {
            if (!ShouldRecord(known, card, nowUtc)) continue;
            string summary = string.IsNullOrWhiteSpace(card.Reasons)
                ? "A saúde do disco foi classificada como crítica. Faça backup dos arquivos importantes e considere substituir o disco."
                : card.Reasons.Trim() + " Faça backup dos arquivos importantes e considere substituir o disco.";
            record(TitleForCard(card), summary);
            known.Add(new HistoryEvent("", nowUtc, "diagnostico", TitleForCard(card),
                summary, "erro", new Dictionary<string, double>()));
            recorded++;
        }
        return recorded;
    }
}
