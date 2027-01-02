using System;
using System.Diagnostics;
using System.Linq;
using LibreHardwareMonitor.Hardware;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Serviço de sensores, fatia 3B (a FIAÇÃO NO APP): o contrato mínimo
/// de como o SensorMonitor passa a consumir o serviço leitor a cada
/// ciclo de coleta — detecção do serviço, escolha da fonte por ciclo
/// e queda honesta para a coleta local. Tudo em processo, com as três
/// costuras falsas (detecção, pipe e coleta local): nenhum SCM real,
/// nenhum pipe real, nenhum hardware, nenhum serviço Windows —
/// PC do Gabriel intocado. Desenho em
/// hidden_files/servico-sensores/MAPA.md (§2.1 e §2.2).
///
/// Contrato que esta guarda fixa (escolhas registradas no checkpoint):
/// - SensorMonitor ganha um construtor interno de costuras:
///   SensorMonitor(Func&lt;SensorServiceStatus&gt; detectServiceStatus,
///   Func&lt;TimeSpan, SensorBatch?&gt; readServiceBatch,
///   Func&lt;long, SensorBatch&gt; collectLocal). O construtor público
///   sem argumentos liga as costuras reais (detecção no SCM,
///   SensorPipeClient do pipe oficial, o CollectBatch local de hoje);
/// - o ciclo de coleta que Refresh/RefreshAsync passam a chamar é
///   internal SensorBatch CollectCycleBatch(long sequence): resolve
///   o estado pela costura de detecção A CADA ciclo (sem cache —
///   serviço que para ou volta no meio da sessão é visto no ciclo
///   seguinte); só com o serviço Running sonda o pipe, com timeout
///   curto (maior que zero, até 5 s); a fonte é a DecideSource da
///   fatia 1 sobre (estado, lote veio?);
/// - fonte Service ⇒ o ciclo devolve o lote do serviço INTOCADO
///   (a mesma instância, com a sequência do serviço — sem re-carimbo
///   e sem completar com leitura local) e NÃO roda a coleta local;
///   qualquer outro caso (Stopped, NotInstalled ou pipe mudo) ⇒ o
///   ciclo devolve exatamente collectLocal(sequence), byte a byte
///   como hoje, e NÃO sonda o pipe quando o serviço não está rodando;
/// - um ciclo usa UMA fonte só: nunca um lote misto;
/// - internal bool ServiceFeeding diz se o último ciclo foi
///   alimentado pelo serviço (nasce false) e é o que
///   DiagnoseCpuSensors() passa à sobrecarga v2 de Diagnose: com o
///   serviço alimentando, o diagnóstico é None mesmo sem temperatura
///   local, sem elevação e sem PawnIO local;
/// - ApplyBatch é promovida de private a internal (mesma assinatura
///   e comportamento) para esta guarda provar a ponta inteira:
///   ciclo → aplicação → Rows/CpuTemperature.
/// </summary>
public sealed class ServicoSensoresFiacaoGuardTests
{
    // Costuras falsas em processo: detecção com estado programável,
    // pipe que devolve lote (ou silêncio) e coleta local marcante.
    // Os contadores provam quem foi consultado em cada ciclo.
    private sealed class Costuras
    {
        public SensorServiceStatus Status = SensorServiceStatus.NotInstalled;
        public bool ServicoTemLote = true;
        public float? TemperaturaDoServico = 65.5f;
        public int Deteccoes;
        public int SondasDoPipe;
        public int ColetasLocais;
        public long UltimaSequenciaLocal = -1;
        public TimeSpan UltimoTimeout;
        public SensorBatch? UltimoLoteDoServico;
        public SensorBatch? UltimoLoteLocal;

        public SensorMonitor CriarMonitor() => new(
            detectServiceStatus: () =>
            {
                Deteccoes++;
                return Status;
            },
            readServiceBatch: timeout =>
            {
                SondasDoPipe++;
                UltimoTimeout = timeout;
                UltimoLoteDoServico = ServicoTemLote ? LoteDoServico() : null;
                return UltimoLoteDoServico;
            },
            collectLocal: sequence =>
            {
                ColetasLocais++;
                UltimaSequenciaLocal = sequence;
                SensorBatch lote = LoteLocal(sequence);
                UltimoLoteLocal = lote;
                return lote;
            });

        // Lote do serviço: sequência PRÓPRIA (777), distinta de
        // qualquer sequência local — o ciclo não pode re-carimbar.
        private SensorBatch LoteDoServico() => new(
            sequence: 777, collectedAtTimestamp: Stopwatch.GetTimestamp(),
            readings: new[]
            {
                new SensorReading("/servico/cpu/temperature/0", "CPU do servico", "Temperatura",
                    "CPU Package", SensorType.Temperature, HardwareType.Cpu, TemperaturaDoServico, 40f, 82f),
                new SensorReading("/servico/cpu/power/0", "CPU do servico", "Consumo",
                    "CPU Package", SensorType.Power, HardwareType.Cpu, 88.5f, null, null),
                new SensorReading("/servico/gpu/temperature/0", "GPU do servico", "Temperatura",
                    "GPU Core", SensorType.Temperature, HardwareType.GpuNvidia, 54f, 35f, 71f),
            },
            groups: new[]
            {
                new SensorGroupReading("CPU do servico", new float?[] { TemperaturaDoServico, 88.5f }),
                new SensorGroupReading("GPU do servico", new float?[] { 54f }),
            });

        // Lote local marcante: ids e valores que nenhum lote do
        // serviço tem — mistura apareceria na hora.
        private static SensorBatch LoteLocal(long sequence) => new(
            sequence: sequence, collectedAtTimestamp: Stopwatch.GetTimestamp(),
            readings: new[]
            {
                new SensorReading("/local/cpu/temperature/0", "CPU local", "Temperatura",
                    "CPU Package", SensorType.Temperature, HardwareType.Cpu, 41f, 30f, 60f),
                new SensorReading("/local/gpu/temperature/0", "GPU local", "Temperatura",
                    "GPU Core", SensorType.Temperature, HardwareType.GpuNvidia, 47f, 33f, 66f),
            },
            groups: new[]
            {
                new SensorGroupReading("CPU local", new float?[] { 41f }),
                new SensorGroupReading("GPU local", new float?[] { 47f }),
            });
    }

    // 1. Serviço AUSENTE no SCM ⇒ NotInstalled ⇒ fonte Local: o ciclo
    //    devolve a coleta local, nem sonda o pipe (pipe de outro
    //    processo não se passa pela fonte) e o monitor não está sendo
    //    alimentado pelo serviço.
    [Fact]
    public void EstadoAusente_CicloColetaLocalSemSondarPipe()
    {
        var costuras = new Costuras { Status = SensorServiceStatus.NotInstalled };
        using var monitor = costuras.CriarMonitor();

        SensorBatch lote = monitor.CollectCycleBatch(sequence: 5);

        Assert.Same(costuras.UltimoLoteLocal, lote);
        Assert.Equal(5, lote.Sequence);
        Assert.Equal(5, costuras.UltimaSequenciaLocal);
        Assert.Equal(1, costuras.Deteccoes);
        Assert.Equal(0, costuras.SondasDoPipe);
        Assert.Equal(1, costuras.ColetasLocais);
        Assert.False(monitor.ServiceFeeding);

        monitor.ApplyBatch(lote);
        Assert.Equal(41f, monitor.CpuTemperature);
        Assert.Equal(2, monitor.Rows.Count);
        Assert.DoesNotContain(monitor.Rows, r => r.Id.StartsWith("/servico/", StringComparison.Ordinal));
    }

    // 1. Serviço presente mas PARADO ⇒ Stopped ⇒ fonte Local, com a
    //    mesma queda honesta do ausente: local direto, sem sonda.
    [Fact]
    public void EstadoParado_CicloColetaLocalSemSondarPipe()
    {
        var costuras = new Costuras { Status = SensorServiceStatus.Stopped };
        using var monitor = costuras.CriarMonitor();

        SensorBatch lote = monitor.CollectCycleBatch(sequence: 6);

        Assert.Same(costuras.UltimoLoteLocal, lote);
        Assert.Equal(0, costuras.SondasDoPipe);
        Assert.Equal(1, costuras.ColetasLocais);
        Assert.False(monitor.ServiceFeeding);

        monitor.ApplyBatch(lote);
        Assert.Equal(41f, monitor.CpuTemperature);
        Assert.DoesNotContain(monitor.Rows, r => r.Id.StartsWith("/servico/", StringComparison.Ordinal));
    }

    // 2. Serviço RODANDO + pipe respondendo com lote ⇒ o lote do
    //    ciclo é o do SERVIÇO, intacto (mesma instância, sequência do
    //    serviço preservada), a coleta local nem roda, e o que se
    //    aplica nas linhas é só o serviço: CPU presente pelo serviço
    //    ⇒ diagnóstico None.
    [Fact]
    public void EstadoRodandoComLote_CicloUsaLoteDoServicoIntacto()
    {
        var costuras = new Costuras { Status = SensorServiceStatus.Running };
        using var monitor = costuras.CriarMonitor();

        SensorBatch lote = monitor.CollectCycleBatch(sequence: 3);

        Assert.Same(costuras.UltimoLoteDoServico, lote);
        Assert.Equal(777, lote.Sequence);
        Assert.Equal(costuras.UltimoLoteDoServico!.Readings, lote.Readings);
        Assert.Equal(1, costuras.SondasDoPipe);
        Assert.True(costuras.UltimoTimeout > TimeSpan.Zero
                    && costuras.UltimoTimeout <= TimeSpan.FromSeconds(5),
            $"sonda do pipe sem timeout curto: {costuras.UltimoTimeout}");
        Assert.Equal(0, costuras.ColetasLocais);
        Assert.True(monitor.ServiceFeeding);

        monitor.ApplyBatch(lote);
        Assert.Equal(3, monitor.Rows.Count);
        Assert.Contains(monitor.Rows, r => r.Id == "/servico/cpu/temperature/0");
        Assert.DoesNotContain(monitor.Rows, r => r.Id.StartsWith("/local/", StringComparison.Ordinal));
        Assert.Equal(65.5f, monitor.CpuTemperature);
        Assert.Equal(SensorMonitor.CpuSensorProblem.None, monitor.DiagnoseCpuSensors());
    }

    // 2 (a ligação com o diagnóstico v2). Serviço alimentando o ciclo
    //    mas o lote sem valor de temperatura da CPU: a temperatura
    //    local segue null e, pela regra v1, o diagnóstico seria um
    //    problema (NotElevated/PawnIOMissing/ReadFailed conforme a
    //    máquina) — com a fiação certa, DiagnoseCpuSensors recebe
    //    serviceFeeding: true e devolve None, sem depender de
    //    elevação nem do PawnIO local.
    [Fact]
    public void EstadoRodandoAlimentando_DiagnosticoNoneMesmoSemTemperatura()
    {
        var costuras = new Costuras
        {
            Status = SensorServiceStatus.Running,
            TemperaturaDoServico = null,
        };
        using var monitor = costuras.CriarMonitor();

        SensorBatch lote = monitor.CollectCycleBatch(sequence: 4);
        monitor.ApplyBatch(lote);

        Assert.True(monitor.ServiceFeeding);
        Assert.Null(monitor.CpuTemperature);
        Assert.Equal(SensorMonitor.CpuSensorProblem.None, monitor.DiagnoseCpuSensors());
    }

    // 3. Serviço rodando mas pipe MUDO (sem lote dentro do prazo) ⇒
    //    queda honesta: o ciclo é a coleta local de hoje, o monitor
    //    não está sendo alimentado pelo serviço e nada do serviço
    //    entra nas linhas.
    [Fact]
    public void EstadoRodandoPipeMudo_CicloCaiParaLocal()
    {
        var costuras = new Costuras
        {
            Status = SensorServiceStatus.Running,
            ServicoTemLote = false,
        };
        using var monitor = costuras.CriarMonitor();

        SensorBatch lote = monitor.CollectCycleBatch(sequence: 9);

        Assert.Same(costuras.UltimoLoteLocal, lote);
        Assert.Equal(1, costuras.SondasDoPipe);
        Assert.Equal(1, costuras.ColetasLocais);
        Assert.False(monitor.ServiceFeeding);

        monitor.ApplyBatch(lote);
        Assert.Equal(41f, monitor.CpuTemperature);
        Assert.DoesNotContain(monitor.Rows, r => r.Id.StartsWith("/servico/", StringComparison.Ordinal));
    }

    // 4. Troca de fonte entre ciclos NÃO mistura lotes: cada ciclo
    //    devolve exatamente o lote de UMA fonte (a instância dela,
    //    com as leituras dela e só dela), a detecção é resolvida de
    //    novo a cada ciclo e o ServiceFeeding acompanha a fonte do
    //    ciclo — serviço → parado → rodando sem lote → rodando com
    //    lote, e a temperatura aplicada segue a fonte de cada ciclo.
    [Fact]
    public void TrocaDeFonteEntreCiclos_CadaCicloUmaFonteSo()
    {
        var costuras = new Costuras { Status = SensorServiceStatus.Running };
        using var monitor = costuras.CriarMonitor();

        // Ciclo 1: serviço alimentando.
        SensorBatch ciclo1 = monitor.CollectCycleBatch(sequence: 1);
        Assert.Same(costuras.UltimoLoteDoServico, ciclo1);
        Assert.True(monitor.ServiceFeeding);
        monitor.ApplyBatch(ciclo1);
        Assert.Equal(65.5f, monitor.CpuTemperature);

        // Ciclo 2: serviço parou — detecção nova vê Stopped e o ciclo
        // é local puro, sem sonda e sem pedaço do lote anterior.
        costuras.Status = SensorServiceStatus.Stopped;
        SensorBatch ciclo2 = monitor.CollectCycleBatch(sequence: 2);
        Assert.Same(costuras.UltimoLoteLocal, ciclo2);
        Assert.Equal(costuras.UltimoLoteLocal!.Readings, ciclo2.Readings);
        Assert.False(monitor.ServiceFeeding);
        monitor.ApplyBatch(ciclo2);
        Assert.Equal(41f, monitor.CpuTemperature);

        // Ciclo 3: serviço voltou, mas o pipe está mudo — local de
        // novo, ainda sem mistura.
        costuras.Status = SensorServiceStatus.Running;
        costuras.ServicoTemLote = false;
        SensorBatch ciclo3 = monitor.CollectCycleBatch(sequence: 3);
        Assert.Same(costuras.UltimoLoteLocal, ciclo3);
        Assert.False(monitor.ServiceFeeding);
        monitor.ApplyBatch(ciclo3);
        Assert.Equal(41f, monitor.CpuTemperature);

        // Ciclo 4: serviço alimentando de novo — lote do serviço
        // intacto outra vez, temperatura volta a ser a dele.
        costuras.ServicoTemLote = true;
        SensorBatch ciclo4 = monitor.CollectCycleBatch(sequence: 4);
        Assert.Same(costuras.UltimoLoteDoServico, ciclo4);
        Assert.Equal(777, ciclo4.Sequence);
        Assert.True(monitor.ServiceFeeding);
        monitor.ApplyBatch(ciclo4);
        Assert.Equal(65.5f, monitor.CpuTemperature);

        // A detecção foi consultada em TODOS os ciclos (sem cache) e
        // o pipe só foi sondado com o serviço rodando (ciclos 1, 3, 4).
        Assert.Equal(4, costuras.Deteccoes);
        Assert.Equal(3, costuras.SondasDoPipe);
        Assert.Equal(2, costuras.ColetasLocais);
    }

    // Estado inicial honesto: antes de qualquer ciclo, nem o monitor
    // das costuras nem o monitor padrão (costuras reais) estão sendo
    // alimentados pelo serviço.
    [Fact]
    public void MonitorNovo_AindaNaoAlimentadoPeloServico()
    {
        var costuras = new Costuras();
        using var monitor = costuras.CriarMonitor();
        Assert.False(monitor.ServiceFeeding);

        using var padrao = new SensorMonitor();
        Assert.False(padrao.ServiceFeeding);
    }
}
