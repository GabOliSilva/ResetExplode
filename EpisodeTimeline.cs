using System.Globalization;

namespace ResetExplode;

/// <summary>Um fato da linha do tempo do episódio, já em texto seguro.</summary>
internal sealed record TimelineEntry(DateTimeOffset When, string Text);

/// <summary>
/// Linha do tempo unificada do episódio: ligar, passo do checklist,
/// marcador de sintoma, corte e tela azul na mesma sequência, para
/// separar "corta sob carga" de "corta logo após ligar" sem cruzar
/// telas. Só interpretação pura do que já foi lido; proximidade no
/// tempo é anotada como fato, nunca como causa. Marcador entra só
/// pelo tipo (rótulo livre não vaza para o pacote anonimizado).
/// </summary>
internal static class EpisodeTimeline
{
    internal const int MaxEntries = 20;

    internal static List<TimelineEntry> Build(
        IReadOnlyList<WindowsEventSample> events,
        IReadOnlyList<PowerExperimentRun> runs,
        IReadOnlyList<SessionMarker> markers,
        DateTimeOffset now)
    {
        var entries = new List<TimelineEntry>();
        var boots = events.Where(ShutdownPattern.IsBoot)
            .Select(e => e.When).OrderBy(t => t).ToList();
        SleepWakeResult sleepWake = SleepWakeForensics.Analyze(events, now);
        var bootEntries = boots
            .Select(b => new TimelineEntry(b, "PC ligou"))
            .Concat(events.Where(GuidedDiagnosis.IsCleanShutdown)
                .Select(e => new TimelineEntry(e.When, "desligamento limpo")))
            .Concat(sleepWake.SleepTimes.Select(
                s => new TimelineEntry(s, "PC suspendeu")))
            .Concat(sleepWake.WakeEntries.Select(w => new TimelineEntry(
                w.At,
                "PC acordou" +
                (WakeSource.Label(w.Source) is { Length: > 0 } fonte
                    ? $" ({fonte})" : "") +
                (w.SleptFor is { } slept
                    ? $" (sono de {FormatSpan(slept)})" : ""))))
            .OrderBy(e => e.When)
            .ToList();

        ShutdownPatternResult pattern = ShutdownPattern.Analyze(events, now);
        foreach (DateTimeOffset episode in pattern.Episodes)
        {
            // Select para anulável: FirstOrDefault de DateTimeOffset
            // devolveria MinValue, não null, e inventaria um delta.
            DateTimeOffset? boot = boots.Where(b => b < episode)
                .OrderByDescending(b => b)
                .Select(b => (DateTimeOffset?)b).FirstOrDefault();
            // O boot que registra o próprio corte fica a segundos dele;
            // só anota quando há distância real.
            string delta = boot is { } b && episode - b > ShutdownPattern.PairWindow
                ? $" ({FormatSpan(episode - b)} após ligar)"
                : "";
            entries.Add(new TimelineEntry(episode, "corte abrupto" + delta));
        }

        foreach (WindowsEventSample e in GuidedDiagnosis.BugcheckEpisodes(events.ToList()))
        {
            string code = e.BugcheckCode is { } c && c != 0
                ? " " + BugcheckCatalog.Format(c) : "";
            entries.Add(new TimelineEntry(e.When, "tela azul" + code));
        }

        foreach (PowerExperimentRun run in runs)
        {
            PowerExperimentStep? step = PowerExperiment.StepById(run.StepId);
            if (step == null) continue;
            entries.Add(new TimelineEntry(run.StartedAt,
                $"passo do checklist: {step.Title} ({PowerExperiment.OutcomeText(run.Outcome)})"));
        }

        foreach (SessionMarker marker in markers)
            entries.Add(new TimelineEntry(marker.At,
                "marcador: " + SessionMarkerKinds.Display(
                    SessionMarkerKinds.Normalize(marker.Kind)).ToLowerInvariant()));

        // Fatos (corte, passo, marcador, tela azul) têm vaga reservada:
        // PC que dorme/acorda o dia todo não expulsa o episódio com
        // 20 boots. Boots preenchem o restante, os mais recentes.
        var facts = entries
            .Where(e => e.When <= now.AddMinutes(5))
            .OrderBy(e => e.When)
            .TakeLast(MaxEntries)
            .ToList();
        int bootSlots = MaxEntries - facts.Count;
        var keptBoots = bootEntries
            .Where(e => e.When <= now.AddMinutes(5))
            .TakeLast(Math.Max(0, bootSlots));
        return facts.Concat(keptBoots)
            .OrderBy(e => e.When)
            .ToList();
    }

    /// <summary>
    /// Linhas com tempo relativo ("há 2 h"), sem instante absoluto:
    /// é o formato do pacote anonimizado.
    /// </summary>
    internal static List<string> DescribeRelative(
        IReadOnlyList<TimelineEntry> entries, DateTimeOffset now) =>
        entries.Select(e => string.Create(CultureInfo.InvariantCulture,
            $"- há {FormatSpan(now - e.When)}: {e.Text}")).ToList();

    internal static string FormatSpan(TimeSpan span)
    {
        if (span < TimeSpan.Zero) span = TimeSpan.Zero;
        if (span.TotalMinutes < 1) return "menos de 1 min";
        // Promove de unidade pelo valor exibido: 59,6 min não vira
        // "60 min" (60,0 vira "1 h") e 47,96 h não vira "48 h".
        if (Math.Round(span.TotalMinutes, MidpointRounding.AwayFromZero) < 60)
            return string.Create(CultureInfo.InvariantCulture,
                $"{span.TotalMinutes:0} min");
        if (Math.Round(span.TotalHours, 1, MidpointRounding.AwayFromZero) < 48)
            return string.Create(CultureInfo.InvariantCulture,
                $"{span.TotalHours:0.#} h");
        return string.Create(CultureInfo.InvariantCulture,
            $"{span.TotalDays:0.#} {PluralText.Word(span.TotalDays, "dia", "dias")}");
    }
}
