using System.Globalization;

namespace ResetExplode;

/// <summary>Gravidade de um item de saúde que não está OK.</summary>
public enum DashCheckSeverity
{
    /// <summary>Merece atenção, mas não é um problema confirmado da máquina.</summary>
    Attention,
    /// <summary>Problema confirmado (ex.: erros de hardware registrados).</summary>
    Problem,
}

/// <summary>Item da lista de verificação de saúde do PC no painel.</summary>
public sealed record DashCheck(
    string Title, string Detail, bool Ok,
    DashCheckSeverity Severity = DashCheckSeverity.Attention,
    bool Unreadable = false)
{
    /// <summary>Forma única de dizer que a leitura faltou neste item.</summary>
    public const string NoReadingText = "SEM LEITURA";

    /// <summary>Estado em palavra (três estados): glifo e cor sozinhos não chegam ao leitor de tela nem a quem não distingue as cores. Item sem leitura (Unreadable) nunca vira ATENÇÃO: ATENÇÃO é problema lido, SEM LEITURA é leitura que faltou.</summary>
    public string StatusText => Unreadable ? NoReadingText : Ok ? "OK" : "ATENÇÃO";
}

/// <summary>Veredito possível da página inicial (régua da Visão geral nova).</summary>
public enum HomeVerdictKind
{
    /// <summary>Nenhum item foi lido ainda: nada a afirmar.</summary>
    Unknown,
    /// <summary>Tudo o que foi verificado está bem e a verificação está completa.</summary>
    AllOk,
    /// <summary>Algo merece atenção, sem problema confirmado.</summary>
    Attention,
    /// <summary>Há problema confirmado (erro de hardware registrado).</summary>
    Problem,
    /// <summary>O que foi lido está bem, mas falta verificar parte da saúde.</summary>
    Incomplete,
}

/// <summary>
/// Veredito da página inicial: a frase principal, os motivos (no máximo
/// 3, problemas primeiro) e quantos motivos ficaram fora da exibição.
/// </summary>
public sealed record HomeVerdict(
    HomeVerdictKind Kind, string Headline,
    IReadOnlyList<DashCheck> Reasons, int HiddenReasons);

/// <summary>
/// Apresentação pura dos blocos de nota e de saúde do painel. Sem UI: a
/// janela coleta sensores/registros e atribui os textos retornados.
/// </summary>
internal static class DashSummaryPresentation
{
    /// <summary>Bloco de nota do painel: nota principal, subtítulo, variação e linhas.</summary>
    internal sealed record Scores(
        string Score, string Subtitle, string Delta,
        IReadOnlyList<KeyValuePair<string, string>> Rows);

    /// <summary>
    /// Nota principal = render com vários núcleos mais recente, com variação para o
    /// anterior (a régua calcula; o cartão da Visão geral não exibe o delta —
    /// ficha 1 §2 da Onda Excelência Visual). Linhas com os nomes do mockup
    /// aprovado: 1 núcleo, vários núcleos e a estimativa em jogo (simulação);
    /// a cena de jogo (GPU) mora na página do benchmark.
    /// </summary>
    internal static Scores BuildScores(
        IReadOnlyList<BenchRun> runs, IReadOnlyList<BenchRecord> records, CultureInfo culture)
    {
        var multi = runs.Where(r => FiniteText.IsScore(r.Multi)).ToList();
        string score, subtitle, delta;
        if (multi.Count > 0)
        {
            score = multi[0].Multi!.Value.ToString("N0", culture);
            subtitle = $"pts · render com vários núcleos · {multi[0].Date.ToString("dd/MM HH:mm", culture)}";
            if (multi.Count > 1)
            {
                double d = multi[0].Multi!.Value - multi[1].Multi!.Value;
                // Nota é fracionária: diferença que arredonda para zero
                // não ganha seta ("▲ 0" sugeria melhora onde a exibição
                // diz zero; mesma régua do FiniteText.SignedDelta).
                delta = Math.Round(d, 0, MidpointRounding.AwayFromZero) == 0
                    ? "= 0"
                    : d > 0 ? $"▲ {d.ToString("N0", culture)}"
                            : $"▼ {(-d).ToString("N0", culture)}";
            }
            else delta = "";
        }
        else
        {
            score = "—";
            delta = "";
            subtitle = "rode o RESET BENCH para ter uma nota";
        }

        string Last(string test) =>
            records.FirstOrDefault(r => r.Test == test) is { } found
                ? BenchEventPresentation.SplitSummary(found.Summary).Value
                : "—";
        double? single = runs.FirstOrDefault(r => FiniteText.IsScore(r.Single))?.Single;
        var rows = new[]
        {
            new KeyValuePair<string, string>(
                "Render — 1 núcleo",
                FiniteText.IsScore(single) ? $"{FiniteText.Score(single, "N0", culture)} pts" : "—"),
            new KeyValuePair<string, string>(
                "Render — vários núcleos",
                multi.Count > 0 ? $"{FiniteText.Score(multi[0].Multi, "N0", culture)} pts" : "—"),
            new KeyValuePair<string, string>("Estimativa em jogo", Last("sim")),
        };
        return new Scores(score, subtitle, delta, rows);
    }

    /// <summary>
    /// Lista de verificação de saúde a partir do que foi coletado. Item sem
    /// coleta (null) fica de fora, como antes.
    /// </summary>
    internal static List<DashCheck> BuildHealth(
        SensorMonitor.CpuSensorProblem? sensorProblem, string? sensorExplanation,
        HardwareErrors errors, bool? gameModeOn, bool? gameDvrOn, int? stuckComPorts)
    {
        static DashCheck Item(bool ok, string title, string okText, string badText) =>
            new(title, ok ? okText : badText, ok);

        var list = new List<DashCheck>();
        if (sensorProblem is { } problem)
            list.Add(Item(problem == SensorMonitor.CpuSensorProblem.None, "Sensores da CPU",
                          "Temperatura e consumo disponíveis.",
                          FirstSentence(sensorExplanation)));
        // F03: quando a leitura do registro falha, o título não pode
        // afirmar "sem erros" — ele nomeia o assunto e o detalhe
        // explica que não foi possível ler. Para a régua do veredito:
        // erro registrado de verdade é problema confirmado; registro
        // ilegível é leitura que faltou (Unreadable), não problema.
        bool errorsOk = errors.Error == null && errors.Total == 0;
        list.Add(new DashCheck(
            errors.Error == null ? "Sem erros de hardware" : "Erros de hardware (7 dias)",
            errorsOk
                ? "Nenhum WHEA ou reinício do driver de vídeo em 7 dias."
                : errors.Error != null
                    ? "Não foi possível ler o registro do Windows."
                    : $"{HardwareErrors.CountText(errors.Whea, errors.WheaCapped)} WHEA · {HardwareErrors.CountText(errors.GpuResets, errors.GpuCapped)} {PluralText.WordCapped(errors.GpuResets, errors.GpuCapped, "reinício", "reinícios")} do driver em 7 dias.",
            errorsOk,
            errors.Error == null && errors.Total > 0
                ? DashCheckSeverity.Problem
                : DashCheckSeverity.Attention,
            Unreadable: errors.Error != null));
        if (gameModeOn is bool gm)
            list.Add(Item(gm, "Modo de Jogo ligado",
                          "O Windows prioriza o jogo.", "Desligado: ligue em RESET OTIMIZA."));
        if (gameDvrOn is bool dvr)
            list.Add(Item(dvr, "Gravação em segundo plano desligada",
                          "O Game Bar não grava o tempo todo.",
                          "O Game DVR está gravando: custa FPS."));
        if (stuckComPorts is int stuck)
            list.Add(Item(stuck == 0, "Portas COM livres",
                          "Nenhum número COM preso.",
                          $"{PluralText.Count(stuck, "número preso", "números presos")} por dispositivos antigos."));
        return list;
    }

    /// <summary>
    /// Régua do veredito da página inicial (especificação prévia à
    /// Visão geral nova, proposta aprovada em 2026-12-18): a frase
    /// principal sai só do checklist de saúde, nesta ordem —
    /// 1) problema confirmado vence tudo;
    /// 2) item em atenção (sem problema) leva a "merece atenção";
    /// 3) sem problema nem atenção, mas com leitura faltando (item
    ///    ilegível ou checklist mais curto que o esperado), o veredito
    ///    é honesto: "quase tudo bem", nunca "está tudo bem";
    /// 4) tudo OK e completo: "está tudo bem";
    /// 5) nenhum item lido: nada a afirmar.
    /// Motivos: no máximo 3, problemas primeiro; o restante conta em
    /// HiddenReasons para a tela poder dizer "e mais N".
    /// expectedCount &lt;= 0 significa "o checklist presente é o completo".
    /// </summary>
    internal static HomeVerdict BuildVerdict(
        IReadOnlyList<DashCheck>? checks, int expectedCount)
    {
        if (checks == null || checks.Count == 0)
            return new HomeVerdict(HomeVerdictKind.Unknown,
                "Ainda não consegui verificar a saúde do PC.",
                Array.Empty<DashCheck>(), 0);

        var failing = checks.Where(c => !c.Ok).ToList();
        var unreadable = checks.Where(c => c.Unreadable).ToList();
        bool incomplete = unreadable.Count > 0
            || (expectedCount > 0 && checks.Count < expectedCount);

        static HomeVerdict Pick(HomeVerdictKind kind, string headline,
                                List<DashCheck> ordered)
        {
            var shown = ordered.Take(3).ToList();
            return new HomeVerdict(kind, headline, shown,
                                   ordered.Count - shown.Count);
        }

        var problems = failing
            .Where(c => c.Severity == DashCheckSeverity.Problem).ToList();
        if (problems.Count > 0)
        {
            var ordered = problems
                .Concat(failing.Where(c => c.Severity != DashCheckSeverity.Problem))
                .ToList();
            return Pick(HomeVerdictKind.Problem,
                        "Tem um problema que merece cuidado.", ordered);
        }

        var attention = failing.Where(c => !c.Unreadable).ToList();
        if (attention.Count > 0)
        {
            var ordered = attention.Concat(unreadable).ToList();
            return Pick(HomeVerdictKind.Attention,
                incomplete
                    ? "Merece atenção — e nem tudo pôde ser verificado."
                    : "Merece atenção.", ordered);
        }

        if (incomplete)
            return Pick(HomeVerdictKind.Incomplete,
                        "Quase tudo bem — não consegui verificar tudo.",
                        unreadable);

        return new HomeVerdict(HomeVerdictKind.AllOk, "Está tudo bem.",
                               Array.Empty<DashCheck>(), 0);
    }

    /// <summary>
    /// Palavra de estado da pílula do cartão-herói, tirada do
    /// mesmo Kind do veredito: a pílula resume a régua sem
    /// afirmar nada além dela — leitura que faltou é "Sem
    /// leitura" ou "Leitura incompleta", nunca "Tudo certo".
    /// </summary>
    internal static string VerdictPillText(HomeVerdictKind kind) => kind switch
    {
        HomeVerdictKind.AllOk => "Tudo certo",
        HomeVerdictKind.Attention => "Atenção",
        HomeVerdictKind.Problem => "Problema",
        HomeVerdictKind.Incomplete => "Leitura incompleta",
        _ => "Sem leitura",
    };

    /// <summary>
    /// Primeira frase de uma explicação, com ponto final. Ponto entre
    /// dígitos é decimal/versão (42.1 °C, v0.17), não fim de frase.
    /// </summary>
    internal static string FirstSentence(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return "";
        string t = text.Trim();
        for (int i = 0; i < t.Length; i++)
        {
            if (t[i] != '.') continue;
            bool decimalOuVersao = i > 0 && i + 1 < t.Length
                && char.IsDigit(t[i - 1]) && char.IsDigit(t[i + 1]);
            if (!decimalOuVersao) return t[..i].Trim() + ".";
        }
        return t + ".";
    }
}

