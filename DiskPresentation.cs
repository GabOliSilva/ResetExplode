using System.Globalization;

namespace ResetExplode;

/// <summary>
/// Apresentação pura de saúde/benchmark de disco e da exportação de
/// relatório. Sem UI: a janela coleta e atribui os textos retornados.
/// </summary>
internal static class DiskPresentation
{
    /// <summary>Status da leitura de saúde dos discos.</summary>
    internal static string HealthStatus(int count, int bad, DateTime when, CultureInfo culture)
    {
        if (count <= 0) return "Nenhum disco encontrado.";
        int problems = Math.Clamp(bad, 0, count);
        string time = when.ToString("HH:mm:ss", culture);
        return problems == 0
            ? $"{PluralText.Count(count, "disco", "discos")} · nenhum problema encontrado · lido às {time}"
            : $"{PluralText.Count(count, "disco", "discos")} · {PluralText.Count(problems, "precisa", "precisam")} de atenção · lido às {time}";
    }

    /// <summary>
    /// Unidade pré-selecionada do benchmark: mantém a escolha anterior se
    /// ainda existir, senão a unidade C, senão a primeira. Null sem unidades.
    /// </summary>
    internal static string? PickDrive(string? keep, IEnumerable<string>? roots)
    {
        var list = roots?.Where(r => !string.IsNullOrEmpty(r)).ToList() ?? new List<string>();
        if (list.Count == 0) return null;
        if (!string.IsNullOrEmpty(keep) && list.Contains(keep)) return keep;
        return list.FirstOrDefault(r => (r.StartsWith('C') || r.StartsWith('c'))) ?? list[0];
    }

    /// <summary>Linhas do resultado do benchmark de disco (rótulo, valor, dica).</summary>
    internal static List<(string Label, string Value, string Hint)> BenchRows(
        DiskBenchResult r, CultureInfo culture) => new()
    {
        ("Leitura sequencial", $"{FiniteText.Num(r.SeqReadMBs, "N0", culture)} MB/s",
            "Blocos de 1 MB. Mede copiar arquivos grandes e carregar jogos."),
        ("Escrita sequencial", $"{FiniteText.Num(r.SeqWriteMBs, "N0", culture)} MB/s",
            "Blocos de 1 MB, direto no disco. SSDs com cache SLC caem depois de gravar dezenas de GB."),
        ("Leitura 4 KB aleatória (1 por vez)", $"{FiniteText.Num(r.ReadIopsQ1, "N0", culture)} IOPS",
            $"Latência média de {FiniteText.Num(r.ReadLatencyUs, "0.0", culture)} µs. É o que define a sensação de rapidez do sistema e dos programas."),
        ("Escrita 4 KB aleatória (1 por vez)", $"{FiniteText.Num(r.WriteIopsQ1, "N0", culture)} IOPS",
            $"Latência média de {FiniteText.Num(r.WriteLatencyUs, "0.0", culture)} µs."),
        ("Leitura 4 KB aleatória (8 em paralelo)", $"{FiniteText.Num(r.ReadIopsQ8, "N0", culture)} IOPS",
            "Várias leituras ao mesmo tempo, como ao abrir muitos programas."),
    };

    /// <summary>Status de conclusão do benchmark de disco.</summary>
    internal static string BenchCompleted(DiskBenchResult r) =>
        r.CleanupConfirmed
            ? $"Concluído em {r.Drive} · arquivo de teste ({r.FileMb} MB) apagado"
            : $"Concluído em {r.Drive} · não consegui apagar o arquivo " +
              $"de teste ({r.FileMb} MB) na raiz da unidade";

    /// <summary>Resumo do benchmark de disco para o histórico.</summary>
    internal static string BenchSummary(DiskBenchResult r, CultureInfo culture) =>
        $"{r.Drive} · {FiniteText.Num(r.SeqReadMBs, "N0", culture)}/{FiniteText.Num(r.SeqWriteMBs, "N0", culture)} MB/s · " +
        $"4K {FiniteText.Num(r.ReadIopsQ1 / 1000, "0.#", culture)}k IOPS";

    /// <summary>
    /// Chave histórica do benchmark de disco por unidade: comparar C: com
    /// D: como se fossem o mesmo disco gerava alerta de regressão falso.
    /// Só a letra entra; rótulo do volume e caminho ficam fora.
    /// </summary>
    internal static string BenchHistoryKey(DiskBenchResult r)
    {
        string drive = (r.Drive ?? "").Trim();
        return drive.Length >= 2 && char.IsLetter(drive[0]) && drive[1] == ':'
            ? "disk:" + char.ToLowerInvariant(drive[0])
            : "disk";
    }

    /// <summary>
    /// Métricas numéricas do benchmark para o histórico, prefixadas pela
    /// unidade. Valor não finito ou negativo é omitido, nunca gravado.
    /// </summary>
    internal static IReadOnlyDictionary<string, double> BenchMetrics(DiskBenchResult r)
    {
        string prefix = "disco:" + BenchHistoryKey(r)["disk".Length..].TrimStart(':');
        if (prefix == "disco:") prefix = "disco";
        var metrics = new Dictionary<string, double>(StringComparer.Ordinal);
        void Add(string name, double value)
        {
            if (double.IsFinite(value) && value >= 0)
                metrics[$"{prefix}:{name}"] = value;
        }
        Add("seqLeituraMBs", r.SeqReadMBs);
        Add("seqEscritaMBs", r.SeqWriteMBs);
        Add("leitura4kQ1Iops", r.ReadIopsQ1);
        Add("escrita4kQ1Iops", r.WriteIopsQ1);
        Add("leitura4kQ8Iops", r.ReadIopsQ8);
        Add("latenciaLeituraUs", r.ReadLatencyUs);
        Add("latenciaEscritaUs", r.WriteLatencyUs);
        Add("arquivoMb", r.FileMb);
        return metrics;
    }

    /// <summary>Mensagem da causa raiz de um nível de AggregateException.</summary>
    internal static string InnerMessage(Exception ex) =>
        UserErrorText.From((ex as AggregateException)?.InnerException ?? ex);

    /// <summary>Nome sugerido do arquivo de relatório exportado.</summary>
    // Nome de arquivo sempre gregoriano/invariante: cultura com outro
    // calendário (ex.: ar-SA) quebraria ordenação e identificação.
    internal static string ReportFileName(DateTime when, CultureInfo culture) =>
        $"RESET-EXPLODE-relatorio-{when.ToString("yyyyMMdd-HHmm", CultureInfo.InvariantCulture)}";

    /// <summary>Formato do relatório pela extensão: "json", "csv" ou "html".</summary>
    internal static string ReportFormat(string? extension) =>
        string.Equals(extension, ".json", StringComparison.OrdinalIgnoreCase) ? "json"
        : string.Equals(extension, ".csv", StringComparison.OrdinalIgnoreCase) ? "csv"
        : "html";

    /// <summary>Detalhe do histórico ao exportar: formato em maiúsculas.</summary>
    internal static string ReportHistoryDetail(string? extension) =>
        "Formato " + (extension ?? "").TrimStart('.').ToUpperInvariant() +
        " gerado sem nome da máquina.";

    /// <summary>Discos que pedem atenção (aviso ou crítico).</summary>
    internal static int BadCount(IEnumerable<DiskVerdict> verdicts) =>
        verdicts.Count(v => v is DiskVerdict.Warning or DiskVerdict.Critical);

    /// <summary>Pedido do benchmark de disco a partir das tags dos painéis.</summary>
    internal sealed record BenchRequest(string Root, long FileMb, string? Error);

    /// <summary>
    /// Unidade escolhida e tamanho do arquivo de teste. Sem unidade, erro
    /// para exibir; tamanho ausente ou malformado cai no padrão de
    /// 1024 MB (antes uma tag malformada derrubava o clique).
    /// </summary>
    internal static BenchRequest RequestBench(string? rootTag, string? sizeTag)
    {
        string root = rootTag ?? "";
        if (root.Length == 0) return new BenchRequest(root, 1024, "Escolha uma unidade.");
        long fileMb = long.TryParse(sizeTag, NumberStyles.Integer, CultureInfo.InvariantCulture, out long parsed) ? parsed : 1024;
        return new BenchRequest(root, fileMb, null);
    }
}
