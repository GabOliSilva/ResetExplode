using System.Globalization;

namespace ResetExplode;

/// <summary>Sessão recuperada do diário de gravação.</summary>
internal sealed record RecoveredSession(
    string Id,
    DateTimeOffset? StartedAt,
    bool Interrupted,
    IReadOnlyList<SensorSample> Samples,
    IReadOnlyList<SessionMarker> Markers);

/// <summary>
/// Caixa-preta da sessão de sensores: diário append-only, uma linha por
/// evento (início/amostra/marcador/parada limpa), gravado durante a
/// gravação para sobreviver a desligamento/travamento do PC — exatamente
/// o episódio que se quer diagnosticar. A recuperação tolera última
/// linha truncada (corte no meio da escrita), linha lixo e sequência
/// repetida; sem marca de parada limpa, a sessão é "interrompida".
/// Só leituras já coletadas, sem nome da máquina nem dado pessoal.
/// Codec puro: quem grava/lê o arquivo é a janela.
/// </summary>
internal static class SessionJournal
{
    internal const int MaxLines = SensorSessionRecorder.MaxSamples +
                                  SensorSessionRecorder.MaxMarkers + 2;
    // Linha legítima fica bem abaixo de 512 caracteres (amostra com
    // 17 células curtas; marcador com rótulo saneado). Os tetos de
    // leitura impedem linha gigante corrompida de alocar sem limite
    // antes do teto de linhas agir.
    internal const int MaxLineChars = 1024;
    internal const int MaxJournalChars = (MaxLines + 1) * 512;

    /// <summary>Grava linha forçando o disco (WriteThrough + Flush):
    /// fechar o arquivo só entrega ao cache do Windows, e num corte
    /// de energia as últimas linhas — as mais valiosas — podiam não
    /// chegar ao disco. append=false recomeça o diário (início).</summary>
    internal static void WriteLineDurable(string path, string line, bool append)
    {
        using var stream = new System.IO.FileStream(path,
            append ? System.IO.FileMode.Append : System.IO.FileMode.Create,
            System.IO.FileAccess.Write, System.IO.FileShare.Read,
            bufferSize: 4096, System.IO.FileOptions.WriteThrough);
        byte[] bytes = System.Text.Encoding.UTF8.GetBytes(line + "\n");
        stream.Write(bytes, 0, bytes.Length);
        stream.Flush(flushToDisk: true);
    }

    internal static string StartLine(string id, DateTimeOffset at) =>
        $"inicio;{SanitizeId(id)};{Instant(at)}";

    internal static string SampleLine(int sequence, SensorSample sample) =>
        string.Join(";", "amostra",
            sequence.ToString(CultureInfo.InvariantCulture), Instant(sample.At),
            Cell(sample.CpuTemperature), Cell(sample.GpuTemperature),
            Cell(sample.CpuLoad), Cell(sample.GpuLoad),
            Cell(sample.CpuPower), Cell(sample.GpuPower),
            Cell(sample.CpuClockMhz), Cell(sample.GpuClockMhz),
            Cell(sample.GpuFanRpm), Cell(sample.GpuFanCommandPct),
            Cell(sample.BoardFan1Rpm), Cell(sample.BoardFan2Rpm),
            Cell(sample.RamLoadPct), Cell(sample.RamUsedGb));

    internal static string MarkerLine(SessionMarker marker) =>
        $"marcador;{Instant(marker.At)};{SessionMarkerKinds.Encode(marker)}";

    internal static string StopLine(DateTimeOffset at) => $"parada;{Instant(at)}";

    /// <summary>Recupera o diário; null se não houver início válido.</summary>
    internal static RecoveredSession? Recover(IEnumerable<string> lines) =>
        Recover(lines, DateTimeOffset.UtcNow);

    /// <summary>Mesma recuperação com o instante de referência injetado:
    /// a tolerância de futuro (+5 min) vira determinística em teste,
    /// no padrão do corte de bench do AppSettings (P-44).</summary>
    internal static RecoveredSession? Recover(
        IEnumerable<string> lines, DateTimeOffset nowUtc)
    {
        string? id = null;
        DateTimeOffset? startedAt = null;
        bool stopped = false;
        var samples = new Dictionary<int, SensorSample>();
        var markers = new List<SessionMarker>();
        int read = 0;
        foreach (string raw in lines)
        {
            if (++read > MaxLines) break;
            string[] parts = (raw ?? "").Trim().Split(';');
            // Linha truncada/corrompida (corte no meio da escrita) cai
            // nos TryParse e é ignorada, sem exceção.
            switch (parts[0])
            {
                    case "inicio" when parts.Length == 3 && id == null:
                        id = SanitizeId(parts[1]);
                        startedAt = ParseInstant(parts[2], nowUtc);
                        break;
                    case "amostra" when (parts.Length == 9 || parts.Length == 17) &&
                        int.TryParse(parts[1], NumberStyles.Integer,
                            CultureInfo.InvariantCulture, out int sequence) &&
                        sequence >= 0 && ParseInstant(parts[2], nowUtc) is { } at &&
                        samples.Count < SensorSessionRecorder.MaxSamples:
                        samples.TryAdd(sequence, new SensorSample(at,
                            ParseCell(parts[3], 0, 130), ParseCell(parts[4], 0, 130),
                            ParseCell(parts[5], 0, 100), ParseCell(parts[6], 0, 100),
                            ParseCell(parts[7], 0, 2000), ParseCell(parts[8], 0, 2000),
                            parts.Length == 17 ? ParseCell(parts[9], 0, 10000) : null,
                            parts.Length == 17 ? ParseCell(parts[10], 0, 10000) : null,
                            parts.Length == 17 ? ParseCell(parts[11], 0, 30000) : null,
                            parts.Length == 17 ? ParseCell(parts[12], 0, 100) : null,
                            parts.Length == 17 ? ParseCell(parts[13], 0, 30000) : null,
                            parts.Length == 17 ? ParseCell(parts[14], 0, 30000) : null,
                            parts.Length == 17 ? ParseCell(parts[15], 0, 100) : null,
                            parts.Length == 17 ? ParseCell(parts[16], 0, 4096) : null));
                        break;
                    case "marcador" when parts.Length >= 3 &&
                        ParseInstant(parts[1], nowUtc) is { } markerAt &&
                        markers.Count < SensorSessionRecorder.MaxMarkers:
                    {
                        (SessionMarkerKind kind, string label) =
                            SessionMarkerKinds.Decode(
                                string.Join(";", parts.Skip(2)));
                        markers.Add(new SessionMarker(markerAt, label, kind));
                        break;
                    }
                    case "parada" when parts.Length == 2 && ParseInstant(parts[1], nowUtc) != null:
                        stopped = true;
                        break;
            }
        }
        if (id == null) return null;
        return new RecoveredSession(
            id, startedAt, Interrupted: !stopped,
            samples.OrderBy(kv => kv.Key).Select(kv => kv.Value).ToList(),
            markers.OrderBy(m => m.At).ToList());
    }

    private static string SanitizeId(string? id)
    {
        string clean = new string((id ?? "")
            .Where(c => char.IsLetterOrDigit(c) || c == '-').Take(64).ToArray());
        return clean.Length > 0 ? clean : "sessao";
    }

    private static string Instant(DateTimeOffset at) =>
        at.ToString("yyyy-MM-ddTHH:mm:ss.fffzzz", CultureInfo.InvariantCulture);

    // Mesma faixa do CSV importado e do histórico: instante extremo
    // (ano 0001/9999, relógio/RTC saltando ou linha adulterada) passava
    // no parse e derrubava a análise de episódio/correlação com
    // AddSeconds além do limite, fora dos catches da recuperação —
    // repetindo a cada abertura. Fora da faixa, a linha é ignorada.
    private static DateTimeOffset? ParseInstant(string text, DateTimeOffset nowUtc) =>
        DateTimeOffset.TryParseExact(text, "yyyy-MM-ddTHH:mm:ss.fffzzz",
            CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTimeOffset at) &&
        at.Year >= 2000 && at <= nowUtc.AddMinutes(5)
            ? at : null;

    private static string Cell(double? value) =>
        value is double v && double.IsFinite(v)
            ? v.ToString("0.0", CultureInfo.InvariantCulture) : "";

    private static double? ParseCell(string text, double min, double max) =>
        double.TryParse(text, NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign,
            CultureInfo.InvariantCulture, out double value) &&
        double.IsFinite(value) && value >= min && value <= max
            ? value : null;
}
