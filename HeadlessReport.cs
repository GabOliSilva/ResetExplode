using System.Globalization;
using System.Text;

namespace ResetExplode;

/// <summary>
/// Resumo de suporte sem janela (--resumo-historico &lt;arquivo&gt;): texto
/// puro a partir só do histórico local — contagens, tendência de saúde,
/// recomendações e eventos recentes. Sem nome da máquina, série, caminho
/// do usuário, rede ou administrador; serve para anexar num pedido de
/// ajuda ou rodar por script/tarefa agendada do próprio usuário.
/// </summary>
internal static class HeadlessReport
{
    internal const int MaxRecentEvents = 20;

    internal static string Build(IReadOnlyList<HistoryEvent> events, DateTimeOffset nowUtc)
    {
        DateTimeOffset now = nowUtc.ToUniversalTime();
        var sb = new StringBuilder();
        sb.Append("RESET EXPLODE — resumo do histórico local\n");
        sb.Append("Gerado em ")
            .Append(now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture))
            .Append(" UTC, sem nome da máquina nem dados pessoais.\n\n");

        sb.Append("Eventos no histórico: ")
            .Append(events.Count.ToString(CultureInfo.InvariantCulture)).Append('\n');
        foreach (var group in events
                     .GroupBy(e => e.Category, StringComparer.OrdinalIgnoreCase)
                     .OrderBy(g => g.Key, StringComparer.OrdinalIgnoreCase))
        {
            sb.Append("- ").Append(SingleLine(group.Key)).Append(": ")
                .Append(group.Count().ToString(CultureInfo.InvariantCulture)).Append('\n');
        }

        HealthTrendResult trend = HealthTrend.Build(events, now);
        sb.Append("\nTendência de saúde (").Append(trend.Direction).Append("): ")
            .Append(trend.Text).Append('\n');

        IReadOnlyList<Recommendation> recommendations = RecommendationEngine.Build(events, now);
        sb.Append("\nRecomendações:\n");
        if (recommendations.Count == 0)
            sb.Append("- Nenhuma recomendação a partir do histórico atual.\n");
        foreach (Recommendation recommendation in recommendations)
        {
            sb.Append("- ").Append(SingleLine(recommendation.Title)).Append(": ")
                .Append(SingleLine(recommendation.Detail)).Append('\n');
        }

        sb.Append("\nEventos recentes:\n");
        var recent = events
            .OrderByDescending(e => e.TimestampUtc)
            .Take(MaxRecentEvents)
            .ToList();
        if (recent.Count == 0)
            sb.Append("- Nenhum evento registrado ainda.\n");
        foreach (HistoryEvent e in recent)
        {
            sb.Append("- ")
                .Append(e.TimestampUtc.ToUniversalTime()
                    .ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture))
                .Append(" UTC [").Append(SingleLine(e.Category)).Append('/')
                .Append(SingleLine(e.Severity)).Append("] ")
                .Append(SingleLine(e.Title)).Append(" — ")
                .Append(SingleLine(e.Summary)).Append('\n');
        }
        return sb.ToString();
    }

    /// <summary>Texto de evento nunca quebra a linha do resumo.</summary>
    internal static string SingleLine(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return "";
        var chars = text.Trim()
            .Select(c => c is '\n' or '\r' or '\t' ? ' ' : c)
            .ToArray();
        string clean = new string(chars);
        return clean.Length <= 500 ? clean : TextCut.Prefix(clean, 500).TrimEnd();
    }
}
