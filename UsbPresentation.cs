namespace ResetExplode;

/// <summary>
/// Apresentação pura da limpeza USB/COM: conectados, registros antigos,
/// banco de números COM e confirmações/resultados. Sem UI.
/// </summary>
internal static class UsbPresentation
{
    /// <summary>Dispositivo relevante: tem porta COM ou fabricante serial conhecido.</summary>
    internal static bool IsRelevant(string? port, string? maker) =>
        port != null || maker != null;

    /// <summary>Lista de placas/portas conectadas.</summary>
    internal static string ConnectedText(IEnumerable<(string? Port, string Name)>? connected)
    {
        var list = connected?.ToList() ?? new List<(string?, string)>();
        return list.Count == 0
            ? "Nenhuma placa ou porta serial conectada."
            : string.Join("\n", list.Select(d => $"{d.Port ?? "—"} · {d.Name}"));
    }

    /// <summary>Resumo dos registros antigos (fantasmas).</summary>
    internal static string SummaryText(int shown, int ghosts) => shown == 0
        ? "Nenhum registro antigo encontrado."
        : $"{PluralText.Count(shown, "registro antigo", "registros antigos")} na lista ({PluralText.Count(ghosts, "dispositivo ausente", "dispositivos ausentes")} no total).";

    /// <summary>Lista de números COM ("COM3, COM4") ou "nenhum".</summary>
    internal static string ComList(IEnumerable<int>? numbers)
    {
        var list = numbers?.ToList() ?? new List<int>();
        return list.Count > 0 ? string.Join(", ", list.Select(n => $"COM{n}")) : "nenhum";
    }

    /// <summary>Texto do banco de números COM reservados/em uso.</summary>
    internal static string ComDbText(IReadOnlyList<int> reserved, IReadOnlyList<int> inUse) =>
        $"{PluralText.Count(reserved.Count, "reservado", "reservados")}: {ComList(reserved)}\nEm uso agora: {ComList(inUse)}";

    /// <summary>
    /// Confirmação de remoção de registros antigos: até 12 nomes e
    /// "… e mais N" para o restante.
    /// </summary>
    internal static string RemoveConfirm(
        IReadOnlyList<(string Name, string? Port, string Class)> selected)
    {
        string names = string.Join("\n", selected.Take(12).Select(d =>
                           $"  • {d.Name}{(d.Port != null ? "" : $" ({d.Class})")}"))
                       + (selected.Count > 12 ? $"\n  … e mais {selected.Count - 12}" : "");
        return $"Remover {PluralText.Count(selected.Count, "registro", "registros")} de dispositivos que não estão conectados?\n\n{names}\n\n" +
               "Se plugar algum deles de novo, o Windows reinstala automaticamente.";
    }

    /// <summary>Resultado da remoção (até 5 falhas listadas).</summary>
    internal static string RemoveResult(int removed, IReadOnlyList<string> failed) =>
        $"{PluralText.Count(removed, "registro removido", "registros removidos")}." +
        (failed.Count > 0 ? $" Não removidos: {string.Join("; ", failed.Take(5))}" : "") +
        " Para liberar os números COM que eles prendiam, use \"Liberar números COM presos\".";

    /// <summary>Números COM presos: reservados que não estão em uso (sem repetir).</summary>
    internal static List<int> FreedNumbers(IEnumerable<int> reserved, IEnumerable<int> inUse) =>
        reserved.Except(inUse).ToList();

    /// <summary>Confirmação de liberação dos números COM presos.</summary>
    internal static string FreeComConfirm(IReadOnlyList<int> freed, IReadOnlyList<int> inUse) =>
        $"Liberar {PluralText.Count(freed.Count, "número COM preso", "números COM presos")} por dispositivos que não estão conectados?\n\n" +
        $"Liberados: {ComList(freed)}\n" +
        $"Mantidos (em uso): {ComList(inUse)}\n\n" +
        "A próxima placa plugada vai receber um número baixo (COM3, COM4…). " +
        "O valor atual fica guardado para \"Desfazer liberação\".";

    /// <summary>Resultado da liberação dos números COM.</summary>
    internal static string FreedText(IReadOnlyList<int> freed) =>
        $"Liberados: {ComList(freed)}. Plugue a placa de novo para ela pegar um número baixo.";
}
