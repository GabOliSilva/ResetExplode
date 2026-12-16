using System.Globalization;

namespace ResetExplode;

/// <summary>Contexto do episódio mais recente e vizinhança dos cortes.</summary>
internal sealed record ShutdownContextResult(
    TimeSpan? LastEpisodeAge,
    TimeSpan? MinInterval,
    int InterruptedSleeps,
    int WheaNearEpisodes,
    int DisplayNearEpisodes,
    TimeSpan? LastBootGap,
    int Sleeps = 0,
    int Wakes = 0,
    int SleepsWithoutWake = 0,
    int SoonAfterWake = 0,
    TimeSpan? MedianSleep = null,
    string LastShutdownKind = "",
    string WakeSourceSummary = "");

/// <summary>
/// Contexto do corte a partir dos eventos já lidos, sem nova consulta:
/// idade do último episódio, intervalo mínimo entre cortes, suspensões
/// interrompidas (Kernel-Power 41 com SleepInProgress, hoje descartadas
/// em silêncio), WHEA/driver de vídeo registrados perto do registro de
/// um episódio e tempo entre a inicialização anterior e o registro.
/// Atenção ao relógio: o instante do 41/6008 é o registro na
/// inicialização seguinte, não o instante do corte — a redação diz
/// "registrado", nunca "cortou X depois de ligar". Proximidade não é
/// causa afirmada.
/// </summary>
internal static class ShutdownContext
{
    internal static readonly TimeSpan NearWindow = TimeSpan.FromMinutes(15);

    internal static ShutdownContextResult Analyze(
        IReadOnlyList<WindowsEventSample> events, DateTimeOffset now)
    {
        var window = events
            .Where(e => e.When <= now.AddMinutes(5))
            .ToList();
        ShutdownPatternResult pattern = ShutdownPattern.Analyze(window, now);
        IReadOnlyList<DateTimeOffset> episodes = pattern.Episodes;

        TimeSpan? age = episodes.Count == 0
            ? null
            : now - episodes.Max();
        if (age is { } a && a < TimeSpan.Zero) age = TimeSpan.Zero;

        int interruptedSleeps = window.Count(e =>
            e.Provider == "Microsoft-Windows-Kernel-Power" && e.Id == 41 &&
            (e.SleepInProgress ?? 0) > 0);

        int wheaNear = episodes.Count(episode => window.Any(e =>
            GuidedDiagnosis.IsWhea(e) &&
            e.When <= episode && episode - e.When <= NearWindow));
        int displayNear = episodes.Count(episode => window.Any(e =>
            GuidedDiagnosis.IsDisplayReset(e) &&
            e.When <= episode && episode - e.When <= NearWindow));

        TimeSpan? bootGap = null;
        if (episodes.Count > 0)
        {
            DateTimeOffset last = episodes.Max();
            // O 6005 da inicialização que registrou o corte fica a
            // segundos dele; só a inicialização claramente anterior
            // conta como "ligou e depois registrou o corte".
            DateTimeOffset? boot = window
                .Where(ShutdownPattern.IsBoot)
                .Select(e => e.When)
                .Where(t => last - t > ShutdownPattern.PairWindow)
                .OrderByDescending(t => t)
                .Cast<DateTimeOffset?>()
                .FirstOrDefault();
            if (boot is { } b) bootGap = last - b;
        }

        SleepWakeResult sleepWake = SleepWakeForensics.Analyze(window, now);
        // Último desligamento antes do boot mais recente: 6006 sem
        // 41/6008 entre ele e o boot = limpo; 41/6008 = inesperado;
        // sem registro = não identificado. 6006 não distingue desligar
        // de Inicialização Rápida/hibernação — o texto diz isso.
        string lastShutdownKind = "";
        DateTimeOffset? lastBoot = window.Where(ShutdownPattern.IsBoot)
            .Select(e => e.When).OrderByDescending(t => t)
            .Cast<DateTimeOffset?>().FirstOrDefault();
        if (lastBoot is { } bootAt)
        {
            WindowsEventSample? before = window
                .Where(e => e.When < bootAt
                    && (GuidedDiagnosis.IsCleanShutdown(e)
                        || GuidedDiagnosis.IsAbruptShutdown(e)
                        || GuidedDiagnosis.IsUnexpectedShutdown(e)
                        || GuidedDiagnosis.IsInterruptedSleep(e)))
                .OrderByDescending(e => e.When)
                .FirstOrDefault();
            lastShutdownKind = before == null ? "não identificado"
                : GuidedDiagnosis.IsCleanShutdown(before) ? "limpo"
                : GuidedDiagnosis.IsInterruptedSleep(before)
                    ? "suspensão interrompida" : "inesperado";
        }
        return new ShutdownContextResult(
            age, pattern.MinInterval, interruptedSleeps,
            wheaNear, displayNear, bootGap,
            sleepWake.Sleeps, sleepWake.Wakes, sleepWake.WithoutWake,
            pattern.SoonAfterWake, sleepWake.MedianSleep, lastShutdownKind,
            WakeSourceSummaryOf(sleepWake));
    }

    /// <summary>Contagem por categoria conhecida; desconhecida não entra.</summary>
    private static string WakeSourceSummaryOf(SleepWakeResult sleepWake) =>
        string.Join(", ", sleepWake.WakeEntries
            .Where(w => w.Source != WakeSourceCategory.Desconhecida)
            .GroupBy(w => w.Source)
            .OrderByDescending(g => g.Count())
            .Select(g => WakeSource.Label(g.Key) + " " + g.Count() + "x"));

    /// <summary>Texto curto do contexto; vazio quando não há o que dizer.</summary>
    internal static string Describe(ShutdownContextResult context)
    {
        var parts = new List<string>();
        if (context.LastEpisodeAge is { } age)
            parts.Add("último episódio registrado há " + FormatAge(age));
        if (context.MinInterval is { } min)
            parts.Add("menor intervalo entre cortes de " + FormatAge(min));
        if (context.LastBootGap is { } gap)
            parts.Add("o último episódio foi registrado " + FormatAge(gap) +
                      " após a inicialização anterior (o registro acontece " +
                      "ao religar, não no instante do corte)");
        if (context.InterruptedSleeps > 0)
            parts.Add(PluralText.Count(context.InterruptedSleeps, "suspensão interrompida", "suspensões interrompidas") +
                      " no registro " +
                      "(Kernel-Power 41 durante suspensão; não contam " +
                      "como corte abrupto)");
        if (context.WheaNearEpisodes > 0)
            parts.Add("erro WHEA registrado até 15 min antes do registro " +
                      "de " + PluralText.Count(context.WheaNearEpisodes, "episódio", "episódios") +
                      " (proximidade, não causa)");
        if (context.Sleeps > 0 || context.Wakes > 0)
        {
            string sleepText = PluralText.Count(context.Sleeps, "suspensão", "suspensões") + " e " +
                PluralText.Count(context.Wakes, "despertar registrado", "despertares registrados");
            if (context.MedianSleep is { } median)
                sleepText += ", sono mediano de " + FormatAge(median);
            if (context.SleepsWithoutWake > 0)
                sleepText += ", " + PluralText.Count(context.SleepsWithoutWake, "suspensão", "suspensões") +
                    " sem despertar registrado antes do " +
                    "boot/corte seguinte";
            if (context.WakeSourceSummary.Length > 0)
                sleepText += "; fonte do despertar: " + context.WakeSourceSummary;
            if (context.SoonAfterWake > 0)
                sleepText += ", " + PluralText.Count(context.SoonAfterWake, "episódio registrado", "episódios registrados") +
                    " logo após acordar " +
                    "(o registro acontece ao religar, não no instante do corte)";
            parts.Add(sleepText);
        }
        if (context.LastShutdownKind.Length > 0
            && context.LastShutdownKind != "não identificado")
            parts.Add("último desligamento antes do boot mais recente: " +
                context.LastShutdownKind +
                (context.LastShutdownKind == "limpo"
                    ? " (6006 não distingue desligar de Inicialização Rápida/hibernação)"
                    : ""));
        if (context.DisplayNearEpisodes > 0)
            parts.Add("reinício do driver de vídeo registrado até 15 min " +
                      "antes do registro de " + PluralText.Count(context.DisplayNearEpisodes, "episódio", "episódios") +
                      " (proximidade, não causa)");
        return parts.Count == 0
            ? ""
            : "Contexto: " + string.Join("; ", parts) + ".";
    }

    internal static string FormatAge(TimeSpan span)
    {
        if (span < TimeSpan.FromMinutes(2)) return "menos de 2 min";
        // Promove pelo exibido: 119,6 min não vira "120 min" e
        // 47,96 h não vira "48 h" (2 dias vira "2 dias").
        if (Math.Round(span.TotalMinutes, MidpointRounding.AwayFromZero) < 120)
            return span.TotalMinutes.ToString("0", CultureInfo.InvariantCulture) + " min";
        if (Math.Round(span.TotalHours, 1, MidpointRounding.AwayFromZero) < 48)
            return span.TotalHours.ToString("0.#", CultureInfo.InvariantCulture) + " h";
        return span.TotalDays.ToString("0.#", CultureInfo.InvariantCulture) + " " +
            PluralText.Word(span.TotalDays, "dia", "dias");
    }
}
