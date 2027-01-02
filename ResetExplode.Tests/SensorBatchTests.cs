using LibreHardwareMonitor.Hardware;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>O-1 passo 1: lote imutável de coleta de sensores e a
/// guarda coleta→aplicação (reentrância e descarte de lote vencido).
/// A fiação no Refresh é o passo seguinte; aqui só o núcleo puro.
/// Fatia 3B do serviço de sensores: o portão ganhou faixas por
/// fonte (Local/Service) — os casos "Gate_*" sem fonte nomeada
/// exercem a faixa Local pelas sobrecargas históricas, com a
/// régua de vencido intacta (coleta anterior à última aplicada é
/// vencida; no mesmo instante, só sequência maior aplica).</summary>
public sealed class SensorBatchTests
{
    private static SensorReading Reading(string id, float? v = 42f) => new(
        id, "CPU", "Temperatura", "CPU Package",
        SensorType.Temperature, HardwareType.Cpu, v, null, null);

    private static SensorBatch Batch(SensorBatchGate gate, long collectedAt,
                                     params SensorReading[] readings)
    {
        Assert.True(gate.TryBegin(out long seq));
        gate.EndCollection();
        return new SensorBatch(seq, collectedAt, readings,
            new[] { new SensorGroupReading("CPU", readings.Select(r => r.Value).ToArray()) });
    }

    [Fact]
    public void Lote_PreservaOrdemECopiaDefensiva()
    {
        var fonte = new List<SensorReading> { Reading("a"), Reading("b"), Reading("c") };
        var lote = new SensorBatch(1, 100, fonte,
            new[] { new SensorGroupReading("CPU", new float?[] { 1f, 2f }) });
        fonte.Add(Reading("d"));
        fonte[0] = Reading("z");
        Assert.Equal(new[] { "a", "b", "c" }, lote.Readings.Select(r => r.Id));
        Assert.Equal(3, lote.Readings.Count);
        Assert.Equal(new float?[] { 1f, 2f }, lote.Groups[0].Values);
    }

    [Fact]
    public void Lote_NulosViramVazioENuncaQuebra()
    {
        var lote = new SensorBatch(1, 100, null!, null!);
        Assert.Empty(lote.Readings);
        Assert.Empty(lote.Groups);
        var grupo = new SensorBatch(1, 100, Array.Empty<SensorReading>(),
            new[] { new SensorGroupReading("CPU", null!) });
        Assert.Empty(grupo.Groups[0].Values);
    }

    [Fact]
    public void Gate_ReentranciaNaoEmpilhaColeta()
    {
        var gate = new SensorBatchGate();
        Assert.True(gate.TryBegin(out long s1));
        Assert.Equal(1, s1);
        Assert.True(gate.InFlight);
        Assert.False(gate.TryBegin(out long s2));
        Assert.Equal(0, s2);
        gate.EndCollection();
        Assert.False(gate.InFlight);
        Assert.True(gate.TryBegin(out long s3));
        Assert.Equal(2, s3);
        gate.EndCollection();
        // EndCollection sem coleta em voo é inofensivo.
        gate.EndCollection();
        Assert.True(gate.TryBegin(out _));
    }

    [Fact]
    public void Gate_LoteFrescoAplica_UmaUnicaVez()
    {
        var gate = new SensorBatchGate();
        var lote = Batch(gate, 100, Reading("a"));
        Assert.True(gate.ShouldApply(lote));
        Assert.True(gate.MarkApplied(lote));
        Assert.Equal(lote.Sequence, gate.LastAppliedSequence);
        // O mesmo lote de novo é vencido: não aplica por cima de si.
        Assert.False(gate.ShouldApply(lote));
        Assert.False(gate.MarkApplied(lote));
    }

    [Fact]
    public void Gate_LoteForaDeOrdemEDescartado()
    {
        var gate = new SensorBatchGate();
        var novo = Batch(gate, 200, Reading("a"));
        var velho = Batch(gate, 100, Reading("b"));
        Assert.True(gate.MarkApplied(novo));
        // Sequência maior mas coleta ANTERIOR à aplicada: vencido.
        Assert.False(gate.ShouldApply(velho));
        Assert.False(gate.MarkApplied(velho));
        Assert.Equal(novo.Sequence, gate.LastAppliedSequence);
    }

    [Fact]
    public void Gate_CarimboInvalidoENuloNuncaAplicam()
    {
        var gate = new SensorBatchGate();
        Assert.False(gate.ShouldApply(null));
        Assert.False(gate.MarkApplied(null));
        var semCarimbo = new SensorBatch(1, 0, new[] { Reading("a") },
            Array.Empty<SensorGroupReading>());
        Assert.False(gate.ShouldApply(semCarimbo));
        var negativo = new SensorBatch(1, -5, new[] { Reading("a") },
            Array.Empty<SensorGroupReading>());
        Assert.False(gate.ShouldApply(negativo));
        Assert.Equal(0, gate.LastAppliedSequence);
    }

    [Fact]
    public void Gate_MesmoInstanteDeColetaNaoEVencido()
    {
        // Dois lotes no mesmo timestamp monotônico (resolução do
        // relógio): o segundo, de sequência maior, segue válido —
        // só coleta estritamente anterior é fora de ordem.
        var gate = new SensorBatchGate();
        var a = Batch(gate, 100, Reading("a"));
        var b = Batch(gate, 100, Reading("b"));
        Assert.True(gate.MarkApplied(a));
        Assert.True(gate.MarkApplied(b));
    }

    [Fact]
    public void CleanValue_MesmaReguaDaLinha()
    {
        // A impressão digital do lote usa o valor limpo: tem de ser
        // exatamente a régua que SensorRow.Update aplica à linha.
        Assert.Null(SensorRow.CleanValue(SensorType.Temperature, 255f));
        Assert.Null(SensorRow.CleanValue(SensorType.Temperature, float.NaN));
        Assert.Null(SensorRow.CleanValue(SensorType.Temperature, 0f));
        Assert.Equal(42f, SensorRow.CleanValue(SensorType.Temperature, 42f));
        Assert.Equal(0f, SensorRow.CleanValue(SensorType.Load, 0f));
        Assert.Null(SensorRow.CleanValue(SensorType.Load, 101f));
        Assert.Null(SensorRow.CleanValue(SensorType.Power, 0f));
        Assert.Equal(-12f, SensorRow.CleanValue(SensorType.Voltage, -12f));
        Assert.Null(SensorRow.CleanValue(SensorType.Clock, null));
    }

    [Fact]
    public void Fiacao_ColetaForaDaUiEAplicacaoComCarimboDaColeta()
    {
        string raiz = GuardasContencaoTests.RaizPublica();
        string monitor = File.ReadAllText(Path.Combine(raiz, "SensorMonitor.cs"));
        string janela = File.ReadAllText(Path.Combine(raiz, "MainWindow.xaml.cs"));
        // Coleta em segundo plano produzindo lote, guarda contra
        // empilhar e descarte de vencido antes de aplicar.
        // PREMISSA ATUALIZADA na fatia 3B do serviço de sensores
        // (motivo registrado no checkpoint): o RefreshAsync coleta
        // pelo CICLO (CollectCycleBatch — a fonte serviço/local é
        // decidida por ciclo, e a coleta local de hardware é a
        // costura local do ciclo), o portão marca o lote aplicado
        // NA FAIXA DA FONTE dele (MarkApplied com a fonte — as
        // sequências das duas fontes são incomparáveis) e o
        // ApplyBatch é internal (a guarda da fiação prova a ponta
        // ciclo → aplicação). A vigia desta guarda segue a mesma:
        // coleta fora da UI, portão antes de aplicar e aplicação
        // com o carimbo da coleta.
        Assert.Contains("Task.Run(() => CollectCycleBatch(sequence))", monitor);
        Assert.Contains("_batchGate.TryBegin", monitor);
        Assert.Contains("_batchGate.MarkApplied(batch, source)", monitor);
        Assert.Contains("row.Update(r.Value, r.Min, r.Max, batch.CollectedAtTimestamp)", monitor);
        // A coleta não pode tocar nas linhas da UI.
        string coleta = monitor.Substring(monitor.IndexOf("private SensorBatch CollectBatch", StringComparison.Ordinal),
            monitor.IndexOf("internal void ApplyBatch", StringComparison.Ordinal) - monitor.IndexOf("private SensorBatch CollectBatch", StringComparison.Ordinal));
        Assert.DoesNotContain("Rows.Add", coleta);
        Assert.DoesNotContain(".Update(r.Value", coleta);
        // O temporizador aguarda a versão assíncrona; o Refresh
        // síncrono não é mais chamado pela janela.
        Assert.Contains("await _monitor.RefreshAsync()", janela);
        Assert.DoesNotContain("_monitor.Refresh();", janela);
    }
}
