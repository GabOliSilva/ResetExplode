namespace ResetExplode;

/// <summary>
/// Alerta de disco crítico no histórico, sem spam: o mesmo disco só gera
/// um evento a cada 24 horas. O evento nunca carrega número de série —
/// só o título do cartão (modelo) e os motivos já mostrados na tela.
/// Como é erro de diagnóstico, a central de recomendações o destaca.
/// </summary>
internal static class DiskAlerts
{
    internal static string TitleFor(string? cardTitle) =>
        "Disco crítico: " + (string.IsNullOrWhiteSpace(cardTitle)
            ? "disco sem nome" : cardTitle.Trim());

    internal static bool ShouldRecord(
        IReadOnlyList<HistoryEvent> events, string cardTitle, DateTimeOffset nowUtc)
    {
        string title = TitleFor(cardTitle);
        return !events.Any(e =>
            string.Equals(e.Title, title, StringComparison.OrdinalIgnoreCase)
            && e.TimestampUtc >= nowUtc.AddHours(-24)
            && e.TimestampUtc <= nowUtc.AddMinutes(5));
    }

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
            if (!ShouldRecord(known, card.Title, nowUtc)) continue;
            string summary = string.IsNullOrWhiteSpace(card.Reasons)
                ? "A saúde do disco foi classificada como crítica. Faça backup dos arquivos importantes e considere substituir o disco."
                : card.Reasons.Trim() + " Faça backup dos arquivos importantes e considere substituir o disco.";
            record(TitleFor(card.Title), summary);
            known.Add(new HistoryEvent("", nowUtc, "diagnostico", TitleFor(card.Title),
                summary, "erro", new Dictionary<string, double>()));
            recorded++;
        }
        return recorded;
    }
}
