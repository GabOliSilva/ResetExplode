using System.Globalization;

namespace ResetExplode;

/// <summary>
/// Lista de benchmarks do relatório exportado, montada dos registros salvos.
/// Os nomes de teste aqui são os do relatório (podem diferir dos do painel).
/// Sem UI: a janela só entrega a lista ao construtor do relatório.
/// </summary>
internal static class ReportBenchPresentation
{
    /// <summary>Nome do teste no relatório; desconhecido usa o próprio nome.</summary>
    internal static string TestName(string? test) => test switch
    {
        "gpu" => "Cena de jogo (GPU)",
        "sim" => "Simulação de jogo (CPU)",
        "mem" => "Memória e carregamento",
        "disk" => "Disco",
        "oc" => "RESET OC (estabilidade)",
        _ => test ?? "",
    };

    /// <summary>Resumo de um registro de render: notas, sustentado e CPU.</summary>
    internal static string RunSummary(BenchRun run, CultureInfo culture)
    {
        var parts = new List<string>();
        if (run.Multi is double mt) parts.Add($"multi-core {mt.ToString("N0", culture)} pts");
        if (run.Single is double st) parts.Add($"single-core {st.ToString("N0", culture)} pts");
        if (run.Sustained) parts.Add("sustentado");
        string summary = string.Join(" · ", parts);
        if (!string.IsNullOrEmpty(run.Cpu))
            summary += (summary.Length > 0 ? " · " : "") + run.Cpu;
        return summary;
    }

    /// <summary>Todos os benchmarks salvos, do mais recente para o mais antigo.</summary>
    internal static List<ReportBench> Build(
        IReadOnlyList<BenchRecord> records, IReadOnlyList<BenchRun> runs, CultureInfo culture)
    {
        var list = records
            .Select(r => new ReportBench(r.Date, TestName(r.Test), r.Summary ?? ""))
            .ToList();
        foreach (var r in runs)
            list.Add(new ReportBench(r.Date, "Render (CPU)", RunSummary(r, culture)));
        return list.OrderByDescending(b => b.Date).ToList();
    }
}

/// <summary>Textos puros da página de inicialização do Windows.</summary>
internal static class StartupPresentation
{
    /// <summary>Resumo da lista: total, ativados e desativados.</summary>
    internal static string Summary(int total, int enabled) =>
        total == 0
            ? "NENHUM PROGRAMA NA INICIALIZAÇÃO"
            : $"{total} PROGRAMAS · {enabled} ATIVADOS · {total - enabled} DESATIVADOS";

    /// <summary>Rótulo do botão de restaurar removidos, com a contagem.</summary>
    internal static string RestoreLabel(int removed) =>
        removed > 0 ? $"RESTAURAR REMOVIDOS ({removed})" : "RESTAURAR REMOVIDOS";

    /// <summary>Resultado de ativar/desativar um programa.</summary>
    internal static string ToggleResult(string name, bool turnOn) =>
        $"{name}: {(turnOn ? "ativado" : "desativado")}. Vale na próxima inicialização do Windows.";
}
