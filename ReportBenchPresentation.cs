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
        if (FiniteText.IsScore(run.Multi)) parts.Add($"multi-core {FiniteText.Score(run.Multi, "N0", culture)} pts");
        if (FiniteText.IsScore(run.Single)) parts.Add($"single-core {FiniteText.Score(run.Single, "N0", culture)} pts");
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

    /// <summary>Nome acessível do restaurar removidos, com a contagem que o rótulo mostra.</summary>
    internal static string RestoreAccessibleName(int removed) =>
        removed > 0 ? $"RESTAURAR REMOVIDOS da inicialização ({removed})" : "RESTAURAR REMOVIDOS da inicialização";

    /// <summary>Resultado de ativar/desativar um programa.</summary>
    internal static string ToggleResult(string name, bool turnOn) =>
        $"{name}: {(turnOn ? "ativado" : "desativado")}. Vale na próxima inicialização do Windows.";

    /// <summary>Item de todos os usuários exige administrador para mexer.</summary>
    internal static bool NeedsAdmin(bool machine) => machine;

    /// <summary>Restaurar exige administrador se algum item for de todos os usuários.</summary>
    internal static bool RestoreNeedsAdmin(IEnumerable<bool> machineFlags) =>
        machineFlags.Any(m => m);

    /// <summary>Confirmação de remoção da inicialização.</summary>
    internal static string RemoveConfirm(string name, string command) =>
        $"Remover \"{name}\" da inicialização do Windows?\n\n{command}\n\n" +
        "O programa continua instalado, só deixa de abrir sozinho. " +
        "Dá para desfazer em \"Restaurar removidos\".\n\n" +
        "Se só quiser testar, prefira desligar o interruptor.";

    /// <summary>Resultado da remoção.</summary>
    internal static string RemoveResult(string name) =>
        $"{name} removido da inicialização.";

    /// <summary>Falha ao remover.</summary>
    internal static string RemoveFailed(string name, string error) =>
        $"{name}: não foi possível remover ({error}).";

    /// <summary>Falha ao ativar/desativar.</summary>
    internal static string ToggleFailed(string name, string error) =>
        $"{name}: falhou ({error}).";

    /// <summary>
    /// Confirmação de restauração: até 12 itens com nome E o comando ou
    /// caminho que volta à inicialização (a pessoa aprova o que vai rodar,
    /// não só um nome), e "… e mais N".
    /// </summary>
    internal static string RestoreConfirm(IReadOnlyList<StartupBackup> items)
    {
        string list = string.Join("\n", items.Take(12).Select(b =>
                          $"  • {b.Name} — {b.Command ?? b.Original ?? ""}"))
                      + (items.Count > 12 ? $"\n  … e mais {items.Count - 12}" : "");
        return $"Devolver {items.Count} programas à inicialização do Windows?\n\n{list}";
    }

    /// <summary>Resultado da restauração.</summary>
    internal static string RestoreResult(IReadOnlyList<string> failed) =>
        failed.Count == 0 ? "Programas restaurados."
                          : $"Não restaurados: {string.Join("; ", failed)}";
}
