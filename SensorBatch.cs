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
/// lote vencido nunca é aplicado — dentro da fonte dele, lote mais
/// velho que o último aplicado é descartado, nunca aplicado por
/// cima do mais novo. Sem relógio nem thread aqui: quem chama
/// passa os carimbos.
///
/// Fatia 3B (serviço de sensores): a régua de "último aplicado"
/// mora POR FONTE (Local e Service têm faixas próprias). A
/// sequência é carimbo do PRODUTOR: a do serviço é contagem do
/// processo dele, incomparável com a local — comparar as duas
/// travaria a fonte nova para sempre (a sequência dela pode ser
/// menor que a última local, e vice-versa). Quem atravessa a
/// fronteira comparável é o carimbo de coleta: Stopwatch/QPC é
/// relógio do SISTEMA, o mesmo valor nos dois processos (MAPA
/// §1.2). Por isso "vencido" se julga assim, dentro de cada
/// faixa: carimbo de coleta ANTERIOR ao último aplicado da mesma
/// fonte é vencido; no MESMO carimbo, só sequência maior aplica
/// (a régua original da fonte local, onde sequência e carimbo
/// andam juntos). Efeito colateral honesto: se o serviço
/// reinicia e a sequência dele recomeça do zero, os lotes novos
/// têm carimbo novo — são frescos, não vencidos, e aplicam.
/// As sobrecargas sem fonte são a faixa Local (o comportamento
/// de antes da fatia, intacto).</summary>
internal sealed class SensorBatchGate
{
    private bool _inFlight;
    private long _nextSequence;
    private long _lastAppliedLocalSequence;
    private long _lastAppliedLocalCollectedAt;
    private long _lastAppliedServiceSequence;
    private long _lastAppliedServiceCollectedAt;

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

    /// <summary>Última sequência aplicada da fonte LOCAL (a faixa
    /// histórica desta guarda; a do serviço mora na faixa dela).</summary>
    public long LastAppliedSequence => _lastAppliedLocalSequence;

    private (long Sequence, long CollectedAt) LastApplied(SensorSource source) =>
        source == SensorSource.Service
            ? (_lastAppliedServiceSequence, _lastAppliedServiceCollectedAt)
            : (_lastAppliedLocalSequence, _lastAppliedLocalCollectedAt);

    /// <summary>O lote pode ser aplicado? (faixa Local).</summary>
    public bool ShouldApply(SensorBatch? batch) => ShouldApply(batch, SensorSource.Local);

    /// <summary>O lote pode ser aplicado NA FAIXA DA FONTE dele?
    /// Exige carimbo de coleta válido e o lote não ser vencido
    /// para aquela fonte: coleta anterior à última aplicada da
    /// mesma fonte é vencida; no mesmo instante de coleta, só
    /// sequência maior que a última aplicada da fonte aplica.</summary>
    public bool ShouldApply(SensorBatch? batch, SensorSource source)
    {
        if (batch is null || batch.CollectedAtTimestamp <= 0) return false;
        (long lastSequence, long lastCollectedAt) = LastApplied(source);
        if (batch.CollectedAtTimestamp != lastCollectedAt)
            return batch.CollectedAtTimestamp > lastCollectedAt;
        return batch.Sequence > lastSequence;
    }

    /// <summary>Marca o lote como aplicado (faixa Local); false
    /// se ele era vencido (nesse caso nada muda).</summary>
    public bool MarkApplied(SensorBatch? batch) => MarkApplied(batch, SensorSource.Local);

    /// <summary>Marca o lote como aplicado na faixa da fonte
    /// dele; false se ele era vencido (nesse caso nada muda).</summary>
    public bool MarkApplied(SensorBatch? batch, SensorSource source)
    {
        if (!ShouldApply(batch, source)) return false;
        if (source == SensorSource.Service)
        {
            _lastAppliedServiceSequence = batch!.Sequence;
            _lastAppliedServiceCollectedAt = batch.CollectedAtTimestamp;
        }
        else
        {
            _lastAppliedLocalSequence = batch!.Sequence;
            _lastAppliedLocalCollectedAt = batch.CollectedAtTimestamp;
        }
        return true;
    }
}
