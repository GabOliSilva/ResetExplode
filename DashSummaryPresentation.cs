using System.Globalization;

namespace ResetExplode;

/// <summary>Item da lista de verificação de saúde do PC no painel.</summary>
public sealed record DashCheck(string Title, string Detail, bool Ok)
{
    /// <summary>Estado em palavra: glifo e cor sozinhos não chegam ao leitor de tela nem a quem não distingue as cores.</summary>
    public string StatusText => Ok ? "OK" : "ATENÇÃO";
}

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
    /// anterior; linhas com um núcleo só e últimos resultados de GPU/simulação.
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
                "Render com um núcleo só",
                FiniteText.IsScore(single) ? $"{FiniteText.Score(single, "N0", culture)} pts" : "—"),
            new KeyValuePair<string, string>("Cena de jogo (GPU)", Last("gpu")),
            new KeyValuePair<string, string>("Simulação de jogo", Last("sim")),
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
        // explica que não foi possível ler.
        list.Add(Item(errors.Error == null && errors.Total == 0,
                      errors.Error == null ? "Sem erros de hardware" : "Erros de hardware (7 dias)",
                      "Nenhum WHEA ou reinício do driver de vídeo em 7 dias.",
                      errors.Error != null
                          ? "Não foi possível ler o registro do Windows."
                          : $"{HardwareErrors.CountText(errors.Whea, errors.WheaCapped)} WHEA · {HardwareErrors.CountText(errors.GpuResets, errors.GpuCapped)} {PluralText.WordCapped(errors.GpuResets, errors.GpuCapped, "reinício", "reinícios")} do driver em 7 dias."));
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

