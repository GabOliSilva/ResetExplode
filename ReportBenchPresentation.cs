using System.Globalization;
using System.Windows.Data;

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
        if (FiniteText.IsScore(run.Multi)) parts.Add($"vários núcleos {FiniteText.Score(run.Multi, "N0", culture)} pts");
        if (FiniteText.IsScore(run.Single)) parts.Add($"um núcleo só {FiniteText.Score(run.Single, "N0", culture)} pts");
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

/// <summary>Tom de cor da pílula de estado de uma entrada da
/// inicialização. Público porque os testes de guarda o usam como
/// parâmetro de teoria (método público de teste não aceita tipo
/// interno) — mesmo motivo do HistoryPillTone.</summary>
public enum StartupStateTone
{
    Ok,
    Neutral,
    Warn,
    Error,
}

/// <summary>Textos puros da página de inicialização do Windows.</summary>
internal static class StartupPresentation
{
    /// <summary>
    /// Tom da pílula de estado da entrada (frente S11, ficha da
    /// Inicialização item 28): nasce SÓ do texto de estado que
    /// StartupEntry.State já produz — nenhuma regra muda. Mapa
    /// fechado dos cinco estados reais: ATIVADO é o único verde;
    /// estado não lido ou ilegível pede atenção; arquivo que não
    /// existe é erro; desativado é o repouso neutro. Texto fora do
    /// mapa (ou ausente) cai em neutro, nunca em cor inventada.
    /// </summary>
    internal static StartupStateTone StateTone(string? state) =>
        state?.Trim() switch
        {
            "ATIVADO" => StartupStateTone.Ok,
            "NÃO LIDO" => StartupStateTone.Warn,
            "ILEGÍVEL" => StartupStateTone.Warn,
            "ARQUIVO NÃO EXISTE" => StartupStateTone.Error,
            _ => StartupStateTone.Neutral,
        };

    /// <summary>Nome do tom, como os DataTriggers do template leem.</summary>
    internal static string ToneName(StartupStateTone tone) => tone.ToString();

    /// <summary>Resumo da lista: total, ativados e desativados.</summary>
    internal static string Summary(int total, int enabled) =>
        Summary(total, enabled, 0, null);

    /// <summary>Resumo honesto (C-13): item com estado de ativação não
    /// lido não conta como ativado nem desativado, e fonte que falhou
    /// ao ler é nomeada — lista parcial não parece completa. Com total
    /// zero e falha, não afirma que não há programa nenhum.</summary>
    internal static string Summary(int total, int enabled, int stateUnread,
        IReadOnlyList<string>? failedSources)
    {
        int failed = failedSources?.Count ?? 0;
        if (total == 0)
            return failed > 0
                ? $"NENHUM PROGRAMA LIDO · FALHA AO LER: {string.Join(", ", failedSources!)}"
                : "NENHUM PROGRAMA NA INICIALIZAÇÃO";
        int disabled = Math.Max(0, total - enabled - stateUnread);
        string summary = $"{total} PROGRAMAS · {enabled} ATIVADOS · {disabled} DESATIVADOS";
        if (stateUnread > 0)
            summary += $" · {stateUnread} SEM ESTADO LIDO";
        if (failed > 0)
            summary += $" · FALHA AO LER: {string.Join(", ", failedSources!)}";
        return summary;
    }

    /// <summary>Rótulo do botão de restaurar removidos, com a contagem
    /// (caixa-sentença desde a frente S11 — o par com o botão de mesmo
    /// nome da página Portas muda junto, como as guardas registram).</summary>
    internal static string RestoreLabel(int removed) =>
        removed > 0 ? $"Restaurar removidos ({removed})" : "Restaurar removidos";

    /// <summary>Nome acessível do restaurar removidos, com a contagem que o rótulo mostra.</summary>
    internal static string RestoreAccessibleName(int removed) =>
        removed > 0 ? $"Restaurar removidos da inicialização ({removed})" : "Restaurar removidos da inicialização";

    /// <summary>
    /// Índice que recebe o foco depois de reconstruir a lista: a mesma
    /// entrada (pela chave) quando ela continua lá; senão a posição
    /// antiga limitada à lista nova (quem deslizou para o lugar do
    /// removido); -1 quando não há para onde ir.
    /// </summary>
    internal static int FocusIndex(
        IReadOnlyList<string>? keys, string? key, int fallbackIndex)
    {
        if (keys == null || keys.Count == 0) return -1;
        if (!string.IsNullOrEmpty(key))
            for (int i = 0; i < keys.Count; i++)
                if (string.Equals(keys[i], key, StringComparison.Ordinal))
                    return i;
        return fallbackIndex < 0 ? -1
            : Math.Min(fallbackIndex, keys.Count - 1);
    }

    /// <summary>Chave estável de uma entrada para reencontrar o foco.</summary>
    internal static string EntryKey(string? name, string? source, string? command) =>
        $"{name}\u001f{source}\u001f{command}";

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

    /// <summary>Lote de restauração: só volta o que a confirmação mostra.</summary>
    internal const int RestoreBatchSize = 12;

    /// <summary>
    /// Confirmação de restauração: mostra nome, comando/caminho E escopo
    /// (seu usuário × todos os usuários) de cada item do lote. Item não
    /// exibido nunca é restaurado neste clique — fica para a próxima
    /// restauração, com a própria confirmação.
    /// </summary>
    internal static string RestoreConfirm(IReadOnlyList<StartupBackup> items)
    {
        var batch = items.Take(RestoreBatchSize).ToList();
        string list = string.Join("\n", batch.Select(b =>
            $"  • {b.Name} [{(b.Machine ? "todos os usuários" : "seu usuário")}] — {b.Command ?? b.Original ?? ""}"));
        int restCount = items.Count - batch.Count;
        string rest = restCount > 0
            ? restCount == 1
                ? "\n\nO outro 1 fica para uma próxima restauração."
                : $"\n\nOs outros {restCount} ficam para uma próxima restauração."
            : "";
        return batch.Count == 1
            ? $"Devolver este programa à inicialização do Windows?\n\n{list}{rest}"
            : $"Devolver estes {batch.Count} programas à inicialização do Windows?\n\n{list}{rest}";
    }

    /// <summary>Resultado da restauração.</summary>
    internal static string RestoreResult(IReadOnlyList<string> failed) =>
        failed.Count == 0 ? "Programas restaurados."
                          : $"Não restaurados: {string.Join("; ", failed)}";

    /// <summary>Resumo de ativar/desativar para o Histórico (C-15):
    /// só o nome do programa e a ação — nunca o comando/caminho
    /// completo, que pode conter dados pessoais.</summary>
    internal static string HistoryToggle(string name, bool turnOn) =>
        $"{name} foi {(turnOn ? "ativado" : "desativado")} na inicialização do Windows.";

    /// <summary>Resumo de remoção para o Histórico (C-15): nome e
    /// ação, sem o comando completo do programa.</summary>
    internal static string HistoryRemove(string name) =>
        $"{name} foi removido da inicialização do Windows.";

    /// <summary>Resumo de restauração para o Histórico (C-15): só
    /// contagens, como o resumo de otimização — sem nomes nem
    /// comandos de programas.</summary>
    internal static string HistoryRestore(int restored, int failed) =>
        failed == 0
            ? $"{PluralText.Count(restored, "programa restaurado", "programas restaurados")} na inicialização do Windows."
            : $"{PluralText.Count(restored, "programa restaurado", "programas restaurados")} na inicialização do Windows; " +
              $"{PluralText.Count(failed, "não pôde ser restaurado", "não puderam ser restaurados")}.";
}

/// <summary>
/// Conversor do template da lista de inicialização: liga o texto de
/// estado da entrada ao nome do tom da pílula (frente S11, molde do
/// HistoryPillToneConverter). ConvertBack não existe: a pílula é só
/// leitura.
/// </summary>
public sealed class StartupStateToneConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        StartupPresentation.ToneName(StartupPresentation.StateTone(value as string));

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
