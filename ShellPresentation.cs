using System.Globalization;

namespace ResetExplode;

/// <summary>
/// Apresentação pura da casca da janela: título de navegação, aviso de
/// sensor da CPU, status, unidades e toasts de volume e status do overlay.
/// Sem UI: a janela coleta e atribui.
/// </summary>
internal static class ShellPresentation
{
    /// <summary>
    /// Nome do grupo a partir do painel de itens ("MakerItems" → "Maker");
    /// null quando o nome não segue o padrão (sem quebrar em nomes curtos).
    /// </summary>
    internal static string? GroupName(string? itemsName) =>
        itemsName != null && itemsName.Length > 5 && itemsName.EndsWith("Items", StringComparison.Ordinal)
            ? itemsName[..^5]
            : null;

    /// <summary>Título da barra: "CATEGORIA · página" ou só a página.</summary>
    internal static string TitleText(string? groupContent, string? pageName) =>
        !string.IsNullOrEmpty(groupContent) ? $"{groupContent} · {pageName}" : pageName ?? "";

    /// <summary>Aviso curto do sensor da CPU no menu (vazio sem problema).</summary>
    internal static string CpuSensorWarning(SensorMonitor.CpuSensorProblem problem) =>
        problem switch
        {
            SensorMonitor.CpuSensorProblem.NotElevated => "Sem permissão de administrador.",
            SensorMonitor.CpuSensorProblem.PawnIOMissing => "Falta o driver PawnIO.",
            SensorMonitor.CpuSensorProblem.ReadFailed => "O driver não respondeu.",
            _ => "",
        };

    /// <summary>Status de sensores atualizados.</summary>
    internal static string SensorsStatus(int count, DateTime when, CultureInfo culture) =>
        $"{PluralText.Count(count, "sensor", "sensores")} · atualizado {when.ToString("HH:mm:ss", culture)}";

    /// <summary>Resumo das unidades (tamanhos já formatados).</summary>
    internal static string DrivesSummary(int count, string freeFormatted, string totalFormatted) =>
        $"{PluralText.Count(count, "unidade", "unidades")} · {freeFormatted} livres de {totalFormatted}";

    /// <summary>Toast de unidade conectada.</summary>
    internal static (string Title, string Text) VolumeArrived(
        bool removable, string title, string freeFormatted, string totalFormatted, string? disk) =>
        (removable ? "Pendrive conectado" : "Unidade conectada",
         $"{title} · {freeFormatted} livres de {totalFormatted}" +
         (!string.IsNullOrEmpty(disk) ? $"\n{disk}" : ""));

    /// <summary>Toast de unidade removida.</summary>
    internal static (string Title, string Text) VolumeRemoved(string? oldTitle, string letter) =>
        ("Unidade removida",
         oldTitle != null ? $"{oldTitle} pode ser desconectada." : $"{letter} removida.");

    /// <summary>Primeira linha de um texto (para o evento do painel).</summary>
    internal static string FirstLine(string? text) =>
        (text ?? "").Split('\n')[0];

    /// <summary>Tipo do status da detecção de FPS, para a pílula da
    /// página Overlay (frente S1): erro, ativa com leitura ou espera.
    /// A classificação segue exatamente as condições do texto de
    /// <see cref="OverlayStatus"/> — apresentação, não comportamento.</summary>
    internal enum OverlayStatusKind { Error, Active, Waiting }

    /// <summary>Classifica o status da detecção nas mesmas condições
    /// em que o texto é montado: erro tem precedência; ativa exige
    /// processo com FPS e frametime finitos e positivos.</summary>
    internal static OverlayStatusKind OverlayStatusKindFor(
        string? error, string? processName, double? fps, double? frameTimeMs) =>
        error != null
            ? OverlayStatusKind.Error
            : processName != null && fps is double f && double.IsFinite(f) && f > 0 &&
              frameTimeMs is double ft && double.IsFinite(ft) && ft > 0
                ? OverlayStatusKind.Active
                : OverlayStatusKind.Waiting;

    /// <summary>Status da detecção de FPS do overlay.</summary>
    internal static string OverlayStatus(
        string? error, string? processName, double? fps, double? frameTimeMs,
        double? low1, CultureInfo culture)
    {
        var kind = OverlayStatusKindFor(error, processName, fps, frameTimeMs);
        if (kind == OverlayStatusKind.Error) return $"Detecção de FPS indisponível: {error}";
        if (kind == OverlayStatusKind.Active)
            return $"Ativa · {processName}: {fps!.Value.ToString("0", culture)} FPS " +
                   $"({frameTimeMs!.Value.ToString("0.0", culture)} ms) · 1% low " +
                   (low1 is double l && double.IsFinite(l) && l > 0
                       ? l.ToString("0", culture) : "sem leitura");
        return "Ativa · aguardando um jogo em primeiro plano";
    }

    /// <summary>Texto lateral de temperatura/carga da GPU (— sem leitura).</summary>
    internal static (string Temp, string Load) SideGpu(
        float? temperature, float? load, CultureInfo culture) =>
        (temperature is float t && float.IsFinite(t) ? $"{t.ToString("0.#", culture)} °C" : "—",
         load is float l && float.IsFinite(l) ? $"{Math.Clamp(l, 0f, 100f).ToString("0", culture)} %" : "—");
}
