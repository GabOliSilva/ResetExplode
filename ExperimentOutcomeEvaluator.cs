namespace ResetExplode;

/// <summary>Veredito pós-intervenção: direção, números e texto honesto.</summary>
internal sealed record OutcomeVerdict(
    string Direction, int EpisodesAfter, TimeSpan ObservationWindow, string Text);

/// <summary>
/// Depois de um passo do checklist, compara episódios de desligamento
/// antes/depois sem afirmar causa nem "resolvido" cedo demais: sem
/// janela mínima de observação (48 h ou o intervalo mediano anterior,
/// o maior), o veredito é obrigatoriamente inconclusivo. Corte depois
/// da intervenção é "não resolveu (ou não era só isso)".
/// </summary>
internal static class ExperimentOutcomeEvaluator
{
    internal static readonly TimeSpan MinObservation = TimeSpan.FromHours(48);

    /// <summary>
    /// Prazo de observação exigido: 48 h ou o intervalo mediano
    /// anterior, o maior. Fonte única para veredito e janela ativa.
    /// </summary>
    internal static TimeSpan RequiredObservation(TimeSpan? medianInterval) =>
        medianInterval is { } median && median > MinObservation
            ? median : MinObservation;

    internal static OutcomeVerdict Evaluate(
        PowerExperimentRun run,
        IReadOnlyList<WindowsEventSample> events,
        DateTimeOffset now)
    {
        DateTimeOffset start = run.StartedAt;
        TimeSpan window = now > start ? now - start : TimeSpan.Zero;
        var before = events.Where(e => e.When < start).ToList();
        var after = events.Where(e => e.When >= start && e.When <= now.AddMinutes(5)).ToList();
        ShutdownPatternResult patternBefore = ShutdownPattern.Analyze(before, start);
        ShutdownPatternResult patternAfter = ShutdownPattern.Analyze(after, now);
        int episodesAfter = patternAfter.EpisodeCount;

        if (episodesAfter > 0)
            return new OutcomeVerdict("nao-resolveu", episodesAfter, window,
                $"{PluralText.Count(episodesAfter, "episódio", "episódios")} de desligamento depois do passo " +
                $"({window.TotalHours:0.#} h de observação): a mudança não resolveu, " +
                "ou não era só isso. Registre o desfecho e siga para o próximo passo " +
                "sem repetir carga para confirmar.");

        TimeSpan required = RequiredObservation(patternBefore.MedianInterval);
        if (window < required)
        {
            // Sem mediana anterior (0 ou 1 episódio) não existe ritmo:
            // dizer "a cada 0,0 h (mediana)" inventava um número.
            string ritmo = patternBefore.MedianInterval is { } mediana
                ? $"antes os cortes vinham a cada {mediana.TotalHours:0.#} h (mediana) e "
                : $"antes havia só {PluralText.Count(patternBefore.EpisodeCount, "episódio registrado", "episódios registrados")}, sem ritmo anterior para comparar, e ";
            // Janela truncada e mínimo para cima: "ainda é cedo" nunca
            // exibe os dois lados iguais (47,96 h virando "48 h" dos dois).
            double shownWindow = Math.Floor(window.TotalHours * 10) / 10;
            double shownRequired = Math.Ceiling(required.TotalHours * 10) / 10;
            return new OutcomeVerdict("cedo", 0, window,
                $"Nenhum corte em {shownWindow:0.#} h, mas ainda é cedo: {ritmo}" +
                $"o mínimo de observação é {shownRequired:0.#} h. " +
                "Não conclua que resolveu.");
        }

        // Sem base anterior (0 ou 1 episódio) não há ritmo para
        // comparar: período limpo é inconclusivo, nunca "melhora".
        if (patternBefore.EpisodeCount < 2)
            return new OutcomeVerdict("sem-base", 0, window,
                $"Nenhum corte em {window.TotalHours:0.#} h de observação, mas " +
                $"antes havia só {PluralText.Count(patternBefore.EpisodeCount, "episódio registrado", "episódios registrados")}: " +
                "sem base anterior não dá para afirmar " +
                "melhora. Continue observando e registre se cortar.");

        string medianaTexto = patternBefore.MedianInterval is { } medianaFinal
            ? $", mediana de {medianaFinal.TotalHours:0.#} h" : "";
        return new OutcomeVerdict("melhora", 0, window,
            $"Nenhum corte em {window.TotalHours:0.#} h de observação, acima do mínimo " +
            $"de {required.TotalHours:0.#} h e do ritmo anterior " +
            $"({PluralText.Count(patternBefore.EpisodeCount, "episódio", "episódios")} antes{medianaTexto}). Indício de " +
            "melhora, não prova de causa: continue observando.");
    }
}
