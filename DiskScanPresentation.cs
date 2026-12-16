using System.Globalization;

namespace ResetExplode;

/// <summary>
/// Apresentação do resultado da verificação de superfície: selo, veredito e
/// linhas da tabela, sem interface.
/// </summary>
internal static class DiskScanPresentation
{
    /// <summary>Selo do resultado: defeito vence atenção; mais de 5 leituras lentas pede atenção.</summary>
    internal static string Badge(long badSectors, int slowReads) =>
        badSectors > 0 ? "COM DEFEITO" : slowReads > 5 ? "ATENÇÃO" : "OK";

    internal static string Verdict(long badSectors, int slowReads) =>
        badSectors > 0
            ? "DEFEITO: há setores que não puderam ser lidos. Faça backup agora e considere trocar o disco."
            : slowReads > 5 ? "Atenção: várias leituras muito lentas. Confira a saúde (SMART) do disco."
            : "Nenhum setor ruim encontrado.";

    /// <summary>Primeiros locais defeituosos em MB, para a pessoa saber onde está o problema.</summary>
    internal static string BadLocations(
        IReadOnlyList<(long Offset, long Length)> ranges, CultureInfo? culture = null)
    {
        CultureInfo c = culture ?? CultureInfo.CurrentCulture;
        return ranges.Count > 0
            ? "Primeiros locais: " + string.Join(", ", ranges.Take(5)
                .Select(b => $"{FiniteText.Num(b.Offset / 1048576.0, "N0", c)} MB"))
            : "Cada falha de leitura é um setor com problema.";
    }

    internal static List<(string Label, string Value, string Hint)> Rows(
        SurfaceScanResult r, bool full, CultureInfo? culture = null)
    {
        CultureInfo c = culture ?? CultureInfo.CurrentCulture;
        return new()
        {
            ("Resultado", Badge(r.BadSectors, r.SlowReads), Verdict(r.BadSectors, r.SlowReads)),
            ("Setores ilegíveis (4 KB)", Math.Max(0, r.BadSectors).ToString("N0", c), BadLocations(r.BadRanges, c)),
            ("Leituras lentas", Math.Max(0, r.SlowReads).ToString("N0", c), "Blocos de 4 MB que demoraram mais de 0,7 s. Poucos são normais em HD."),
            ("Lido", $"{FiniteText.Num(r.ScannedBytes / 1073741824.0, "0.0", c)} GB", full ? "Volume inteiro." : "Amostra de cerca de 10% do volume (modo rápido)."),
            ("Velocidade média", $"{FiniteText.Num(r.AvgMBs, "N0", c)} MB/s", "Quedas fortes no meio da varredura indicam região com problema."),
        };
    }

    /// <summary>Opções da varredura a partir das tags: raiz vazia é erro; só "full" é completo.</summary>
    internal static (string? Root, bool Full, string? Error) Options(string? rootTag, string? modeTag) =>
        string.IsNullOrEmpty(rootTag)
            ? (null, false, "Escolha uma unidade.")
            : (rootTag, modeTag == "full", null);

    /// <summary>Status final da varredura com o veredito.</summary>
    internal static string FinalStatus(bool cancelled, string drive, string verdict) =>
        (cancelled ? "Cancelado" : "Concluído") + $" em {drive} · {verdict}";

    /// <summary>Status de falha com a mensagem da causa raiz.</summary>
    internal static string FailureStatus(Exception ex) =>
        $"Falhou: {UserErrorText.From((ex as AggregateException)?.InnerException ?? ex)}";
}
