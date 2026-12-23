using System.Globalization;

namespace ResetExplode;

/// <summary>
/// Apresentação pura do stress test: painel, linha de hardware, avisos sem
/// sensor e logs de início/parada. Sem UI; a regra de parada de segurança
/// continua em <see cref="StressRules"/>.
/// </summary>
internal static class StressPresentation
{
    /// <summary>Textos do painel do stress (— sem leitura).</summary>
    internal sealed record Panel(
        string Temp, string TempMax, string LoadSide, string Load, string Power,
        string GpuTemp, string GpuTempMax, string GpuPower, string GpuCap,
        string Fps, string FpsAvg);

    internal static Panel PanelTexts(
        float? temp, float maxTemp, float? load, float? power,
        float? gpuTemp, float gpuMaxTemp, float? gpuPower, string? perfCap,
        bool gpuBurnOn, double fps, double averageFps, CultureInfo culture)
    {
        string Temp(float? v) => v is float x && float.IsFinite(x) ? $"{x.ToString("0.#", culture)} °C" : "—";
        string Max(float v) => float.IsFinite(v) && v > 0 ? $"máx. {v.ToString("0.#", culture)} °C" : "máx. —";
        // Consumo sem leitura se diz por extenso, nunca "—": o cartão
        // mostra a carga real logo abaixo ("carga 2 %"), e o traço
        // solitário parecia erro ao lado dela (rodízio de 2026-12-22,
        // 23:57, observação c3). Estado SEM LEITURA desenhado, como no
        // restante do app: sem inventar número e sem fingir leitura.
        string Power(float? v) => v is float x && float.IsFinite(x) && x >= 0 ? $"{x.ToString("0.#", culture)} W" : "sem leitura";
        return new Panel(
            Temp(temp), Max(maxTemp),
            load is float l && float.IsFinite(l) ? $"{Math.Clamp(l, 0f, 100f).ToString("0", culture)} %" : "—",
            load is float l2 && float.IsFinite(l2) ? $"carga {Math.Clamp(l2, 0f, 100f).ToString("0", culture)} %" : "carga —",
            Power(power),
            Temp(gpuTemp), Max(gpuMaxTemp), Power(gpuPower),
            !string.IsNullOrEmpty(perfCap) ? $"limitador: {perfCap}" : "—",
            gpuBurnOn && double.IsFinite(fps) && fps > 0 ? fps.ToString("0", culture) : "—",
            gpuBurnOn && double.IsFinite(averageFps) && averageFps > 0 ? $"média {averageFps.ToString("0", culture)}" : "média —");
    }

    /// <summary>Linha CPU/GPU/RAM no topo do registro do stress.</summary>
    internal static string HardwareLine(
        string? cpuName, IEnumerable<string>? gpuNames, long totalRamBytes,
        CultureInfo culture)
    {
        var gpus = gpuNames?.Where(n => !string.IsNullOrEmpty(n)).ToList() ?? new List<string>();
        string ram = totalRamBytes > 0
            ? $"{(totalRamBytes / 1073741824.0).ToString("0.#", culture)} GB" : "—";
        return $"CPU: {(!string.IsNullOrEmpty(cpuName) ? cpuName : "—")}  ·  " +
               $"GPU: {(gpus.Count > 0 ? string.Join(" + ", gpus) : "—")}  ·  RAM: {ram}";
    }

    /// <summary>Aviso sem sensor de temperatura da CPU (corte automático não funciona).</summary>
    internal static string NoCpuSensorWarning(bool pawnIoInstalled) =>
        "Nenhum sensor de temperatura da CPU foi encontrado, então o corte automático " +
        "por temperatura da CPU NÃO funcionará. Continuar mesmo assim?" +
        (pawnIoInstalled ? ""
            : "\n\nCausa provável: o driver PawnIO não está instalado. Instale com:\n" +
              "winget install namazso.PawnIO\ne reabra o RESET EXPLODE.");

    /// <summary>Aviso sem sensor de temperatura da GPU.</summary>
    internal static string NoGpuSensorWarning() =>
        "Nenhum sensor de temperatura da GPU foi encontrado, então o corte automático " +
        "por temperatura da GPU NÃO funcionará. Continuar mesmo assim?";

    /// <summary>Descrição da parte de GPU no log de início.</summary>
    internal static string GpuDescription(
        bool full, string resolution, int msaa, string? intensityLabel,
        double gpuTempLimit, CultureInfo culture) =>
        $"sim ({(full ? "tela cheia" : resolution)}, " +
        $"{(msaa > 1 ? $"MSAA {msaa}x" : "sem MSAA")}, {intensityLabel}, " +
        $"limite {gpuTempLimit.ToString("0", culture)} °C)";

    /// <summary>Log de início do stress.</summary>
    internal static string StartLog(
        bool cpu, double tempLimit, bool ram, double fraction,
        string gpuDescription, double minutes, CultureInfo culture) =>
        $"Iniciado · CPU {(cpu ? $"sim (limite {tempLimit.ToString("0", culture)} °C)" : "não")} · " +
        $"RAM {(ram ? $"sim ({fraction.ToString("P0", culture)} da livre)" : "não")} · " +
        $"GPU {gpuDescription} · " +
        $"{minutes.ToString("0.##", culture)} min";

    /// <summary>Parada por aborto de segurança (prefixo ABORTADO).</summary>
    internal static bool IsAborted(string? reason) =>
        reason != null && reason.StartsWith("ABORTADO", StringComparison.Ordinal);

    /// <summary>Resumo da GPU queimada no log de parada.</summary>
    internal static string GpuSummary(
        long frames, double averageFps, float gpuMaxTemp, CultureInfo culture) =>
        $" · GPU: {Math.Max(0, frames).ToString("N0", culture)} frames, " +
        $"média {(double.IsFinite(averageFps) && averageFps >= 0 ? averageFps.ToString("0", culture) : "—")} FPS, " +
        $"temp. máx. {(float.IsFinite(gpuMaxTemp) && gpuMaxTemp > 0 ? gpuMaxTemp.ToString("0.#", culture) + " °C" : "—")}";

    /// <summary>Duração com horas totais: uma duração acumulada pode
    /// passar de 24 h e o "hh" do TimeSpan virava o relógio (25 h -> "01:00:00",
    /// 24 h -> "00:00:00"). Negativo saneia para zero.</summary>
    internal static string DurationText(TimeSpan duration)
    {
        if (duration < TimeSpan.Zero) duration = TimeSpan.Zero;
        return $"{(long)duration.TotalHours:00}:{duration.Minutes:00}:{duration.Seconds:00}";
    }

    /// <summary>Log de parada do stress com o que foi medido.</summary>
    internal static string StopLog(
        string reason, TimeSpan duration, bool hadCpu, float maxTemp,
        bool hadRam, long passes, long errors, string gpuSummary, CultureInfo culture) =>
        $"{reason} · duração {DurationText(duration)}" +
        (hadCpu && float.IsFinite(maxTemp) && maxTemp > 0 ? $" · CPU temp. máx. {maxTemp.ToString("0.#", culture)} °C" : "") +
        (hadRam ? $" · RAM {PluralText.Count(passes, "passe", "passes")}, {PluralText.Count(errors, "erro", "erros")}" : "") + gpuSummary;

    /// <summary>
    /// Severidade do evento de histórico ao parar: erro de memória é erro,
    /// aborto de segurança é aviso, parada normal é sucesso.
    /// </summary>
    internal static string HistorySeverity(string? reason, long memoryErrors) =>
        memoryErrors > 0 ? "erro" : IsAborted(reason) ? "aviso" : "sucesso";

    /// <summary>Linha do registro com horário.</summary>
    internal static string LogLine(DateTime when, string message, CultureInfo culture) =>
        $"{when.ToString("HH:mm:ss", culture)}  {message}";

    /// <summary>
    /// Tom da pílula de estado do stress (frente S13, ficha do Teste de
    /// estresse itens 11/24): nasce SÓ do texto que o escritor único
    /// SetStatus já produz — nenhuma regra muda. Mapa fechado dos 4
    /// textos reais: Rodando é o verde; Parando… (com reticências
    /// U+2026) é aviso; Abortado é erro; Parado, qualquer outro texto,
    /// vazio ou ausente cai em neutro, nunca em cor inventada.
    /// </summary>
    internal static StressStateTone StatusTone(string? status) =>
        status?.Trim() switch
        {
            "Rodando" => StressStateTone.Ok,
            "Parando…" => StressStateTone.Warn,
            "Abortado" => StressStateTone.Error,
            _ => StressStateTone.Neutral,
        };

    /// <summary>Nome do tom, como os estilos StatePill* do tema leem.</summary>
    internal static string ToneName(StressStateTone tone) => tone.ToString();
}

/// <summary>Tom da pílula de estado da página Teste de estresse (S13).</summary>
public enum StressStateTone
{
    Neutral,
    Ok,
    Warn,
    Error,
}

/// <summary>
/// Conversor da pílula de estado do stress: liga o texto de estado ao
/// nome do tom (frente S13, molde dos conversores da S11/S12).
/// ConvertBack não existe: a pílula é só leitura.
/// </summary>
public sealed class StressStateToneConverter : System.Windows.Data.IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture) =>
        StressPresentation.ToneName(StressPresentation.StatusTone(value as string));

    public object ConvertBack(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture) =>
        throw new NotSupportedException();
}

