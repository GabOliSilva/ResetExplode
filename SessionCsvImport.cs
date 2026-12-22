using System.Globalization;

namespace ResetExplode;

/// <summary>Sessão importada de CSV exportado pelo próprio programa.</summary>
internal sealed record ImportedSession(
    IReadOnlyList<SensorSample> Samples,
    IReadOnlyList<SessionMarker> Markers,
    int IgnoredLines);

/// <summary>
/// Importa o CSV da sessão de sensores (cabeçalho exato do export) para
/// comparar antes/depois de uma intervenção, sem mesclar nada no
/// histórico. Defensivo: teto de linhas/caracteres alinhado à gravação
/// (7.200 amostras + 200 marcadores), cultura invariante, valor
/// implausível vira ausência, linha inválida é contada e ignorada,
/// cabeçalho diferente é recusado inteiro.
/// </summary>
internal static class SessionCsvImport
{
    internal const string Header =
        "instante;cpu_temp_c;gpu_temp_c;cpu_carga_pct;gpu_carga_pct;cpu_w;gpu_w;marcador";
    internal const string HeaderV2 =
        "instante;cpu_temp_c;gpu_temp_c;cpu_carga_pct;gpu_carga_pct;cpu_w;gpu_w;" +
        "cpu_clock_mhz;gpu_clock_mhz;gpu_ventoinha_rpm;gpu_ventoinha_pct;" +
        "placa_ventoinha1_rpm;placa_ventoinha2_rpm;ram_carga_pct;ram_usada_gb;marcador";
    internal const int MaxChars = 2_000_000;

    internal static ImportedSession? Parse(string? text) =>
        Parse(text, DateTimeOffset.UtcNow);

    /// <summary>Mesma importação com o instante de referência injetado:
    /// a tolerância de futuro (+5 min) vira determinística em teste,
    /// no padrão do corte de bench do AppSettings (P-44).</summary>
    internal static ImportedSession? Parse(string? text, DateTimeOffset nowUtc)
    {
        if (string.IsNullOrWhiteSpace(text) || text.Length > MaxChars) return null;
        string[] lines = text.Replace("\r\n", "\n", StringComparison.Ordinal)
            .Split('\n');
        bool v2 = lines.Length > 0 && lines[0].Trim() == HeaderV2;
        if (lines.Length == 0 || (!v2 && lines[0].Trim() != Header)) return null;
        int columns = v2 ? 16 : 8;
        int markerIndex = columns - 1;
        var samples = new List<SensorSample>();
        var markers = new List<SessionMarker>();
        int ignored = 0;
        foreach (string raw in lines.Skip(1))
        {
            if (string.IsNullOrWhiteSpace(raw)) continue;
            if (samples.Count + markers.Count >=
                SensorSessionRecorder.MaxSamples + SensorSessionRecorder.MaxMarkers)
            {
                ignored++;
                continue;
            }
            string[] parts = raw.Split(';');
            // Instante extremo (ano 0001/9999, futuro distante) passava no
            // parse e derrubava a comparação com exceção fora dos catches
            // (AddSeconds além do limite) ou gerava duração absurda: mesma
            // faixa do histórico, linha contada como ignorada.
            if (parts.Length != columns ||
                !DateTimeOffset.TryParseExact(parts[0].Trim(),
                    "yyyy-MM-ddTHH:mm:sszzz", CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out DateTimeOffset at) ||
                at.Year < 2000 || at > nowUtc.AddMinutes(5))
            {
                ignored++;
                continue;
            }
            (SessionMarkerKind kind, string label) = SessionMarkerKinds.Decode(
                parts[markerIndex].Trim().TrimStart('\''));
            // Célula com lixo ("abc") não é leitura: amostra só entra
            // se alguma célula parsear dentro da faixa plausível, e o
            // marcador da mesma linha entra independentemente — antes
            // a linha virava amostra vazia e o marcador sumia.
            var sample = new SensorSample(at,
                Cell(parts[1], 0, 130), Cell(parts[2], 0, 130),
                Cell(parts[3], 0, 100), Cell(parts[4], 0, 100),
                Cell(parts[5], 0, 2000), Cell(parts[6], 0, 2000),
                v2 ? Cell(parts[7], 0, 10000) : null,
                v2 ? Cell(parts[8], 0, 10000) : null,
                v2 ? Cell(parts[9], 0, 30000) : null,
                v2 ? Cell(parts[10], 0, 100) : null,
                v2 ? Cell(parts[11], 0, 30000) : null,
                v2 ? Cell(parts[12], 0, 30000) : null,
                v2 ? Cell(parts[13], 0, 100) : null,
                v2 ? Cell(parts[14], 0, 4096) : null);
            bool hasReading = sample.CpuTemperature != null ||
                sample.GpuTemperature != null || sample.CpuLoad != null ||
                sample.GpuLoad != null || sample.CpuPower != null ||
                sample.GpuPower != null || sample.CpuClockMhz != null ||
                sample.GpuClockMhz != null || sample.GpuFanRpm != null ||
                sample.GpuFanCommandPct != null || sample.BoardFan1Rpm != null ||
                sample.BoardFan2Rpm != null || sample.RamLoadPct != null ||
                sample.RamUsedGb != null;
            bool added = false;
            if (hasReading && samples.Count < SensorSessionRecorder.MaxSamples)
            {
                samples.Add(sample);
                added = true;
            }
            if (parts[markerIndex].Trim().Length > 0 &&
                markers.Count < SensorSessionRecorder.MaxMarkers)
            {
                markers.Add(new SessionMarker(at, label, kind));
                added = true;
            }
            if (!added) ignored++;
        }
        if (samples.Count == 0) return null;
        // MF-ORDEM-AMOSTRAS (item 12 da rodada 2): a ordem do arquivo
        // é a ordem de gravação e é evidência (salto de relógio) —
        // importar NÃO ordena por horário. Quem precisa de ordem de
        // tempo ordena por dentro (a análise de episódio conta os
        // saltos na ordem dada e só depois ordena para as janelas).
        return new ImportedSession(
            samples.ToList(),
            markers.ToList(), ignored);
    }

    /// <summary>
    /// Compara duas sessões pela assinatura do episódio e pelos máximos,
    /// sempre mostrando duração e carga média lado a lado: carga ou
    /// duração diferentes limitam a conclusão, e o texto diz isso.
    /// </summary>
    internal static string Compare(
        IReadOnlyList<SensorSample> before, IReadOnlyList<SensorSample> after,
        IReadOnlyList<SessionMarker>? beforeMarkers = null,
        IReadOnlyList<SessionMarker>? afterMarkers = null)
    {
        static string Side(string name, IReadOnlyList<SensorSample> samples)
        {
            EpisodeAnalysis episode = SessionEpisodeAnalysis.Analyze(samples);
            double minutes = samples.Count > 1
                ? (samples.Max(s => s.At) - samples.Min(s => s.At)).TotalMinutes
                : 0;
            var loads = samples.Select(s => s.GpuLoad)
                .Where(v => v is double value && double.IsFinite(value) &&
                            value >= 0 && value <= 100)
                .Select(v => v!.Value).ToList();
            string load = loads.Count > 0
                ? $", carga média da GPU {loads.Average():0}%" : "";
            return $"{name}: {PluralText.Count(samples.Count, "amostra", "amostras")} em {minutes:0.#} min{load}. " +
                   SessionEpisodeAnalysis.Describe(episode);
        }
        string MarkerSide(string name, IReadOnlyList<SensorSample> samples,
            IReadOnlyList<SessionMarker>? markers)
        {
            if (markers == null || markers.Count == 0) return "";
            string summary = SessionMarkerCorrelation.DescribeSummary(
                SessionMarkerCorrelation.Correlate(samples, markers));
            return summary.Length > 0 ? $" {name} — {summary}" : "";
        }
        return Side("Antes", before) + " " + Side("Depois", after) +
               MarkerSide("Antes", before, beforeMarkers) +
               MarkerSide("Depois", after, afterMarkers) +
               " Ressalva: durações e cargas diferentes limitam a comparação; " +
               "repita o mesmo cenário pelo mesmo tempo para concluir.";
    }

    private static double? Cell(string text, double min, double max) =>
        double.TryParse(text.Trim(),
            NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign,
            CultureInfo.InvariantCulture, out double value) &&
        double.IsFinite(value) && value >= min && value <= max
            ? value : null;
}
