using System.Globalization;

namespace ResetExplode;

/// <summary>Item de medidor horizontal: rótulo, valor e barra (fração 0..1).</summary>
public sealed record MeterItem(string Label, string Value, double Fraction);

/// <summary>
/// Apresentação pura do histórico de benchmarks: barras comparadas ao melhor
/// resultado comparável e corte dos registros salvos. Sem UI: a janela só
/// atribui as listas aos controles.
/// </summary>
internal static class BenchHistoryPresentation
{
    /// <summary>Registros mantidos por teste no histórico salvo.</summary>
    internal const int KeepPerTest = 10;

    /// <summary>
    /// Fração da barra: valor sobre o melhor. Melhor ausente, zero, negativo
    /// ou não finito (registro corrompido) rende barra vazia, nunca NaN.
    /// </summary>
    internal static double Fraction(double? value, double? best) =>
        value is double v && best is double b && double.IsFinite(v) && double.IsFinite(b) && b > 0
            ? Math.Clamp(v / b, 0, 1)
            : 0;

    /// <summary>Histórico do benchmark de CPU: multi/single contra o melhor de cada um.</summary>
    internal static List<MeterItem> CpuRuns(IReadOnlyList<BenchRun> runs, CultureInfo culture)
    {
        double? bestMt = runs.Max(r => r.Multi), bestSt = runs.Max(r => r.Single);
        return runs.Select(r =>
        {
            string label = r.Date.ToString("dd/MM HH:mm", culture) + (r.Sustained ? " · 10 min" : "");
            string value = $"{(r.Multi is double m ? m.ToString("N0", culture) : "—")} / " +
                           $"{(r.Single is double s ? s.ToString("N0", culture) : "—")}";
            double frac = r.Multi != null ? Fraction(r.Multi, bestMt) : Fraction(r.Single, bestSt);
            return new MeterItem(label, value, frac);
        }).ToList();
    }

    /// <summary>Histórico de um teste: cada barra contra o melhor do mesmo teste.</summary>
    internal static List<MeterItem> ForTest(IReadOnlyList<BenchRecord> records, string test, CultureInfo culture)
    {
        var list = records.Where(r => r.Test == test).ToList();
        double? best = list.Count > 0 ? list.Max(r => r.Score) : null;
        return list.Select(r => new MeterItem(
            r.Date.ToString("dd/MM HH:mm", culture), r.Summary, Fraction(r.Score, best))).ToList();
    }

    /// <summary>
    /// Histórico de ray tracing: cada barra compara com o melhor do MESMO
    /// preset e resolução (chave "rt:preset:altura") — só isso é comparável.
    /// </summary>
    internal static List<MeterItem> RtHistory(IReadOnlyList<BenchRecord> records, CultureInfo culture)
    {
        var list = records.Where(r => r.Test != null && r.Test.StartsWith("rt:", StringComparison.Ordinal))
                          .OrderByDescending(r => r.Date).ToList();
        var best = list.GroupBy(r => r.Test).ToDictionary(g => g.Key, g => g.Max(r => r.Score));
        return list.Select(r => new MeterItem(
            r.Date.ToString("dd/MM HH:mm", culture), r.Summary, Fraction(r.Score, best[r.Test]))).ToList();
    }

    /// <summary>Nome exibido do preset de ray tracing; desconhecido cai em "Alta" (padrão atual).</summary>
    internal static string RtPresetName(string? preset) => preset switch
    {
        "normal" => "Normal",
        "extrema" => "Extrema",
        _ => "Alta",
    };

    /// <summary>
    /// Mantém os <see cref="KeepPerTest"/> registros mais recentes de cada
    /// teste (a lista chega do mais novo para o mais antigo) e reordena o
    /// conjunto por data, do mais novo para o mais antigo.
    /// </summary>
    internal static List<BenchRecord> Trim(IReadOnlyList<BenchRecord> records) =>
        records.GroupBy(r => r.Test).SelectMany(g => g.Take(KeepPerTest))
               .OrderByDescending(r => r.Date).ToList();
}
