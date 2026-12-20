using System.Globalization;

namespace ResetExplode;

/// <summary>Estado em palavra dos cartões de leitura da Visão geral.</summary>
internal enum DashPillState
{
    /// <summary>Sem estado a afirmar: a pílula some.</summary>
    None,
    /// <summary>Leitura presente e abaixo do limiar de atenção da casa.</summary>
    Ok,
    /// <summary>Leitura no limiar de atenção da casa ou acima dele.</summary>
    Attention,
}

/// <summary>
/// Regras puras do painel (Visão geral) e da coleta do overlay: buffers
/// limitados, formatação, textos de RAM/disco/anéis, seleção inicial do
/// overlay, seleção de sensor da GPU e fallbacks de clock/VRAM. Sem UI.
/// </summary>
internal static class DashOverlayRules
{
    /// <summary>Adiciona mantendo no máximo <paramref name="max"/> itens (remove o mais antigo).</summary>
    internal static void AddBounded<T>(List<T> list, T item, int max)
    {
        list.Add(item);
        while (list.Count > max) list.RemoveAt(0);
    }

    /// <summary>Insere no topo mantendo no máximo <paramref name="max"/> itens.</summary>
    internal static void InsertBounded<T>(List<T> list, T item, int max)
    {
        list.Insert(0, item);
        while (list.Count > max) list.RemoveAt(list.Count - 1);
    }

    /// <summary>Valor formatado com unidade (— sem leitura).</summary>
    internal static string FormatValue(float? value, string format, string unit, CultureInfo culture) =>
        value is float v && float.IsFinite(v) ? v.ToString(format, culture) + unit : "—";

    /// <summary>
    /// Pílula da temperatura da GPU: o limiar de atenção é o da
    /// casa (ThermalAlertTracker.GpuThreshold, o mesmo do alerta
    /// térmico sustentado); sem leitura, estado nenhum é afirmado.
    /// </summary>
    internal static DashPillState GpuTempPill(float? temp) =>
        temp is not float t || !float.IsFinite(t) ? DashPillState.None
        : t >= ThermalAlertTracker.GpuThreshold ? DashPillState.Attention
        : DashPillState.Ok;

    /// <summary>
    /// Pílula do disco principal: atenção só no critério da casa
    /// de disco quase cheio (ResourceAlertTracker: até 5% livres
    /// ou até 2 GB livres); fora dele, estado nenhum é afirmado.
    /// </summary>
    internal static DashPillState DiskSpacePill(double freeFraction, long freeBytes) =>
        double.IsFinite(freeFraction)
        && (freeFraction <= ResourceAlertTracker.DiskCriticalFreeFraction
            || freeBytes <= ResourceAlertTracker.DiskCriticalFreeBytes)
            ? DashPillState.Attention : DashPillState.None;

    /// <summary>Modelo da RAM na tabela de componentes.</summary>
    internal static string RamModel(long totalBytes, CultureInfo culture) =>
        totalBytes > 0
            ? $"{(totalBytes / 1073741824.0).ToString("0", culture)} GB instalados"
            : "—";

    /// <summary>Carga da RAM em % (— sem total).</summary>
    internal static string RamLoadText(long usedBytes, long totalBytes, CultureInfo culture) =>
        totalBytes > 0 && usedBytes >= 0
            ? Math.Clamp((double)usedBytes / totalBytes, 0, 1).ToString("P0", culture) : "—";

    /// <summary>RAM em uso em GB com uma casa.</summary>
    internal static string RamUsedText(long usedBytes, CultureInfo culture) =>
        usedBytes >= 0
            ? $"{(usedBytes / 1073741824.0).ToString("0.0", culture)} GB" : "—";

    /// <summary>Modelo do disco: nome físico ou tipo.</summary>
    internal static string DiskModel(string? disk, string kind) =>
        !string.IsNullOrEmpty(disk) ? disk : kind;

    /// <summary>Texto de memória em destaque nos anéis.</summary>
    internal static (string Hero, string Sub) MemHero(
        long totalBytes, long availableBytes, CultureInfo culture) =>
        totalBytes > 0
            ? (RamUsedText(totalBytes - Math.Clamp(availableBytes, 0, totalBytes), culture),
               $"de RAM em uso · {(totalBytes / 1073741824.0).ToString("0", culture)} GB instalados")
            : ("—", "");

    /// <summary>Raio do anel concêntrico pela posição.</summary>
    internal static double RingRadius(int index) => 86 - index * 22;

    /// <summary>Percentual formatado dos anéis/legenda.</summary>
    internal static string PercentText(double fraction, CultureInfo culture) =>
        double.IsFinite(fraction) ? Math.Clamp(fraction, 0, 1).ToString("P0", culture) : "—";

    /// <summary>Saúde do PC deve atualizar? Completo ou depois de 60 s.</summary>
    internal static bool HealthDue(bool full, DateTime lastAt, DateTime now) =>
        full || (now - lastAt).TotalSeconds > 60;

    /// <summary>Intervalo do gráfico em segundos (padrão 300).</summary>
    internal static int RangeSeconds(string? tag) =>
        int.TryParse(tag, NumberStyles.Integer, CultureInfo.InvariantCulture, out int range) && range > 0 ? range : 300;

    /// <summary>
    /// Seleção inicial do overlay: lista salva vira conjunto (cópia); nula
    /// usa os padrões; lista vazia significa nada marcado.
    /// </summary>
    internal static HashSet<string> InitialSelection(
        IReadOnlyList<string>? saved, Func<HashSet<string>> defaults) =>
        saved != null ? saved.ToHashSet() : defaults();

    /// <summary>
    /// Sensor da GPU principal: hardware, tipo, nome exato ou prefixo e
    /// valor presente. Retorna o valor da primeira linha que casa.
    /// </summary>
    internal static float? PickGpuSensor(
        IEnumerable<(string Hardware, string Type, string Name, float? Value)> rows,
        string gpuName, string type, string name, bool startsWith = false)
    {
        foreach (var r in rows)
        {
            if (r.Hardware != gpuName || r.Type != type ||
                r.Value is not float value || !float.IsFinite(value)) continue;
            if (startsWith ? r.Name.StartsWith(name, StringComparison.Ordinal) : r.Name == name) return r.Value;
        }
        return null;
    }

    /// <summary>
    /// Igual a PickGpuSensor, mas só aceita linha fresca: sensor que
    /// parou de atualizar (hardware travado/removido) não pode mostrar
    /// valor congelado para sempre no overlay/histórico — a régua é a
    /// mesma do gargalo (BottleneckAnalyzer.Sample filtra por IsFresh).
    /// </summary>
    internal static float? PickFreshGpuSensor(
        IEnumerable<(string Hardware, string Type, string Name, float? Value, bool Fresh)> rows,
        string gpuName, string type, string name, bool startsWith = false)
    {
        foreach (var r in rows)
        {
            if (!r.Fresh || r.Hardware != gpuName || r.Type != type ||
                r.Value is not float value || !float.IsFinite(value)) continue;
            if (startsWith ? r.Name.StartsWith(name, StringComparison.Ordinal) : r.Name == name) return r.Value;
        }
        return null;
    }

    /// <summary>Clock da GPU: NVML plausível primeiro; senão LHM positivo truncado.</summary>
    internal static uint? ClockFallback(uint? nvmlClock, float? lhmClock) =>
        nvmlClock is uint n && GpuInfo.ClockPlausivel(n) ? n
        : lhmClock is float v && float.IsFinite(v) && v > 0 && v <= 100_000
            ? (uint)v : null;

    /// <summary>VRAM pela NVML (bytes → GB): total plausível; uso acima
    /// do total (compartilhada) é contido no total, nunca inventado.</summary>
    internal static (double Used, double Total)? VramFromNvml(ulong usedBytes, ulong totalBytes) =>
        GpuInfo.VramTotalPlausivel(totalBytes)
            ? (Math.Min(usedBytes, totalBytes) / 1073741824.0, totalBytes / 1073741824.0) : null;

    /// <summary>VRAM pelo LHM (MB → GB): total plausível (até 1 TiB);
    /// uso acima do total é contido no total.</summary>
    internal static (double Used, double Total)? VramFromLhm(float? usedMb, float? totalMb) =>
        usedMb is float u && float.IsFinite(u) && u >= 0 &&
        totalMb is float t && float.IsFinite(t) && t > 0 && t <= 1_048_576
            ? (Math.Min(u, t) / 1024.0, t / 1024.0) : null;

    /// <summary>Fração de VRAM em uso a partir de usada/total (mesma
    /// seleção NVML→LHM do overlay): null sem leitura válida.</summary>
    internal static double? VramFraction((double Used, double Total)? vram) =>
        vram is { } v && double.IsFinite(v.Used) && double.IsFinite(v.Total)
        && v.Used >= 0 && v.Total > 0
            ? Math.Clamp(v.Used / v.Total, 0, 1) : null;

    /// <summary>RAM em uso em GB para o overlay (null sem total).</summary>
    internal static double? RamUsedGb(long totalBytes, long availableBytes) =>
        totalBytes > 0 && availableBytes >= 0 && availableBytes <= totalBytes
            ? (totalBytes - availableBytes) / 1073741824.0 : null;
}

