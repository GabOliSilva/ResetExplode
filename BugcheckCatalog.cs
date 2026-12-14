namespace ResetExplode;

/// <summary>
/// Catálogo curto dos códigos de tela azul (bugcheck) mais comuns,
/// traduzidos para área provável e próximo passo seguro. O código
/// aponta onde o Windows tropeçou — não é a causa afirmada: o mesmo
/// código pode nascer de driver, memória ou hardware. Código fora do
/// catálogo fica em hexadecimal honesto, sem tradução inventada.
/// </summary>
internal sealed record BugcheckInfo(long Code, string Name, string Area, string NextStep);

internal static class BugcheckCatalog
{
    private static readonly BugcheckInfo[] Known =
    {
        new(0x124, "WHEA_UNCORRECTABLE_ERROR", "hardware (CPU, memória, PCIe ou energia)",
            "Volte clocks e tensões ao padrão e confira temperatura, encaixes e conectores de energia antes de trocar peça."),
        new(0x116, "VIDEO_TDR_FAILURE", "driver ou placa de vídeo",
            "Confira temperatura e conector PCIe da GPU; depois reinstale o driver oficial limpo."),
        new(0x117, "VIDEO_TDR_TIMEOUT_DETECTED", "driver ou placa de vídeo",
            "Confira temperatura e conector PCIe da GPU; depois reinstale o driver oficial limpo."),
        new(0x133, "DPC_WATCHDOG_VIOLATION", "driver ou firmware que travou a fila do sistema",
            "Desfaça o último driver/ajuste alterado e observe se repete; guarde o Minidump."),
        new(0x9F, "DRIVER_POWER_STATE_FAILURE", "energia/suspensão com driver que não respondeu",
            "Anote se acontece ao suspender/acordar e desfaça o último driver alterado; teste sem Inicialização Rápida por um tempo."),
        new(0x1A, "MEMORY_MANAGEMENT", "memória RAM ou driver que corrompe memória",
            "Volte a memória ao padrão (sem XMP/EXPO) e teste os módulos; guarde o Minidump."),
        new(0x50, "PAGE_FAULT_IN_NONPAGED_AREA", "memória, driver ou disco",
            "Volte clocks/memória ao padrão, confira a saúde do disco e desfaça o último driver alterado."),
        new(0xD1, "DRIVER_IRQL_NOT_LESS_OR_EQUAL", "driver",
            "Desfaça o último driver alterado e guarde o Minidump para identificar o módulo."),
        new(0x3B, "SYSTEM_SERVICE_EXCEPTION", "driver ou memória",
            "Desfaça o último driver/ajuste alterado e guarde o Minidump."),
        new(0xEF, "CRITICAL_PROCESS_DIED", "processo essencial do Windows (disco, memória ou corrupção)",
            "Confira a saúde do disco e faça backup; guarde o Minidump antes de reparar o Windows."),
        new(0x7E, "SYSTEM_THREAD_EXCEPTION_NOT_HANDLED", "driver ou hardware",
            "Desfaça o último driver alterado e guarde o Minidump."),
        new(0x101, "CLOCK_WATCHDOG_TIMEOUT", "CPU que não respondeu (clock/tensão/temperatura)",
            "Volte clocks e tensões ao padrão e confira temperatura da CPU sob carga."),
    };

    /// <summary>Info do código, ou null se 0/ausente/fora do catálogo.</summary>
    internal static BugcheckInfo? Find(long? code)
    {
        if (code is not { } value || value == 0) return null;
        foreach (BugcheckInfo info in Known)
            if (info.Code == value) return info;
        return null;
    }

    /// <summary>Hexadecimal curto e estável (0x124), cultura invariante.</summary>
    internal static string Format(long code) =>
        "0x" + code.ToString("X", System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>
    /// Agrupa os códigos presentes (só Kernel-Power 41 com código; WER
    /// 1001 sem código não inventa) do mais frequente ao menos, com
    /// desempate pelo código menor para saída determinística.
    /// </summary>
    internal static List<(long Code, int Count)> Group(IEnumerable<long?> codes) =>
        codes
            .Where(c => c is { } v && v != 0)
            .Select(c => c!.Value)
            .GroupBy(c => c)
            .Select(g => (Code: g.Key, Count: g.Count()))
            .OrderByDescending(g => g.Count)
            .ThenBy(g => g.Code)
            .ToList();

    /// <summary>
    /// Frase de evidência dos códigos: dominante traduzido quando
    /// conhecido, demais listados em hex; vazio quando nenhum código
    /// foi lido (só WER). Nunca afirma causa.
    /// </summary>
    internal static string Describe(IEnumerable<long?> codes)
    {
        var groups = Group(codes);
        if (groups.Count == 0) return "";
        (long code, int count) = groups[0];
        BugcheckInfo? info = Find(code);
        string main = info != null
            ? $"código dominante {Format(code)} ({info.Name}, {count}x), área provável: {info.Area}"
            : $"código dominante {Format(code)} ({count}x), fora do catálogo conhecido";
        string rest = groups.Count > 1
            ? "; outros códigos: " + string.Join(", ",
                groups.Skip(1).Select(g => $"{Format(g.Code)} ({g.Count}x)"))
            : "";
        return main + rest + ". O código aponta onde tropeçou, não prova a causa.";
    }

    /// <summary>Próximo passo do código dominante conhecido, se houver.</summary>
    internal static string? DominantNextStep(IEnumerable<long?> codes)
    {
        var groups = Group(codes);
        return groups.Count == 0 ? null : Find(groups[0].Code)?.NextStep;
    }
}
