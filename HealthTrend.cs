namespace ResetExplode;

/// <summary>Tendência de saúde do PC a partir só do histórico local.</summary>
internal sealed record HealthTrendResult(
    int RecentProblems, int PreviousProblems,
    int RecentErrors, int PreviousErrors,
    string Direction, string Text);

/// <summary>
/// Tendência de saúde sem inventar causa: compara avisos/erros de
/// diagnóstico dos últimos 7 dias com os 7 dias anteriores, só com
/// eventos do histórico local. Evento no futuro além da tolerância de
/// relógio (5 min) não conta em nenhuma janela. Sem base anterior, diz
/// que ainda não há comparação — nunca afirma melhora/piora sem dados.
/// Queda de problemas NÃO é melhora quando a observação também caiu
/// (F11.2): se a semana recente tem menos eventos de diagnóstico sem
/// problema (sessões e diagnósticos registrados) que a anterior, a
/// queda pode ser só menos diagnóstico feito, não PC melhor — nesse
/// caso a direção é "inconclusivo", nunca "melhorando".
/// </summary>
internal static class HealthTrend
{
    internal const int WindowDays = 7;

    internal static HealthTrendResult Build(
        IReadOnlyList<HistoryEvent> events, DateTimeOffset nowUtc)
    {
        DateTimeOffset now = nowUtc.ToUniversalTime();
        DateTimeOffset recentStart = now.AddDays(-WindowDays);
        DateTimeOffset previousStart = now.AddDays(-2 * WindowDays);

        bool IsDiagnostic(HistoryEvent e) =>
            string.Equals(e.Category, "diagnostico", StringComparison.OrdinalIgnoreCase);
        bool IsProblem(HistoryEvent e) =>
            IsDiagnostic(e)
            && (string.Equals(e.Severity, "aviso", StringComparison.OrdinalIgnoreCase)
                || string.Equals(e.Severity, "erro", StringComparison.OrdinalIgnoreCase));
        bool IsError(HistoryEvent e) =>
            IsProblem(e)
            && string.Equals(e.Severity, "erro", StringComparison.OrdinalIgnoreCase);

        var recent = events.Where(e => IsProblem(e)
            && e.TimestampUtc >= recentStart
            && e.TimestampUtc <= now.AddMinutes(5)).ToList();
        var previous = events.Where(e => IsProblem(e)
            && e.TimestampUtc >= previousStart
            && e.TimestampUtc < recentStart).ToList();

        int recentErrors = recent.Count(IsError);
        int previousErrors = previous.Count(IsError);

        // Observação de cada janela: eventos de diagnóstico SEM
        // problema (ex.: sessão de sensores gravada, severidade
        // "info"). É o denominador honesto da tendência (F11.2):
        // problema só aparece no histórico quando há diagnóstico
        // registrado, então menos problema com menos observação
        // não prova melhora nenhuma.
        int recentObserved = events.Count(e => IsDiagnostic(e) && !IsProblem(e)
            && e.TimestampUtc >= recentStart
            && e.TimestampUtc <= now.AddMinutes(5));
        int previousObserved = events.Count(e => IsDiagnostic(e) && !IsProblem(e)
            && e.TimestampUtc >= previousStart
            && e.TimestampUtc < recentStart);

        string direction;
        string text;
        if (recent.Count == 0 && previous.Count == 0)
        {
            direction = "sem registros";
            text = "Nenhum aviso ou erro de diagnóstico nos últimos 14 dias. " +
                   "Continue usando normalmente; se algo travar ou desligar, " +
                   "grave uma sessão de sensores para ter dados do episódio.";
        }
        else if (previous.Count == 0)
        {
            direction = "sem base anterior";
            text = $"{PluralText.Count(recent.Count, "aviso/erro", "avisos/erros")} de diagnóstico nos últimos 7 dias " +
                   $"({PluralText.Count(recentErrors, "erro", "erros")}), sem registros na semana anterior para comparar. " +
                   "A tendência aparece quando houver duas semanas de histórico.";
        }
        else if (recent.Count < previous.Count && recentObserved < previousObserved)
        {
            // F11.2: menos problemas E menos diagnósticos registrados.
            // Afirmar "melhorando" aqui confundiria menos observação
            // com melhora; o veredito honesto é não concluir.
            direction = "inconclusivo";
            text = $"Problemas de diagnóstico caíram de {previous.Count} para {recent.Count} " +
                   $"na comparação entre as duas últimas semanas, mas os diagnósticos " +
                   $"sem problema registrados também caíram de {previousObserved} para {recentObserved}: " +
                   "com menos diagnósticos na semana recente, a queda pode ser só menos " +
                   "observação, não melhora. A melhora aparece quando há menos problemas " +
                   "sem haver menos diagnósticos registrados.";
        }
        else if (recent.Count < previous.Count)
        {
            direction = "melhorando";
            text = $"Problemas de diagnóstico caíram de {previous.Count} para {recent.Count} " +
                   $"na comparação entre as duas últimas semanas ({PluralText.Count(recentErrors, "erro recente", "erros recentes")}).";
        }
        else if (recent.Count > previous.Count)
        {
            direction = "piorando";
            text = $"Problemas de diagnóstico subiram de {previous.Count} para {recent.Count} " +
                   $"na comparação entre as duas últimas semanas ({PluralText.Count(recentErrors, "erro recente", "erros recentes")}). " +
                   "Veja os eventos recentes e as recomendações abaixo.";
        }
        else
        {
            direction = "estável";
            text = $"Problemas de diagnóstico estáveis: {recent.Count} nas duas últimas semanas " +
                   $"({PluralText.Count(recentErrors, "erro recente", "erros recentes")}).";
        }

        return new HealthTrendResult(
            recent.Count, previous.Count, recentErrors, previousErrors, direction, text);
    }
}

