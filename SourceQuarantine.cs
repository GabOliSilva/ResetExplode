namespace ResetExplode;

/// <summary>
/// Quarentena de fonte de sensores (MF-QUARENTENA-FONTE, estudo de
/// código §2 frente 13; CHK R-13): uma fonte (hardware do
/// LibreHardwareMonitor, provedor WMI, NVML) que falha seguidamente
/// não deve ser tentada para sempre a cada ciclo — cada tentativa
/// custa tempo de coleta e polui o registro como se fosse falha nova.
/// A fonte que atinge o limiar de falhas CONSECUTIVAS entra em
/// quarentena com o motivo (tipo da falha, R-13); sucesso antes do
/// limiar zera a contagem (a fonte se recuperou sozinha); fonte em
/// quarentena só volta por tentativa explícita (Retry/RetryAll) ou
/// pelo reinício da coleta — nunca sozinha com o tempo.
/// Regras puras e com trava própria: testável com fonte falsa.
/// </summary>
public sealed class SourceQuarantine
{
    /// <summary>Limiar padrão de falhas consecutivas para quarentenar.</summary>
    public const int DefaultThreshold = 3;

    private readonly object _gate = new();
    private readonly Dictionary<string, int> _failures = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _quarantined = new(StringComparer.Ordinal);
    private readonly int _threshold;

    public SourceQuarantine(int threshold = DefaultThreshold)
        => _threshold = Math.Max(1, threshold);

    /// <summary>Limiar vigente (nunca menor que 1).</summary>
    public int Threshold => _threshold;

    /// <summary>Sucesso da fonte: zera a contagem de falhas seguidas.
    /// Fonte em quarentena NÃO se reabilita com sucesso — ela nem é
    /// tentada; a reabilitação é só por Retry/RetryAll.</summary>
    public void RecordSuccess(string? source)
    {
        if (string.IsNullOrWhiteSpace(source)) return;
        lock (_gate) _failures.Remove(source);
    }

    /// <summary>Falha da fonte: soma na contagem de seguidas e, ao
    /// atingir o limiar, quarentena com o motivo. Devolve true só na
    /// falha que ACIONA a quarentena (a transição), para o chamador
    /// sinalizar uma única vez. Fonte já em quarentena não conta de
    /// novo nem troca o motivo original.</summary>
    public bool RecordFailure(string? source, string? reasonCode)
    {
        if (string.IsNullOrWhiteSpace(source)) return false;
        lock (_gate)
        {
            if (_quarantined.ContainsKey(source)) return false;
            int count = _failures.TryGetValue(source, out int n) ? n + 1 : 1;
            _failures[source] = count;
            if (count < _threshold) return false;
            _quarantined[source] = string.IsNullOrWhiteSpace(reasonCode)
                ? "FalhaSemCodigo" : reasonCode.Trim();
            _failures.Remove(source);
            return true;
        }
    }

    /// <summary>A fonte está em quarentena (não deve ser tentada).</summary>
    public bool IsQuarantined(string? source)
    {
        if (string.IsNullOrWhiteSpace(source)) return false;
        lock (_gate) return _quarantined.ContainsKey(source);
    }

    /// <summary>Falhas consecutivas atuais da fonte (0 se nenhuma ou
    /// se ela já está em quarentena — aí quem fala é o motivo).</summary>
    public int ConsecutiveFailures(string? source)
    {
        if (string.IsNullOrWhiteSpace(source)) return 0;
        lock (_gate) return _failures.TryGetValue(source, out int n) ? n : 0;
    }

    /// <summary>Motivo (código da falha) da quarentena; null se a
    /// fonte não está em quarentena.</summary>
    public string? QuarantineReason(string? source)
    {
        if (string.IsNullOrWhiteSpace(source)) return null;
        lock (_gate) return _quarantined.TryGetValue(source, out string? r) ? r : null;
    }

    /// <summary>Fontes em quarentena com o motivo, ordenadas pelo
    /// nome — a sinalização que a interface e o diagnóstico exibem:
    /// "nome (motivo)".</summary>
    public IReadOnlyList<string> QuarantineReport()
    {
        lock (_gate)
            return _quarantined
                .OrderBy(kv => kv.Key, StringComparer.Ordinal)
                .Select(kv => $"{kv.Key} ({kv.Value})")
                .ToList();
    }

    /// <summary>Tentativa explícita: reabilita UMA fonte (sai da
    /// quarentena e zera a contagem). Devolve true se ela estava em
    /// quarentena.</summary>
    public bool Retry(string? source)
    {
        if (string.IsNullOrWhiteSpace(source)) return false;
        lock (_gate)
        {
            _failures.Remove(source);
            return _quarantined.Remove(source);
        }
    }

    /// <summary>Reinício da coleta: reabilita todas as fontes e zera
    /// todas as contagens.</summary>
    public void RetryAll()
    {
        lock (_gate) { _quarantined.Clear(); _failures.Clear(); }
    }
}
