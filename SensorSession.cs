using System.Globalization;
using System.Text;

namespace ResetExplode;

/// <summary>Amostra de sensores de um segundo da sessão gravada (null = sem leitura).</summary>
internal sealed record SensorSample(
    DateTimeOffset At,
    double? CpuTemperature, double? GpuTemperature,
    double? CpuLoad, double? GpuLoad,
    double? CpuPower, double? GpuPower,
    // Sessão v2: opcionais no fim para arquivos antigos continuarem
    // legíveis (ausência = null, nunca zero inventado; 0 rpm é dado).
    double? CpuClockMhz = null, double? GpuClockMhz = null,
    double? GpuFanRpm = null, double? GpuFanCommandPct = null,
    double? BoardFan1Rpm = null, double? BoardFan2Rpm = null,
    double? RamLoadPct = null, double? RamUsedGb = null);

/// <summary>
/// Tipo do marcador manual: o que a pessoa viu/ouviu no instante, para
/// correlacionar com as amostras sem depender de texto livre. Lista
/// fechada; marcador antigo sem tipo é <see cref="Geral"/>.
/// </summary>
internal enum SessionMarkerKind
{
    Geral = 0,
    InicioCarga,
    Travamento,
    TelaApagou,
    CliqueBarulho,
}

/// <summary>Marcador manual durante a gravação (ex.: "começou a travar").</summary>
internal sealed record SessionMarker(
    DateTimeOffset At, string Label,
    SessionMarkerKind Kind = SessionMarkerKind.Geral);

/// <summary>
/// Codec do tipo do marcador no rótulo gravado (CSV e diário): prefixo
/// "[travamento] " antes do texto. Arquivo antigo sem prefixo continua
/// legível como marcador geral, e token desconhecido não é inventado:
/// vira texto comum de marcador geral.
/// </summary>
internal static class SessionMarkerKinds
{
    internal static string Token(SessionMarkerKind kind) => kind switch
    {
        SessionMarkerKind.InicioCarga => "inicio-carga",
        SessionMarkerKind.Travamento => "travamento",
        SessionMarkerKind.TelaApagou => "tela-apagou",
        SessionMarkerKind.CliqueBarulho => "clique-barulho",
        _ => "geral",
    };

    internal static string Display(SessionMarkerKind kind) => kind switch
    {
        SessionMarkerKind.InicioCarga => "Início de carga",
        SessionMarkerKind.Travamento => "Travamento",
        SessionMarkerKind.TelaApagou => "Tela apagou",
        SessionMarkerKind.CliqueBarulho => "Clique/barulho",
        _ => "Marcador",
    };

    /// <summary>Token da tela/arquivo para o tipo; desconhecido é geral.</summary>
    internal static SessionMarkerKind ParseToken(string? token)
    {
        foreach (SessionMarkerKind kind in Enum.GetValues<SessionMarkerKind>())
            if (string.Equals(Token(kind), token?.Trim(),
                    StringComparison.OrdinalIgnoreCase))
                return kind;
        return SessionMarkerKind.Geral;
    }

    internal static SessionMarkerKind Normalize(SessionMarkerKind kind) =>
        Enum.IsDefined(kind) ? kind : SessionMarkerKind.Geral;

    /// <summary>Rótulo gravado: prefixo do tipo + texto saneado.</summary>
    internal static string Encode(SessionMarker marker)
    {
        string label = SensorSessionRecorder.SanitizeLabel(marker.Label);
        SessionMarkerKind kind = Normalize(marker.Kind);
        return kind == SessionMarkerKind.Geral
            ? label
            : $"[{Token(kind)}] {label}";
    }

    /// <summary>Lê o rótulo gravado; sem prefixo conhecido, marcador geral.</summary>
    internal static (SessionMarkerKind Kind, string Label) Decode(string? stored)
    {
        string text = (stored ?? "").Trim();
        foreach (SessionMarkerKind kind in Enum.GetValues<SessionMarkerKind>())
        {
            if (kind == SessionMarkerKind.Geral) continue;
            string prefix = $"[{Token(kind)}]";
            if (!text.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                continue;
            string rest = text[prefix.Length..].Trim();
            return (kind, SensorSessionRecorder.SanitizeLabel(
                rest.Length > 0 ? rest : Display(kind)));
        }
        return (SessionMarkerKind.Geral,
            SensorSessionRecorder.SanitizeLabel(text));
    }
}

/// <summary>Resumo de uma métrica da sessão (mínimo/média/máximo).</summary>
internal sealed record MetricSummary(double Min, double Average, double Max, int Count);

/// <summary>Resumo da sessão gravada para tela e histórico.</summary>
internal sealed record SessionSummary(
    int SampleCount, int MarkerCount, TimeSpan Duration,
    MetricSummary? CpuTemperature, MetricSummary? GpuTemperature,
    MetricSummary? CpuLoad, MetricSummary? GpuLoad,
    MetricSummary? CpuPower, MetricSummary? GpuPower,
    MetricSummary? CpuClockMhz = null, MetricSummary? GpuClockMhz = null,
    MetricSummary? GpuFanRpm = null, MetricSummary? GpuFanCommandPct = null,
    MetricSummary? BoardFan1Rpm = null, MetricSummary? BoardFan2Rpm = null,
    MetricSummary? RamLoadPct = null, MetricSummary? RamUsedGb = null);

/// <summary>
/// Gravação de sessão de sensores com marcadores, para diagnosticar
/// travamentos e desligamentos com dados: amostras de 1 s (CPU/GPU
/// temperatura, carga e consumo), no máximo 2 horas (7.200 amostras) e
/// 200 marcadores; ao encher, para de aceitar amostra nova em vez de
/// apagar o começo em silêncio. Valor implausível vira ausência (null),
/// nunca entra no resumo. Exporta CSV com ponto e vírgula (Excel em
/// português) e números em cultura invariante, sem nome da máquina,
/// série ou caminho. Sem UI e sem hardware: recebe as leituras já feitas.
/// </summary>
internal sealed class SensorSessionRecorder
{
    internal const int MaxSamples = 7200;
    internal const int MaxMarkers = 200;
    internal const int MaxLabelChars = 80;

    private readonly List<SensorSample> _samples = new();
    private readonly List<SessionMarker> _markers = new();

    internal bool IsRecording { get; private set; }
    internal DateTimeOffset? StartedAt { get; private set; }
    internal IReadOnlyList<SensorSample> Samples => _samples;
    internal IReadOnlyList<SessionMarker> Markers => _markers;
    internal bool IsFull => _samples.Count >= MaxSamples;

    internal void Start(DateTimeOffset now)
    {
        _samples.Clear();
        _markers.Clear();
        StartedAt = now;
        IsRecording = true;
    }

    /// <summary>Para a gravação e devolve o resumo (amostras continuam para exportar).</summary>
    internal SessionSummary Stop(DateTimeOffset now)
    {
        IsRecording = false;
        return Summarize(now);
    }

    /// <summary>Registra uma amostra saneada; false se não está gravando ou já encheu.</summary>
    internal bool Add(SensorSample sample)
    {
        if (!IsRecording || IsFull) return false;
        _samples.Add(SanitizeSample(sample));
        return true;
    }

    /// <summary>Marcador com rótulo saneado; false fora de gravação ou no limite.</summary>
    internal bool Mark(string? label, DateTimeOffset now,
        SessionMarkerKind kind = SessionMarkerKind.Geral)
    {
        if (!IsRecording || _markers.Count >= MaxMarkers) return false;
        kind = SessionMarkerKinds.Normalize(kind);
        string clean = SanitizeLabel(label);
        if (clean == "Marcador" && kind != SessionMarkerKind.Geral)
            clean = SessionMarkerKinds.Display(kind);
        _markers.Add(new SessionMarker(now, clean, kind));
        return true;
    }

    /// <summary>Carrega sessão recuperada da caixa-preta para exportar (não grava).</summary>
    internal void Restore(
        IReadOnlyList<SensorSample> samples, IReadOnlyList<SessionMarker> markers,
        DateTimeOffset? startedAt)
    {
        _samples.Clear();
        _markers.Clear();
        _samples.AddRange(samples.Take(MaxSamples).Select(SanitizeSample));
        _markers.AddRange(markers.Take(MaxMarkers).Select(m => m with
        {
            Label = SanitizeLabel(m.Label),
            Kind = SessionMarkerKinds.Normalize(m.Kind),
        }));
        StartedAt = startedAt ?? (_samples.Count > 0 ? _samples[0].At : null);
        IsRecording = false;
    }

    internal SessionSummary Summarize(DateTimeOffset now)
    {
        DateTimeOffset start = StartedAt ?? now;
        DateTimeOffset end = _samples.Count > 0 ? _samples[^1].At : now;
        TimeSpan duration = end > start ? end - start : TimeSpan.Zero;
        return new SessionSummary(
            _samples.Count, _markers.Count, duration,
            Metric(_samples.Select(s => s.CpuTemperature)),
            Metric(_samples.Select(s => s.GpuTemperature)),
            Metric(_samples.Select(s => s.CpuLoad)),
            Metric(_samples.Select(s => s.GpuLoad)),
            Metric(_samples.Select(s => s.CpuPower)),
            Metric(_samples.Select(s => s.GpuPower)),
            Metric(_samples.Select(s => s.CpuClockMhz)),
            Metric(_samples.Select(s => s.GpuClockMhz)),
            Metric(_samples.Select(s => s.GpuFanRpm)),
            Metric(_samples.Select(s => s.GpuFanCommandPct)),
            Metric(_samples.Select(s => s.BoardFan1Rpm)),
            Metric(_samples.Select(s => s.BoardFan2Rpm)),
            Metric(_samples.Select(s => s.RamLoadPct)),
            Metric(_samples.Select(s => s.RamUsedGb)));
    }

    /// <summary>
    /// CSV da sessão: amostras na ORDEM DE GRAVAÇÃO (MF-ORDEM-AMOSTRAS,
    /// item 12 da rodada 2) — ordenar por horário apagava a evidência
    /// de salto de relógio que a análise de episódio procura justamente
    /// na ordem gravada. Marcadores entram pelo instante entre as
    /// amostras vizinhas, sem nunca reordenar amostra contra amostra.
    /// </summary>
    internal string ToCsv()
    {
        var sb = new StringBuilder();
        sb.Append(SessionCsvImport.HeaderV2 + "\n");
        int marker = 0;
        foreach (SensorSample sample in _samples)
        {
            while (marker < _markers.Count && _markers[marker].At <= sample.At)
                sb.Append(MarkerRow(_markers[marker++])).Append('\n');
            sb.Append(SampleRow(sample)).Append('\n');
        }
        while (marker < _markers.Count)
            sb.Append(MarkerRow(_markers[marker++])).Append('\n');
        return sb.ToString();
    }

    /// <summary>Texto curto do resumo para histórico e tela.</summary>
    internal static string Describe(SessionSummary summary)
    {
        string minutes = summary.Duration.TotalMinutes.ToString("0.0", CultureInfo.CurrentCulture);
        string text = $"Sessão de sensores gravada: {PluralText.Count(summary.SampleCount, "amostra", "amostras")} em " +
                      $"{minutes} min, {PluralText.Count(summary.MarkerCount, "marcador", "marcadores")}.";
        if (summary.CpuTemperature is { } cpu)
            text += $" CPU até {cpu.Max:0} °C (média {cpu.Average:0} °C).";
        if (summary.GpuTemperature is { } gpu)
            text += $" GPU até {gpu.Max:0} °C (média {gpu.Average:0} °C).";
        // Validação real (notebook Intel sem elevação): temperatura,
        // consumo e clock da CPU vazios nas 146 amostras e o resumo
        // não explicava. Campo vazio é sem leitura, nunca zero.
        if (summary.SampleCount > 0 && summary.CpuTemperature == null)
            text += " Temperatura da CPU sem leitura nesta sessão" +
                    (summary.CpuPower == null && summary.CpuClockMhz == null
                        ? " (consumo e clock também)"
                        : "") +
                    ": comum sem elevação ou sem suporte do sensor nesta máquina; " +
                    "campo vazio no CSV significa sem leitura, não zero. " +
                    "Reabrir como administrador pode liberar esses sensores.";
        return text;
    }

    internal static string SanitizeLabel(string? label)
    {
        if (string.IsNullOrWhiteSpace(label)) return "Marcador";
        var chars = label.Trim()
            .Select(c => c is ';' or ',' or '\n' or '\r' or '"' ? ' ' : c)
            .ToArray();
        string clean = new string(chars).Trim();
        if (clean.Length == 0) return "Marcador";
        return HistoryStore.Truncate(clean, MaxLabelChars).TrimEnd();
    }

    /// <summary>Mesmo saneamento na gravação e na recuperação: valor
    /// implausível/não finito vira ausência em qualquer fronteira.</summary>
    private static SensorSample SanitizeSample(SensorSample sample) => sample with
    {
        CpuTemperature = Plausible(sample.CpuTemperature, 0, 130),
        GpuTemperature = Plausible(sample.GpuTemperature, 0, 130),
        CpuLoad = Plausible(sample.CpuLoad, 0, 100),
        GpuLoad = Plausible(sample.GpuLoad, 0, 100),
        CpuPower = Plausible(sample.CpuPower, 0, 2000),
        GpuPower = Plausible(sample.GpuPower, 0, 2000),
        CpuClockMhz = Plausible(sample.CpuClockMhz, 0, 10000),
        GpuClockMhz = Plausible(sample.GpuClockMhz, 0, 10000),
        GpuFanRpm = Plausible(sample.GpuFanRpm, 0, 30000),
        GpuFanCommandPct = Plausible(sample.GpuFanCommandPct, 0, 100),
        BoardFan1Rpm = Plausible(sample.BoardFan1Rpm, 0, 30000),
        BoardFan2Rpm = Plausible(sample.BoardFan2Rpm, 0, 30000),
        RamLoadPct = Plausible(sample.RamLoadPct, 0, 100),
        RamUsedGb = Plausible(sample.RamUsedGb, 0, 4096),
    };

    private static double? Plausible(double? value, double min, double max) =>
        value is double v && double.IsFinite(v) && v >= min && v <= max ? v : null;

    private static MetricSummary? Metric(IEnumerable<double?> values)
    {
        var present = values.Where(v => v.HasValue).Select(v => v!.Value).ToList();
        return present.Count == 0
            ? null
            : new MetricSummary(present.Min(), present.Average(), present.Max(), present.Count);
    }

    private static string Cell(double? value) =>
        value?.ToString("0.0", CultureInfo.InvariantCulture) ?? "";

    private static string Instant(DateTimeOffset at) =>
        at.ToString("yyyy-MM-ddTHH:mm:sszzz", CultureInfo.InvariantCulture);

    private static string SampleRow(SensorSample s) => string.Join(";",
        Instant(s.At), Cell(s.CpuTemperature), Cell(s.GpuTemperature),
        Cell(s.CpuLoad), Cell(s.GpuLoad), Cell(s.CpuPower), Cell(s.GpuPower),
        Cell(s.CpuClockMhz), Cell(s.GpuClockMhz), Cell(s.GpuFanRpm),
        Cell(s.GpuFanCommandPct), Cell(s.BoardFan1Rpm), Cell(s.BoardFan2Rpm),
        Cell(s.RamLoadPct), Cell(s.RamUsedGb), "");

    private static string MarkerRow(SessionMarker m) => string.Join(";",
        Instant(m.At), "", "", "", "", "", "", "", "", "", "", "", "", "", "",
        CsvCell.Neutralize(SessionMarkerKinds.Encode(m)));
}
