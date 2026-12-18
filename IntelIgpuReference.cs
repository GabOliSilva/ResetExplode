using System.Text.RegularExpressions;

namespace ResetExplode;

/// <summary>
/// Modelo de referência da GPU integrada Intel (item I-11 da
/// auditoria de hardware de 2026-12-18). O banco de especificações
/// (GpuSpecDb) só tinha as Arc dedicadas: a integrada das máquinas
/// antigas — justamente as do público do modo simples — ficava sem
/// modelo quando o driver expõe só o nome genérico
/// "Intel(R) HD Graphics", caso real do i5-2500 do amigo de Gabriel.
///
/// Régua de rigor, a mesma do restante da ficha: este módulo NÃO
/// devolve especificação numérica (die, transistores, TDP são do
/// pacote do processador, não da GPU — preenchê-los seria inventar).
/// Devolve só o RÓTULO do modelo, sempre com "(referência)", e só
/// com prova: ID PCI de geração que identifica o modelo, ou o
/// modelo exato do processador Sandy/Ivy Bridge cruzado numa lista
/// fechada. Nome genérico sem prova continua sem modelo.
/// </summary>
internal static class IntelIgpuReference
{
    /// <summary>IDs PCI (Device ID, VEN 8086) cuja geração identifica
    /// o modelo da integrada sem ambiguidade entre variantes.</summary>
    private static readonly Dictionary<string, string> ByPciId = new(StringComparer.OrdinalIgnoreCase)
    {
        // Ivy Bridge
        ["0162"] = "HD Graphics 4000",
        // Haswell
        ["0412"] = "HD Graphics 4600",
        ["0416"] = "HD Graphics 4400",
        ["0A16"] = "HD Graphics 4400",
        ["0A26"] = "HD Graphics 5000",
        ["0D22"] = "Iris Graphics 5200",
        // Broadwell
        ["1606"] = "HD Graphics 5300",
        ["1616"] = "HD Graphics 5500",
        ["161E"] = "HD Graphics 5600",
        ["1626"] = "HD Graphics 6000",
        ["162B"] = "Iris Graphics 6100",
        ["1622"] = "Iris Pro Graphics 6200",
        // Skylake
        ["1902"] = "HD Graphics 510",
        ["1912"] = "HD Graphics 530",
        ["1916"] = "HD Graphics 520",
        ["191B"] = "HD Graphics 530",
        ["1926"] = "Iris Graphics 540",
        ["1927"] = "Iris Graphics 550",
        ["193B"] = "Iris Pro Graphics 580",
        // Kaby Lake
        ["5906"] = "HD Graphics 610",
        ["5916"] = "HD Graphics 620",
        ["5912"] = "HD Graphics 630",
        ["5926"] = "Iris Plus Graphics 640",
        ["5927"] = "Iris Plus Graphics 650",
        // Coffee Lake / Comet Lake
        ["3E91"] = "UHD Graphics 630",
        ["3E92"] = "UHD Graphics 630",
        ["3E98"] = "UHD Graphics 630",
        ["9BC5"] = "UHD Graphics 630",
        ["9BC8"] = "UHD Graphics 630",
        ["9BA8"] = "UHD Graphics 610",
        ["3EA5"] = "Iris Plus Graphics 655",
        // Ice Lake
        ["8A52"] = "Iris Plus Graphics G7",
        ["8A51"] = "Iris Plus Graphics G7",
        ["8A5C"] = "Iris Plus Graphics G4",
        // Tiger Lake
        ["9A49"] = "Iris Xe Graphics",
    };

    /// <summary>IDs Sandy/Ivy em que o mesmo Device ID cobre mais de
    /// um modelo (GT1/GT2 servem a HD Graphics, HD 2000 e HD 3000;
    /// 0152 cobre HD 2500 e a HD simples dos Pentium): aqui só o
    /// modelo do processador decide — sem ele, sem rótulo.</summary>
    private static readonly HashSet<string> AmbiguousPciIds = new(StringComparer.OrdinalIgnoreCase)
    {
        "0102", "0112", "0122", "0106", "0116", "0126", "010A",
        "0152", "0156", "0166", "015A",
    };

    /// <summary>Processador Sandy/Ivy Bridge → integrada dele, por
    /// modelo exato (lista fechada; variante fora da lista não
    /// chuta). Modelos "P" sem vídeo e variantes S/T só entram
    /// quando a integrada deles é a documentada.</summary>
    private static readonly Dictionary<string, string> ByCpu = new(StringComparer.OrdinalIgnoreCase)
    {
        // Sandy Bridge — HD Graphics 3000
        ["I7-2700K"] = "HD Graphics 3000",
        ["I7-2600K"] = "HD Graphics 3000",
        ["I5-2500K"] = "HD Graphics 3000",
        ["I3-2125"] = "HD Graphics 3000",
        ["I3-2105"] = "HD Graphics 3000",
        ["I3-2310M"] = "HD Graphics 3000",
        ["I5-2410M"] = "HD Graphics 3000",
        ["I5-2430M"] = "HD Graphics 3000",
        ["I7-2630QM"] = "HD Graphics 3000",
        ["I7-2670QM"] = "HD Graphics 3000",
        // Sandy Bridge — HD Graphics 2000
        ["I7-2600"] = "HD Graphics 2000",
        ["I5-2500"] = "HD Graphics 2000",
        ["I5-2400"] = "HD Graphics 2000",
        ["I5-2320"] = "HD Graphics 2000",
        ["I5-2310"] = "HD Graphics 2000",
        ["I5-2300"] = "HD Graphics 2000",
        ["I3-2130"] = "HD Graphics 2000",
        ["I3-2120"] = "HD Graphics 2000",
        ["I3-2100"] = "HD Graphics 2000",
        // Ivy Bridge — HD Graphics 2500
        ["I5-3570"] = "HD Graphics 2500",
        ["I5-3550"] = "HD Graphics 2500",
        ["I5-3470"] = "HD Graphics 2500",
        ["I5-3450"] = "HD Graphics 2500",
        ["I5-3330"] = "HD Graphics 2500",
        ["I3-3220"] = "HD Graphics 2500",
        ["I3-3210"] = "HD Graphics 2500",
        // Ivy Bridge — HD Graphics 4000
        ["I7-3770K"] = "HD Graphics 4000",
        ["I7-3770"] = "HD Graphics 4000",
        ["I7-3770S"] = "HD Graphics 4000",
        ["I7-3770T"] = "HD Graphics 4000",
        ["I5-3570K"] = "HD Graphics 4000",
        ["I5-3475S"] = "HD Graphics 4000",
        ["I3-3245"] = "HD Graphics 4000",
        ["I3-3225"] = "HD Graphics 4000",
        ["I3-3110M"] = "HD Graphics 4000",
        ["I5-3210M"] = "HD Graphics 4000",
        ["I5-3230M"] = "HD Graphics 4000",
        ["I7-3610QM"] = "HD Graphics 4000",
        ["I7-3630QM"] = "HD Graphics 4000",
    };

    private static readonly Regex CpuModelPattern = new(
        @"I[357]-\d{4}[A-Z]*", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    /// <summary>Rótulo "modelo (referência)" da integrada Intel, ou
    /// nulo quando não há prova suficiente. Se o nome da GPU já traz
    /// o modelo, devolve nulo: a linha de referência não repete o
    /// que o próprio driver já afirmou.</summary>
    internal static string? Label(string? gpuName, string? ven, string? dev, string? cpuName)
    {
        if (!string.Equals(ven, "8086", StringComparison.OrdinalIgnoreCase)) return null;
        if (string.IsNullOrWhiteSpace(dev)) return null;

        string? model = null;
        if (AmbiguousPciIds.Contains(dev))
            model = ByCpuModel(cpuName);
        else if (ByPciId.TryGetValue(dev, out var byPci))
            model = byPci;
        else
            model = ByCpuModel(cpuName);
        if (model == null) return null;

        if (!string.IsNullOrWhiteSpace(gpuName) &&
            gpuName.Contains(model, StringComparison.OrdinalIgnoreCase))
            return null;
        return $"{model} (referência)";
    }

    /// <summary>Integrada pelo modelo exato do processador
    /// ("Intel(R) Core(TM) i5-2500K CPU @ 3.30GHz" → HD 3000).
    /// Modelo fora da lista fechada devolve nulo.</summary>
    internal static string? ByCpuModel(string? cpuName)
    {
        if (string.IsNullOrWhiteSpace(cpuName)) return null;
        var match = CpuModelPattern.Match(cpuName);
        if (!match.Success) return null;
        return ByCpu.TryGetValue(match.Value, out var model) ? model : null;
    }
}
