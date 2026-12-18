using LibreHardwareMonitor.Hardware;

namespace ResetExplode;

/// <summary>Leitura crua de um sensor dentro de um lote (O-1, passo 1):
/// valor como veio da coleta, sem formatação e sem tocar em SensorRow.
/// A aplicação na UI (passo seguinte) é quem chama SensorRow.Update
/// com o carimbo da COLETA, não o da aplicação.</summary>
internal sealed record SensorReading(
    string Id, string Hardware, string Category, string Name,
    SensorType Type, HardwareType HardwareType,
    float? Value, float? Min, float? Max);

/// <summary>Valores de um grupo de hardware no lote, na ordem de
/// enumeração: servem à impressão digital de congelamento
/// (SensorFreshness.Fingerprint) sem depender das linhas da UI.</summary>
internal sealed record SensorGroupReading(
    string Hardware, IReadOnlyList<float?> Values);

/// <summary>Lote imutável de uma coleta de sensores (O-1, passo 1):
/// a coleta em segundo plano produz o lote; a thread da janela só
/// aplica. Cópias defensivas na construção: quem coletou não pode
/// mudar o lote depois de pronto, e a ordem das leituras é a ordem
/// de enumeração da coleta.</summary>
internal sealed class SensorBatch
{
    public SensorBatch(long sequence, long collectedAtTimestamp,
                       IEnumerable<SensorReading> readings,
                       IEnumerable<SensorGroupReading> groups)
    {
        Sequence = sequence;
        CollectedAtTimestamp = collectedAtTimestamp;
        Readings = (readings ?? Enumerable.Empty<SensorReading>()).ToArray();
        Groups = (groups ?? Enumerable.Empty<SensorGroupReading>())
            .Select(g => new SensorGroupReading(
                g.Hardware,
                (g.Values ?? Enumerable.Empty<float?>()).ToArray()))
            .ToArray();
    }

    /// <summary>Sequência monotônica da coleta (1, 2, 3...).</summary>
    public long Sequence { get; }

    /// <summary>Carimbo monotônico (Stopwatch) do instante da coleta.</summary>
    public long CollectedAtTimestamp { get; }

    public IReadOnlyList<SensorReading> Readings { get; }
    public IReadOnlyList<SensorGroupReading> Groups { get; }
}

/// <summary>Guarda pura do ciclo coleta→aplicação (O-1, passo 1):
/// uma coleta por vez (tick novo não empilha coleta atrasada) e
/// lote vencido nunca é aplicado — sequência já aplicada ou carimbo
/// de coleta anterior ao último aplicado significam lote fora de
/// ordem, que é descartado, nunca aplicado por cima do mais novo.
/// Sem relógio nem thread aqui: quem chama passa os carimbos.</summary>
internal sealed class SensorBatchGate
{
    private bool _inFlight;
    private long _nextSequence;
    private long _lastAppliedSequence;
    private long _lastAppliedCollectedAt;

    /// <summary>Começa uma coleta e devolve a sequência dela;
    /// false (e sequência 0) se já há coleta em voo.</summary>
    public bool TryBegin(out long sequence)
    {
        if (_inFlight) { sequence = 0; return false; }
        _inFlight = true;
        sequence = ++_nextSequence;
        return true;
    }

    /// <summary>Encerra a coleta em voo (aplicada, descartada ou
    /// abandonada no fechamento): libera a próxima. Sem coleta em
    /// voo, não faz nada.</summary>
    public void EndCollection() => _inFlight = false;

    public bool InFlight => _inFlight;
    public long LastAppliedSequence => _lastAppliedSequence;

    /// <summary>O lote pode ser aplicado? Exige carimbo de coleta
    /// válido, sequência depois da última aplicada e coleta não
    /// anterior à última aplicada (fora de ordem é vencido).</summary>
    public bool ShouldApply(SensorBatch? batch) =>
        batch is not null
        && batch.CollectedAtTimestamp > 0
        && batch.Sequence > _lastAppliedSequence
        && batch.CollectedAtTimestamp >= _lastAppliedCollectedAt;

    /// <summary>Marca o lote como aplicado; false se ele era
    /// vencido (nesse caso nada muda).</summary>
    public bool MarkApplied(SensorBatch? batch)
    {
        if (!ShouldApply(batch)) return false;
        _lastAppliedSequence = batch!.Sequence;
        _lastAppliedCollectedAt = batch.CollectedAtTimestamp;
        return true;
    }
}
