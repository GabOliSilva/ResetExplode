using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using LibreHardwareMonitor.Hardware;

namespace ResetExplode;

/// <summary>Encapsula o LibreHardwareMonitorLib e mantém a lista de sensores atualizada.</summary>
public sealed class SensorMonitor : IDisposable
{
    private readonly Computer _computer;
    private readonly Dictionary<string, SensorRow> _index = new();
    // Impressão digital por hardware (nome): último valor do grupo e
    // quando ele mudou pela última vez (monotônico).
    private readonly Dictionary<string, (long Fingerprint, long ChangedAt, int Count)> _groups = new();
    private readonly object _gate = new();
    private volatile bool _open;
    private bool _disposed;

    // Serviço de sensores, fatia 3B (fiação): as três costuras da
    // FONTE de cada ciclo — detectar o estado do serviço, ler o
    // lote dele pelo pipe e coletar local. O construtor público
    // liga as costuras reais; o interno existe para os testes
    // trocarem as três por falsas, sem SCM, pipe nem hardware.
    private readonly Func<SensorServiceStatus> _detectServiceStatus;
    private readonly Func<TimeSpan, SensorBatch?> _readServiceBatch;
    private readonly Func<long, SensorBatch> _collectLocal;

    public ObservableCollection<SensorRow> Rows { get; } = new();
    public bool IsOpen => _open;

    /// <summary>O último ciclo de coleta foi alimentado pelo
    /// serviço de sensores? Nasce false e acompanha a fonte de
    /// CADA ciclo (serviço que para ou volta muda o valor no ciclo
    /// seguinte). É o serviceFeeding do diagnóstico v2: com o
    /// serviço alimentando, a CPU lê sem elevação local.</summary>
    internal bool ServiceFeeding { get; private set; }

    public SensorMonitor()
    {
        _computer = CreateComputer();
        _detectServiceStatus = DetectServiceStatusViaScm;
        _readServiceBatch = ReadServiceBatchViaPipe;
        _collectLocal = CollectBatch;
    }

    /// <summary>Construtor de costuras (testes): recebe as três
    /// pontas da fonte — detecção do serviço, leitura do lote do
    /// serviço e coleta local — e não toca em SCM, pipe nem
    /// hardware por conta própria.</summary>
    internal SensorMonitor(
        Func<SensorServiceStatus> detectServiceStatus,
        Func<TimeSpan, SensorBatch?> readServiceBatch,
        Func<long, SensorBatch> collectLocal)
    {
        _computer = CreateComputer();
        _detectServiceStatus = detectServiceStatus
            ?? throw new ArgumentNullException(nameof(detectServiceStatus));
        _readServiceBatch = readServiceBatch
            ?? throw new ArgumentNullException(nameof(readServiceBatch));
        _collectLocal = collectLocal
            ?? throw new ArgumentNullException(nameof(collectLocal));
    }

    /// <summary>Fábrica do monitor do SERVIÇO leitor (fatia 3C-F1):
    /// o monitor que roda dentro do serviço coleta SEMPRE local —
    /// a detecção é forçada para NotInstalled e a leitura de pipe
    /// é forçada para null, então a DecideSource de cada ciclo cai
    /// para Local e quem coleta é o CollectBatch desta própria
    /// instância (a autorreferência tardia é o único lugar que
    /// alcança o método privado). Sem o forçado, o monitor do
    /// serviço detectaria o PRÓPRIO serviço rodando e leria o
    /// próprio pipe — um laço de realimentação.</summary>
    internal static SensorMonitor CreateForServiceHost()
    {
        SensorMonitor? self = null;
        var monitor = new SensorMonitor(
            detectServiceStatus: () => SensorServiceStatus.NotInstalled,
            readServiceBatch: _ => null,
            collectLocal: sequence => self!.CollectBatch(sequence));
        self = monitor;
        return monitor;
    }

    private static Computer CreateComputer() => new()
    {
        IsCpuEnabled = true,
        IsGpuEnabled = true,
        IsMemoryEnabled = true,
        IsMotherboardEnabled = true,
        IsStorageEnabled = true,
        IsNetworkEnabled = true,
        IsControllerEnabled = true
    };

    /// <summary>Detecta o hardware (leva de 0,5 a alguns segundos) fora da thread da janela. Até terminar, Refresh não faz nada.</summary>
    public Task OpenAsync() => Task.Run(() =>
    {
        // Reinicio da coleta: fontes em quarentena ganham nova chance.
        _quarantine.RetryAll();
        _computer.Open();
        lock (_gate)
        {
            // Fechar durante a detecção não pode deixar o driver aberto:
            // se já houve Dispose, fecha na hora em vez de marcar aberto.
            if (_disposed) { _computer.Close(); return; }
            _open = true;
        }
    });

    // O-1: contador de Refresh para a cadência dos grupos lentos.
    private long _refreshTick;

    /// <summary>Grupos cuja leitura é a mais lenta do LibreHardwareMonitor
    /// (SMART de disco e adaptadores de rede) e cujo dado muda devagar.</summary>
    internal static bool IsSlowGroup(HardwareType type) =>
        type is HardwareType.Storage or HardwareType.Network;

    /// <summary>Regra pura da cadência: grupo rápido atualiza em todo
    /// Refresh (1 s); grupo lento, no primeiro Refresh e a cada 5 —
    /// a janela de frescor dele (SensorFreshness.SlowMaxReadingAge)
    /// cobre o intervalo com folga, então nada vira "sem leitura".</summary>
    internal static bool ShouldUpdateOnTick(HardwareType type, long tick) =>
        !IsSlowGroup(type) || tick <= 0 || tick % 5 == 0;

    // O-1 passo 2: coleta e aplicação separadas. A coleta (hw.Update
    // e a leitura dos sensores) produz um lote imutável e pode rodar
    // em segundo plano; a aplicação toca Rows/_index/_groups e roda
    // na thread de quem chama RefreshAsync (a janela), com o carimbo
    // da COLETA nas linhas — lote vencido é descartado pela guarda.
    private readonly SensorBatchGate _batchGate = new();

    // MF-QUARENTENA-FONTE: hardware que falha seguidamente no Update
    // entra em quarentena e para de ser tentado a cada Refresh; sem
    // isso, um hardware quebrado custava uma excecao por segundo para
    // sempre. Reabilitacao so por tentativa explicita
    // (RetryQuarantinedSources) ou pelo reinicio da coleta (OpenAsync).
    private readonly SourceQuarantine _quarantine = new();

    /// <summary>Fontes em quarentena com o motivo, no formato
    /// "nome (codigo da falha)" — a sinalizacao para a interface e
    /// para o diagnostico.</summary>
    public IReadOnlyList<string> QuarantinedSources => _quarantine.QuarantineReport();

    /// <summary>Tentativa explicita: reabilita as fontes em
    /// quarentena para serem tentadas no proximo Refresh.</summary>
    public void RetryQuarantinedSources() => _quarantine.RetryAll();

    /// <summary>Refresh síncrono (compatibilidade): roda um ciclo
    /// de coleta (fonte decidida na hora, CollectCycleBatch) e
    /// aplica na thread de quem chama, como sempre foi.</summary>
    public void Refresh()
    {
        if (!_open) return;
        ApplyBatch(CollectCycleBatch(sequence: 0));
        _snapshot = TakeCpuSnapshot(Rows, Stopwatch.GetTimestamp());
    }

    /// <summary>Refresh com a coleta em segundo plano: devolve true
    /// se um lote novo foi aplicado; false se o monitor está fechado,
    /// se já há coleta em voo (o tick não empilha coleta atrasada)
    /// ou se o lote chegou vencido NA FAIXA DA FONTE dele (o portão
    /// julga cada fonte pela régua dela — fatia 3B). Falha geral da
    /// coleta (nenhum hardware atualizou) lança, como no Refresh
    /// síncrono.</summary>
    public async Task<bool> RefreshAsync()
    {
        if (!_open) return false;
        if (!_batchGate.TryBegin(out long sequence)) return false;
        try
        {
            SensorBatch batch = await Task.Run(() => CollectCycleBatch(sequence));
            if (_disposed) return false;
            SensorSource source = ServiceFeeding ? SensorSource.Service : SensorSource.Local;
            if (!_batchGate.MarkApplied(batch, source)) return false;
            ApplyBatch(batch);
            _snapshot = TakeCpuSnapshot(Rows, Stopwatch.GetTimestamp());
            return true;
        }
        finally { _batchGate.EndCollection(); }
    }

    /// <summary>Prazo curto da sonda do pipe: o serviço que está
    /// rodando responde de imediato; o prazo só é gasto inteiro
    /// quando o serviço consta rodando mas o pipe está mudo — e
    /// mesmo assim o ciclo cai para o local, nunca trava a coleta
    /// (a guarda da fatia aceita qualquer valor em (0, 5 s]).</summary>
    private static readonly TimeSpan ServicePipeTimeout = TimeSpan.FromMilliseconds(500);

    /// <summary>
    /// Um ciclo de coleta com a fonte decidida NA HORA (desenho em
    /// servico-sensores/MAPA.md §2.1/§2.2): resolve o estado do
    /// serviço pela costura de detecção A CADA ciclo (sem cache —
    /// serviço que para ou volta no meio da sessão é visto no
    /// ciclo seguinte); só com o serviço Running sonda o pipe
    /// (anti-pipe-squatting do desenho: pipe de outro processo não
    /// se passa pela fonte, e serviço parado não custa sonda), com
    /// o prazo curto; a fonte é a DecideSource da fatia 1 sobre
    /// (estado, lote veio?). Fonte Service ⇒ devolve o lote do
    /// serviço INTOCADO — a mesma instância, com a sequência e o
    /// carimbo do processo do serviço, sem re-carimbo e sem
    /// completar com leitura local — e a coleta local nem roda.
    /// Qualquer outro caso (Stopped, NotInstalled ou pipe mudo) ⇒
    /// devolve exatamente a coleta local, byte a byte como hoje.
    /// Um ciclo usa UMA fonte só: nunca um lote misto.
    /// </summary>
    internal SensorBatch CollectCycleBatch(long sequence)
    {
        SensorServiceStatus status = _detectServiceStatus();
        SensorBatch? serviceBatch = null;
        if (status == SensorServiceStatus.Running)
            serviceBatch = _readServiceBatch(ServicePipeTimeout);
        if (SensorServiceRules.DecideSource(status, serviceBatch is not null) == SensorSource.Service)
        {
            ServiceFeeding = true;
            return serviceBatch!;
        }
        ServiceFeeding = false;
        return _collectLocal(sequence);
    }

    /// <summary>Coleta pura de hardware: NÃO toca Rows, _index nem
    /// _groups — só lê o LibreHardwareMonitor e monta o lote.</summary>
    private SensorBatch CollectBatch(long sequence)
    {
        // MF-SENSOR-CLOSE: a coleta inteira roda sob o _gate, o mesmo
        // cadeado do Dispose. Sem isso, o Close() do Dispose concorria
        // com um hw.Update() em voo da coleta em segundo plano
        // (RefreshAsync usa Task.Run) ao fechar a janela. Com o cadeado,
        // fechar espera a coleta em voo terminar — ela é limitada a um
        // ciclo de Update por hardware — e coleta que começa depois do
        // Dispose devolve lote vazio em vez de tocar hardware fechado.
        lock (_gate)
        {
        if (_disposed)
            return new SensorBatch(sequence, Stopwatch.GetTimestamp(),
                Array.Empty<SensorReading>(), Array.Empty<SensorGroupReading>());
        long tick = _refreshTick++;
        int total = 0, updated = 0;
        Exception? lastError = null;
        var readings = new List<SensorReading>();
        var groups = new List<SensorGroupReading>();
        foreach (var hw in _computer.Hardware)
        {
            if (!ShouldUpdateOnTick(hw.HardwareType, tick)) continue;
            // MF-QUARENTENA-FONTE: fonte em quarentena nem e tentada
            // (e nao conta no total: a ausencia dela e conhecida, nao
            // e falha nova da coleta).
            if (_quarantine.IsQuarantined(hw.Name)) continue;
            total++;
            // Um hardware que lança no Update não pode cegar os demais
            // (nem abortar o stress com a CPU lendo normalmente).
            try { CollectWalk(hw, readings, groups); updated++; _quarantine.RecordSuccess(hw.Name); }
            catch (Exception ex)
            {
                lastError = ex;
                if (_quarantine.RecordFailure(hw.Name, ex.GetType().Name))
                    AppLog.Warn("sensores",
                        $"Fonte de sensores em quarentena: {hw.Name} ({ex.GetType().Name}); ela para de ser tentada ate nova tentativa explicita ou reinicio da coleta.", ex);
                else
                    AppLog.WarnOnce("sensores",
                        $"Falha ao atualizar o hardware {hw.Name}; os demais seguem.", ex);
            }
        }
        // Falha geral só quando nenhum hardware atualizou: aí a
        // supervisão trata temperatura como ausência, como antes.
        if (total > 0 && updated == 0 && lastError != null)
            throw new InvalidOperationException(
                "Nenhum hardware de sensores atualizou.", lastError);
        return new SensorBatch(sequence, Stopwatch.GetTimestamp(), readings, groups);
        }
    }

    private static void CollectWalk(IHardware hw, List<SensorReading> readings,
                             List<SensorGroupReading> groups)
    {
        hw.Update();
        var values = new List<float?>();
        foreach (var s in hw.Sensors)
        {
            readings.Add(new SensorReading(
                s.Identifier.ToString(), hw.Name,
                SensorRow.CategoryName(s.SensorType), s.Name,
                s.SensorType, hw.HardwareType, s.Value, s.Min, s.Max));
            // Impressão digital sobre o valor LIMPO, igual ao que a
            // linha guarda (RawValue): a régua é a do SensorRow.
            values.Add(SensorRow.CleanValue(s.SensorType, s.Value));
        }
        groups.Add(new SensorGroupReading(hw.Name, values));
        foreach (var sub in hw.SubHardware)
        {
            try { CollectWalk(sub, readings, groups); }
            catch (Exception ex)
            {
                AppLog.WarnOnce("sensores",
                    $"Falha ao atualizar o sub-hardware {sub.Name}; os demais seguem.", ex);
            }
        }
    }

    // Fonte do último lote APLICADO (fatia 3B): é a régua da
    // troca de fonte na aplicação — ver ApplyBatch.
    private SensorSource? _lastAppliedSource;

    /// <summary>Aplica o lote nas linhas e nos grupos: cria a linha
    /// que falta, atualiza com o carimbo da COLETA e recalcula a
    /// impressão digital de cada grupo. Roda na thread da janela.
    /// Promovida a internal na fatia 3B (mesma assinatura e
    /// comportamento) para a guarda da fiação provar a ponta
    /// inteira ciclo → aplicação → linhas.
    ///
    /// Troca de fonte não mistura lotes NO ESTADO APLICADO: quando
    /// o lote que chega é de outra fonte que o último aplicado, o
    /// estado da fonte anterior é zerado antes de aplicar (linhas,
    /// índice, grupos e o retrato da CPU) — a leitura exibida passa
    /// a ser só da fonte do ciclo, sem linha velha da outra fonte
    /// vencendo a seleção por ainda estar "fresca". No caminho
    /// real as duas fontes produzem os MESMOS identificadores (o
    /// serviço hospeda a mesma pilha de leitura), então a troca é
    /// um reinício raro e honesto do painel, nunca uma mistura;
    /// sem troca de fonte, nada muda — a aplicação segue
    /// incremental como sempre foi.</summary>
    internal void ApplyBatch(SensorBatch batch)
    {
        SensorSource batchSource = ServiceFeeding ? SensorSource.Service : SensorSource.Local;
        if (_lastAppliedSource is { } appliedSource && appliedSource != batchSource)
        {
            _index.Clear();
            Rows.Clear();
            _groups.Clear();
            _snapshot = null;
        }
        _lastAppliedSource = batchSource;
        foreach (var r in batch.Readings)
        {
            if (!_index.TryGetValue(r.Id, out var row))
            {
                row = new SensorRow
                {
                    Id = r.Id,
                    Hardware = r.Hardware,
                    Category = r.Category,
                    Name = r.Name,
                    Type = r.Type,
                    HardwareType = r.HardwareType
                };
                _index[r.Id] = row;
                Rows.Add(row);
            }
            row.Update(r.Value, r.Min, r.Max, batch.CollectedAtTimestamp);
        }
        // Rodízio de 2026-12-23, defeito 3: sensores gêmeos (mesmo
        // hardware/tipo/nome, identificadores distintos — os vários
        // "D3D Video Encode" da GPU) ganham ordinal de instância
        // para a tela não repetir o nome puro em cartões vizinhos.
        SensorRow.ApplyInstanceOrdinals(Rows);
        foreach (var g in batch.Groups)
        {
            long fingerprint = SensorFreshness.Fingerprint(g.Values);
            if (!_groups.TryGetValue(g.Hardware, out var group) ||
                group.Fingerprint != fingerprint)
                _groups[g.Hardware] = (fingerprint, batch.CollectedAtTimestamp, g.Values.Count);
            else
                _groups[g.Hardware] = (fingerprint, group.ChangedAt, g.Values.Count);
        }
    }

    // ---- snapshot dos agregados da CPU por Refresh (O-2) ----

    private CpuSnapshot? _snapshot;

    /// <summary>Linhas que fornecem os agregados da CPU num Refresh:
    /// temperatura principal, carga total, consumo do pacote e o nome
    /// do hardware da CPU. Guardar as linhas (e não os valores) mantém
    /// a regra de frescor viva: linha que para de atualizar expira na
    /// leitura do snapshot, igual à seleção ao vivo.</summary>
    internal sealed record CpuSnapshot(
        SensorRow? TempRow, SensorRow? LoadRow, SensorRow? PowerRow,
        string? CpuHardware);

    /// <summary>Regra pura: seleciona as linhas dos agregados uma
    /// única vez, com os mesmos critérios dos getters ao vivo.</summary>
    internal static CpuSnapshot TakeCpuSnapshot(
        IEnumerable<SensorRow> rows, long nowTimestamp)
    {
        var list = rows as IReadOnlyCollection<SensorRow> ?? rows.ToList();
        return new CpuSnapshot(
            SelectCpuTemperatureRow(list, nowTimestamp),
            list.FirstOrDefault(r => r.HardwareType == HardwareType.Cpu
                                  && r.Type == SensorType.Load
                                  && r.Name == "CPU Total"
                                  && r.IsFresh(nowTimestamp)),
            list.FirstOrDefault(r => r.HardwareType == HardwareType.Cpu
                                  && r.Type == SensorType.Power
                                  && r.Name.Contains("Package", StringComparison.Ordinal)
                                  && r.IsFresh(nowTimestamp)),
            list.FirstOrDefault(r => r.HardwareType == HardwareType.Cpu)?.Hardware);
    }

    /// <summary>Regra pura: lê os agregados do snapshot. Temperatura,
    /// carga e consumo exigem linha fresca (igual ao vivo); o consumo
    /// também corta zero/ausência (sem elevação o sensor devolve 0,
    /// que não é leitura). Potência vencida é sem leitura, como as
    /// demais: sensor que some dos lotes não exibe o último valor
    /// positivo como atual (MF-FRESCOR-POTENCIA, C6).</summary>
    internal static (float? Temp, float? Load, float? Power)
        EvaluateCpuSnapshot(CpuSnapshot snap, long nowTimestamp) =>
        (snap.TempRow is { } t && t.IsFresh(nowTimestamp) ? t.RawValue : null,
         snap.LoadRow is { } l && l.IsFresh(nowTimestamp) ? l.RawValue : null,
         snap.PowerRow is { } p && p.IsFresh(nowTimestamp) && p.RawValue is float w && w > 0 ? w : null);

    /// <summary>Quando o grupo deste hardware mudou de valor pela
    /// última vez e quantos sensores ele tem; null se desconhecido.</summary>
    internal (long ChangedAt, int Count)? GroupState(string? hardwareName) =>
        hardwareName != null && _groups.TryGetValue(hardwareName, out var g)
            ? (g.ChangedAt, g.Count) : null;

    /// <summary>Temperatura principal da CPU fresca: Package (Intel) /
    /// Tctl-Tdie (AMD), senão a maior entre os núcleos. Linha velha
    /// (sumiu ou parou de atualizar) não vence núcleo vivo.</summary>
    public float? CpuTemperature => _snapshot is { } snap
        ? EvaluateCpuSnapshot(snap, Stopwatch.GetTimestamp()).Temp
        : SelectCpuTemperature(Rows, Stopwatch.GetTimestamp());

    /// <summary>Nome do hardware da CPU (para o estado do grupo).</summary>
    internal string? CpuHardwareName => _snapshot is { } snap
        ? snap.CpuHardware
        : Rows.FirstOrDefault(r => r.HardwareType == HardwareType.Cpu)?.Hardware;

    /// <summary>Carimbo da linha que fornece a temperatura da CPU.</summary>
    internal long CpuTempLastSeen => _snapshot is { } snap
        ? snap.TempRow?.LastSeenTimestamp ?? 0
        : SelectCpuTemperatureRow(Rows, Stopwatch.GetTimestamp())?.LastSeenTimestamp ?? 0;

    internal static SensorRow? SelectCpuTemperatureRow(
        IEnumerable<SensorRow> rows, long nowTimestamp)
    {
        var temps = rows.Where(r => r.HardwareType == HardwareType.Cpu
                                 && r.Type == SensorType.Temperature
                                 && r.RawValue is > 0
                                 && r.IsFresh(nowTimestamp)).ToList();
        return temps.FirstOrDefault(r => r.Name.Contains("Package", StringComparison.Ordinal) || r.Name.Contains("Tctl", StringComparison.Ordinal) || r.Name.Contains("Tdie", StringComparison.Ordinal))
               ?? temps.OrderByDescending(r => r.RawValue).FirstOrDefault();
    }

    /// <summary>Regra pura: Package/Tctl/Tdie primeiro; senão a maior
    /// temperatura válida e fresca da CPU.</summary>
    internal static float? SelectCpuTemperature(IEnumerable<SensorRow> rows) =>
        SelectCpuTemperature(rows, Stopwatch.GetTimestamp());

    internal static float? SelectCpuTemperature(IEnumerable<SensorRow> rows, long nowTimestamp)
    {
        var temps = rows.Where(r => r.HardwareType == HardwareType.Cpu
                                 && r.Type == SensorType.Temperature
                                 && r.RawValue is > 0
                                 && r.IsFresh(nowTimestamp)).ToList();
        var main = temps.FirstOrDefault(r => r.Name.Contains("Package", StringComparison.Ordinal) || r.Name.Contains("Tctl", StringComparison.Ordinal) || r.Name.Contains("Tdie", StringComparison.Ordinal));
        return main?.RawValue ?? temps.Max(r => r.RawValue);
    }

    /// <summary>Regra pura: primeiro sensor da CPU com o tipo e trecho de nome pedidos.</summary>
    internal static float? SelectCpuSensor(IEnumerable<SensorRow> rows, SensorType type, string namePart, bool exact = false) =>
        rows.FirstOrDefault(r => r.HardwareType == HardwareType.Cpu
                              && r.Type == type
                              && (exact ? r.Name == namePart : r.Name.Contains(namePart, StringComparison.Ordinal)))?.RawValue;

    /// <summary>Carga total da CPU em % (só leitura fresca: valor
    /// congelado de hardware que parou de atualizar não é medição).</summary>
    public float? CpuLoad => _snapshot is { } snap
        ? EvaluateCpuSnapshot(snap, Stopwatch.GetTimestamp()).Load
        : SelectCpuSensor(
            Rows.Where(r => r.IsFresh(Stopwatch.GetTimestamp())),
            SensorType.Load, "CPU Total", exact: true);

    /// <summary>
    /// Consumo do pacote da CPU em W (só leitura fresca, como temperatura
    /// e carga). Sem elevação/PawnIO o sensor devolve 0, que não é leitura:
    /// vira "sem leitura" como temperatura e clock.
    /// </summary>
    public float? CpuPower => _snapshot is { } snap
        ? EvaluateCpuSnapshot(snap, Stopwatch.GetTimestamp()).Power
        : SelectCpuSensor(
            Rows.Where(r => r.IsFresh(Stopwatch.GetTimestamp())),
            SensorType.Power, "Package") is float w && w > 0 ? w : null;

    /// <summary>
    /// Driver PawnIO (necessário para temperatura/consumo da CPU via MSR/SMN).
    /// A biblioteca procura exatamente esta chave de desinstalação.
    /// </summary>
    public static bool IsPawnIOInstalled
    {
        get
        {
            using var hklm = Microsoft.Win32.RegistryKey.OpenBaseKey(Microsoft.Win32.RegistryHive.LocalMachine,
                                                                     Microsoft.Win32.RegistryView.Registry64);
            using var key = hklm.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\PawnIO");
            return key != null;
        }
    }

    /// <summary>Delega para a fronteira de privilégio (Privilege); mantido por compatibilidade.</summary>
    public static bool IsElevated => Privilege.IsElevated;

    public enum CpuSensorProblem { None, NotElevated, PawnIOMissing, ReadFailed }

    /// <summary>Por que a temperatura/consumo da CPU não aparecem (o motivo mais provável primeiro).
    /// Fatia 3B: passa o ServiceFeeding à sobrecarga v2 — com o serviço
    /// alimentando, quem lê é ele (SYSTEM) e o diagnóstico é None sem
    /// depender da elevação nem do PawnIO desta máquina.</summary>
    public CpuSensorProblem DiagnoseCpuSensors() =>
        Diagnose(CpuTemperature, IsElevated, IsPawnIOInstalled, serviceFeeding: ServiceFeeding);

    /// <summary>Regra pura do diagnóstico: motivo mais provável primeiro.</summary>
    internal static CpuSensorProblem Diagnose(float? cpuTemperature, bool isElevated, bool pawnIoInstalled)
    {
        if (cpuTemperature != null) return CpuSensorProblem.None;
        if (!isElevated) return CpuSensorProblem.NotElevated;
        if (!pawnIoInstalled) return CpuSensorProblem.PawnIOMissing;
        return CpuSensorProblem.ReadFailed;
    }

    /// <summary>
    /// Diagnóstico v2 (serviço de sensores, fatia 1): com o serviço
    /// alimentando, quem lê a CPU é o serviço (SYSTEM) — a leitura chega
    /// sem o app elevar e sem depender do registro local do PawnIO, então
    /// nada falta (None), antes de qualquer teste de elevação. Sem o
    /// serviço alimentando, vale a regra v1 motivo a motivo, sem mudar
    /// nenhuma degradação que já existe.
    /// </summary>
    internal static CpuSensorProblem Diagnose(float? cpuTemperature, bool isElevated, bool pawnIoInstalled,
                                              bool serviceFeeding)
    {
        if (serviceFeeding) return CpuSensorProblem.None;
        return Diagnose(cpuTemperature, isElevated, pawnIoInstalled);
    }

    public static string Explain(CpuSensorProblem p) => p switch
    {
        CpuSensorProblem.NotElevated =>
            "O RESET EXPLODE não está rodando como administrador, e o Windows só libera os sensores internos da CPU " +
            "nesse modo. O programa continua aberto e utilizável sem eles; se quiser, reabra como administrador pelo botão CORRIGIR.",
        CpuSensorProblem.PawnIOMissing =>
            "Falta o driver PawnIO, que lê a temperatura e o consumo da CPU. Ele é gratuito, assinado e usado também " +
            "pelo LibreHardwareMonitor e pelo FanControl. Depois de instalar, feche e abra o RESET EXPLODE.",
        CpuSensorProblem.ReadFailed =>
            "O PawnIO está instalado, mas a leitura falhou. Se acabou de instalar, reinicie o PC. Se continuar, " +
            "confira se o antivírus não bloqueou o driver ou se a CPU é muito antiga/recente para a biblioteca de sensores.",
        _ => ""
    };

    // ---- costuras reais da fonte (fatia 3B) ----

    /// <summary>Nome do serviço leitor no SCM (desenho em
    /// servico-sensores/MAPA.md §2.3). A fatia 3C cria o serviço
    /// com este nome; aqui ele é só consultado.</summary>
    private const string SensorServiceName = "ResetExplodeSensorService";

    /// <summary>Costura real de leitura do serviço: o cliente
    /// oficial do pipe da fatia 2. Pipe ausente/mudo/inválido
    /// devolve null ("sem lote") — nunca exceção, nunca lote
    /// fabricado; o null é o que cai para a coleta local.</summary>
    private static SensorBatch? ReadServiceBatchViaPipe(TimeSpan timeout) =>
        new SensorPipeClient().TryReadLatest(timeout);

    /// <summary>
    /// Acessor interno da detecção SCM (fatia 3C-F2): o executor
    /// do plano lê o estado observado pelo MESMO caminho da
    /// costura real da fatia 3B — um retrato só do serviço, sem
    /// duplicar o P/Invoke de consulta. A espera de estado das
    /// primitivas reais passa por aqui.
    /// </summary>
    internal static SensorServiceStatus DetectServiceStatus() =>
        DetectServiceStatusViaScm();

    /// <summary>
    /// Costura real de detecção: consulta o gerenciador de
    /// serviços do Windows (SCM) pelo serviço leitor. Ausente ⇒
    /// NotInstalled; presente fora de execução ⇒ Stopped;
    /// executando ⇒ Running. Falha da consulta (SCM inacessível
    /// ou erro inesperado) cai para NotInstalled COM registro: a
    /// fonte fica Local, que é a degradação de hoje — nunca uma
    /// leitura inventada nem um estado otimista.
    /// </summary>
    private static SensorServiceStatus DetectServiceStatusViaScm()
    {
        try
        {
            IntPtr scm = OpenSCManager(null, null, ScManagerConnect);
            if (scm == IntPtr.Zero)
            {
                AppLog.WarnOnce("sensores",
                    "Não foi possível abrir o gerenciador de serviços do Windows; os sensores seguem na coleta local.");
                return SensorServiceStatus.NotInstalled;
            }
            try
            {
                IntPtr service = OpenService(scm, SensorServiceName, ServiceQueryStatus);
                if (service == IntPtr.Zero)
                    return SensorServiceStatus.NotInstalled;
                try
                {
                    return QueryServiceStatus(service, out ScmServiceStatus status)
                           && status.CurrentState == ServiceStateRunning
                        ? SensorServiceStatus.Running
                        : SensorServiceStatus.Stopped;
                }
                finally { CloseServiceHandle(service); }
            }
            finally { CloseServiceHandle(scm); }
        }
        catch (Exception ex)
        {
            AppLog.WarnOnce("sensores",
                "Falha ao consultar o serviço de sensores no Windows; os sensores seguem na coleta local.", ex);
            return SensorServiceStatus.NotInstalled;
        }
    }

    private const uint ScManagerConnect = 0x0001;
    private const uint ServiceQueryStatus = 0x0004;
    private const uint ServiceStateRunning = 0x00000004;

    /// <summary>SERVICE_STATUS do Win32 (só o estado atual importa aqui).</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct ScmServiceStatus
    {
        public uint ServiceType;
        public uint CurrentState;
        public uint ControlsAccepted;
        public uint Win32ExitCode;
        public uint ServiceSpecificExitCode;
        public uint CheckPoint;
        public uint WaitHint;
    }

    [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern IntPtr OpenSCManager(string? machineName, string? databaseName, uint desiredAccess);

    [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern IntPtr OpenService(IntPtr scManager, string serviceName, uint desiredAccess);

    [DllImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool QueryServiceStatus(IntPtr service, out ScmServiceStatus status);

    [DllImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseServiceHandle(IntPtr handle);

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
            if (_open) { _open = false; _computer.Close(); }
        }
    }
}



