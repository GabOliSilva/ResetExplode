using System.Globalization;

namespace ResetExplode;

/// <summary>Evento recente exibido no painel (ícone, título, detalhe, valor e quando).</summary>
public sealed record DashEvent(string Icon, string Title, string Detail, string Value, DateTime At)
{
    public string When => WhenText(DateTime.Today);

    /// <summary>"hoje HH:mm" para eventos de hoje; "dd/MM HH:mm" para os demais.</summary>
    internal string WhenText(DateTime today) =>
        At.Date == today.Date ? $"hoje {At:HH:mm}" : $"{At:dd/MM HH:mm}";
}

/// <summary>
/// Apresentação pura dos eventos recentes do painel: resultados salvos de
/// benchmark/verificação viram eventos e se misturam aos da sessão atual.
/// Sem UI: a janela só atribui a lista ao controle.
/// </summary>
internal static class BenchEventPresentation
{
    /// <summary>Eventos exibidos no painel.</summary>
    internal const int MaxShown = 4;

    /// <summary>Ícone e título de um teste salvo; desconhecido usa o próprio nome.</summary>
    internal static (string Icon, string Title) TestLabel(string? test) => test switch
    {
        "gpu" => ("\ue7f4", "Cena de jogo (GPU)"),
        "sim" => ("\ue7fc", "Simulação de jogo"),
        "mem" => ("\ueda2", "Memória e carregamento"),
        "oc" => ("\uec4a", "Verificação de estabilidade"),
        "disk" => ("\ueda2", "Benchmark de disco"),
        _ => ("\ue8b9", test ?? ""),
    };

    /// <summary>
    /// Divide o resumo salvo no primeiro "·": antes é o valor em destaque,
    /// depois é o detalhe (o restante, com outros "·", fica no detalhe).
    /// </summary>
    internal static (string Value, string Detail) SplitSummary(string? summary)
    {
        if (string.IsNullOrEmpty(summary)) return ("", "");
        int i = summary.IndexOf('·', StringComparison.Ordinal);
        return i < 0
            ? (summary.Trim(), "")
            : (summary[..i].Trim(), summary[(i + 1)..].Trim());
    }

    /// <summary>
    /// Eventos de sessões anteriores: render com vários núcleos vence o de um núcleo só
    /// do mesmo registro; registro sem nota não vira evento.
    /// </summary>
    internal static List<DashEvent> Saved(
        IReadOnlyList<BenchRun> runs, IReadOnlyList<BenchRecord> records, CultureInfo culture)
    {
        var events = new List<DashEvent>();
        foreach (var r in runs)
        {
            if (FiniteText.IsScore(r.Multi))
                events.Add(new DashEvent("\ue8b9", "RESET BENCH", "Render · vários núcleos",
                                         $"{FiniteText.Score(r.Multi, "N0", culture)} pts", r.Date));
            else if (FiniteText.IsScore(r.Single))
                events.Add(new DashEvent("\ue8b9", "RESET BENCH", "Render · um núcleo só",
                                         $"{FiniteText.Score(r.Single, "N0", culture)} pts", r.Date));
        }
        foreach (var r in records)
        {
            var (icon, title) = TestLabel(r.Test);
            var (value, detail) = SplitSummary(r.Summary);
            events.Add(new DashEvent(icon, title, detail, value, r.Date));
        }
        return events;
    }

    /// <summary>
    /// Eventos da sessão + salvos, do mais recente para o mais antigo.
    /// Empate de horário mantém o da sessão antes (ordenação estável).
    /// </summary>
    internal static List<DashEvent> MergeTop(
        IReadOnlyList<DashEvent> session, IReadOnlyList<DashEvent> saved, int take = MaxShown) =>
        session.Concat(saved).OrderByDescending(e => e.At).Take(Math.Max(0, take)).ToList();
}
