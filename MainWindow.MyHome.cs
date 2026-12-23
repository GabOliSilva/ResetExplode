using System.Diagnostics;
using System.Globalization;
using System.IO;
using LibreHardwareMonitor.Hardware;

namespace ResetExplode;

/// <summary>
/// MF-MYHOME-LIGACAO (encaixe I-1 da preparação prep-my-home-b):
/// alimentação da página My Home pela casca. A página
/// (<see cref="MyHomePage"/>) não coleta nem navega: este partial
/// monta o retrato a partir dos seletores que o app já usa (nunca
/// seletor paralelo), entrega por <c>Apply</c> e traduz o
/// <c>PartActivated</c> em troca de página. Sem coletor novo e sem
/// timer novo: a abertura (PageOpenAction.MyHome) e o tick de 1 s
/// já existente chamam <see cref="RefreshMyHome"/> — e o tick só
/// com a página visível.
///
/// Honestidade (travas do núcleo, §3 da preparação):
/// - CPU/GPU vêm dos seletores frescos da casa: valor velho ou
///   ausente chega como "sem leitura", nunca como número congelado.
/// - RAM é uso (%) de Optimizer.MemoryStatus — temperatura de RAM
///   não existe e não é inventada.
/// - Placa-mãe só ganha ponto com linha real de temperatura do
///   hardware Motherboard em Rows; sem a linha, a entrada é nula e
///   o núcleo declara a ausência estrutural na legenda.
/// - Disco é o uso da unidade do sistema (DriveCard já coletado);
///   saúde SMART é sob demanda de outra página e não é fingida aqui.
/// - Bateria é o Snapshot WMI sob demanda, com cache de 5 min no
///   padrão das páginas quase estáticas: desktop provado não tem
///   ponto; presença desconhecida carrega; leitura velha vira
///   "sem leitura" enquanto a nova não chega.
/// - Rede fica fora desta entrega: não existe seletor curado de
///   adaptador principal (regra da preparação) — sem seletor, sem
///   ponto. A entrada vai nula e o ponto não nasce.
/// - Saúde (atenção/problema) só pelas réguas que já existem:
///   instâncias próprias dos MESMOS rastreadores da casa
///   (ThermalAlertTracker, ResourceAlertTracker,
///   BoardFanAlertTracker) alimentadas com os mesmos dados, com a
///   trava ligada no disparo e desligada no rearme da própria
///   régua; desgaste da bateria pelo ClassifyWear existente.
/// </summary>
public partial class MainWindow
{
    private readonly ThermalAlertTracker _myHomeThermal = new();
    private readonly ResourceAlertTracker _myHomeResourceTracker = new();
    private readonly BoardFanAlertTracker _myHomeBoardFans = new();
    private bool _myHomeCpuProblem;
    private bool _myHomeGpuProblem;
    private bool _myHomeRamProblem;
    private bool _myHomeDiskProblem;
    private readonly bool[] _myHomeFanProblem = new bool[2];

    private BatterySnapshot? _myHomeBattery;
    private DateTimeOffset? _myHomeBatteryAt;
    private bool _myHomeBatteryBusy;

    private static MyHomePointInput Input(
        bool exists, bool loading, bool fresh, string? text,
        MyHomePointHealth health = MyHomePointHealth.Normal) =>
        new(exists, false, loading, false, fresh, text, health, null);

    private static string TempText(float? value) =>
        value is float v
            ? v.ToString("0", CultureInfo.CurrentCulture) + " °C"
            : "";

    private void RefreshMyHome()
    {
        if (_closed) return;
        EnsureMyHomeKind();
        EnsureMyHomeBattery();
        NotebookKind kind = _myHomeKind ?? NotebookKind.Unknown;
        bool loading = !_monitor.IsOpen || _monitor.Rows.Count == 0;
        DateTimeOffset now = DateTimeOffset.Now;
        long nowTs = Stopwatch.GetTimestamp();
        var culture = CultureInfo.CurrentCulture;

        // ---- CPU / GPU (seletores frescos da casa) ----
        float? cpuTemp = _monitor.CpuTemperature;
        float? gpuTemp = MainGpuTemp();
        foreach (ThermalAlert alert in _myHomeThermal.Evaluate(
                     cpuTemp, gpuTemp, now))
        {
            if (alert.Component == "CPU") _myHomeCpuProblem = true;
            if (alert.Component == "GPU") _myHomeGpuProblem = true;
        }
        if (cpuTemp is float ct
            && ct < ThermalAlertTracker.CpuThreshold - ThermalAlertTracker.Hysteresis)
            _myHomeCpuProblem = false;
        if (gpuTemp is float gt
            && gt < ThermalAlertTracker.GpuThreshold - ThermalAlertTracker.Hysteresis)
            _myHomeGpuProblem = false;

        var cpu = Input(true, loading, cpuTemp != null,
            cpuTemp != null ? TempText(cpuTemp) : null,
            _myHomeCpuProblem ? MyHomePointHealth.Problema : MyHomePointHealth.Normal);
        bool hasGpu = _gpus.Count > 0;
        var gpu = Input(hasGpu, loading && hasGpu, gpuTemp != null,
            gpuTemp != null ? TempText(gpuTemp) : null,
            _myHomeGpuProblem ? MyHomePointHealth.Problema : MyHomePointHealth.Normal);

        // ---- Placa-mãe: só com linha real de temperatura ----
        var boardRows = _monitor.Rows
            .Where(r => r.HardwareType == HardwareType.Motherboard
                        && r.Type == SensorType.Temperature
                        && r.RawValue is > 0)
            .ToList();
        MyHomePointInput? board = null;
        if (boardRows.Count > 0)
        {
            var fresh = boardRows.Where(r => r.IsFresh(nowTs)).ToList();
            float? best = fresh.Count > 0 ? fresh.Max(r => r.RawValue) : null;
            board = Input(true, false, best != null,
                best != null ? TempText(best) : null);
        }

        // ---- RAM: uso (%) ----
        var (ramTotal, ramAvail) = Optimizer.MemoryStatus();
        MyHomePointInput ram;
        if (ramTotal > 0)
        {
            double usedPct = 100.0 * (ramTotal - ramAvail) / ramTotal;
            if (_myHomeResourceTracker.EvaluateRam(ramTotal, ramAvail, now) is { } ramAlert
                && ramAlert.Kind == "ram")
                _myHomeRamProblem = true;
            if (usedPct < ResourceAlertTracker.RamRearmPercent)
                _myHomeRamProblem = false;
            ram = Input(true, false, true,
                usedPct.ToString("0", culture) + " %",
                _myHomeRamProblem ? MyHomePointHealth.Problema : MyHomePointHealth.Normal);
        }
        else
        {
            ram = Input(true, loading, false, null);
        }

        // ---- Disco: uso da unidade do sistema ----
        DriveCard? drive = MyHomeSystemDrive();
        MyHomePointInput disk;
        if (drive != null)
        {
            var alerts = _myHomeResourceTracker.EvaluateDisks(
                new[] { new DiskSpaceSnapshot(drive.Letter, drive.Total, drive.Free, drive.Removable) },
                now);
            if (alerts.Any(a => a.Kind == "disco"))
                _myHomeDiskProblem = true;
            double freeFraction = drive.Total > 0 ? (double)drive.Free / drive.Total : 1;
            if (freeFraction > ResourceAlertTracker.DiskRearmFreeFraction
                && drive.Free > ResourceAlertTracker.DiskRearmFreeBytes)
                _myHomeDiskProblem = false;
            disk = Input(true, false, true, drive.UsedPercent,
                _myHomeDiskProblem ? MyHomePointHealth.Problema : MyHomePointHealth.Normal);
        }
        else
        {
            disk = Input(true, loading, false, null);
        }

        // ---- Bateria: Snapshot sob demanda com cache ----
        MyHomePointInput? battery = MyHomeBatteryInput(now);

        // ---- Ventoinhas: um ponto por ventoinha lida ----
        var fans = MyHomeFanInputs(nowTs);

        var readings = new MyHomeReadings(
            cpu, gpu, board, ram, disk, battery, null, fans);
        PageMyHome.Apply(MyHomePagePresentation.Build(kind, readings));
    }

    private DriveCard? MyHomeSystemDrive()
    {
        if (_drives.Count == 0) return null;
        string root = Path.GetPathRoot(Environment.SystemDirectory) ?? "";
        return _drives.FirstOrDefault(d =>
                   root.StartsWith(d.Letter.TrimEnd('\\'),
                       StringComparison.OrdinalIgnoreCase))
               ?? _drives[0];
    }

    private MyHomePointInput? MyHomeBatteryInput(DateTimeOffset now)
    {
        if (BatteryInfo.Presence == BatteryPresence.Desktop) return null;
        bool fresh = _myHomeBattery != null
            && StaticPageCache.IsFresh(_myHomeBatteryAt, false, now);
        if (_myHomeBattery is { } snap && snap.ChargePercent is long charge)
        {
            var (verdict, _, _) = BatteryInfo.ClassifyWear(snap.WearPercent, null);
            var health = verdict switch
            {
                DiskVerdict.Critical => MyHomePointHealth.Problema,
                DiskVerdict.Warning => MyHomePointHealth.Atencao,
                _ => MyHomePointHealth.Normal,
            };
            return Input(true, false, fresh,
                charge.ToString(CultureInfo.CurrentCulture) + " %", health);
        }
        // Sem retrato ainda: presença desconhecida carrega; bateria
        // presente sem retrato é "sem leitura" — nunca zero.
        return Input(true,
            BatteryInfo.Presence == BatteryPresence.Unknown, false, null);
    }

    private void EnsureMyHomeBattery()
    {
        if (BatteryInfo.Presence == BatteryPresence.Desktop) return;
        if (StaticPageCache.IsFresh(_myHomeBatteryAt, false, DateTimeOffset.Now))
            return;
        _ = LoadMyHomeBatteryAsync();
    }

    private async Task LoadMyHomeBatteryAsync()
    {
        if (_myHomeBatteryBusy) return;
        _myHomeBatteryBusy = true;
        try
        {
            BatterySnapshot? snap = await Task.Run(BatteryInfo.Snapshot);
            if (_closed) return;
            _myHomeBattery = snap;
            _myHomeBatteryAt = DateTimeOffset.Now;
            if (PageMyHome.IsVisible) RefreshMyHome();
        }
        catch (Exception ex)
        {
            AppLog.WarnOnce("myhome",
                "Falha ao ler a bateria para a My Home.", ex);
        }
        finally
        {
            _myHomeBatteryBusy = false;
        }
    }

    private List<MyHomeFanInput> MyHomeFanInputs(long nowTs)
    {
        var fans = new List<MyHomeFanInput>();

        // Placa-mãe: até 2, na ordem estável da sessão (BoardFans é o
        // seletor da casa; as linhas dão existência e frescor).
        var boardFanRows = _monitor.Rows
            .Where(r => r.HardwareType == HardwareType.Motherboard
                        && r.Type == SensorType.Fan)
            .OrderBy(r => SessionSensorSelection.FanNumber(r.Name))
            .ThenBy(r => r.Name, StringComparer.Ordinal)
            .ToList();
        var (fan1, fan2) = SessionSensorSelection.BoardFans(_monitor.Rows);
        foreach (BoardFanAlert alert in _myHomeBoardFans.Evaluate(
                     fan1, fan2, _settings.SentinelEnabled, DateTimeOffset.Now))
        {
            // FanIndex e 0-based, como no chamador da casa.
            if (alert.FanIndex is >= 0 and < 2)
                _myHomeFanProblem[alert.FanIndex] = true;
        }
        for (int i = 0; i < boardFanRows.Count && i < 2; i++)
        {
            SensorRow row = boardFanRows[i];
            if (row.RawValue is > 0) _myHomeFanProblem[i] = false;
            bool fresh = row.IsFresh(nowTs) && row.RawValue != null;
            fans.Add(new MyHomeFanInput(false, Input(true, false, fresh,
                fresh ? row.Value : null,
                _myHomeFanProblem[i]
                    ? MyHomePointHealth.Problema : MyHomePointHealth.Normal)));
        }

        // GPU: ventoinha lida nas linhas Fan da placa principal.
        string? gpuName = _gpus.Count > 0 ? _gpus[0].Name : null;
        // GPU casa pelo NOME do hardware, como em MainGpuSensorRules
        // (nao existe HardwareType de GPU unico no LHM).
        var gpuFan = gpuName == null ? null : _monitor.Rows.FirstOrDefault(r =>
            r.Hardware == gpuName && r.Type == SensorType.Fan);
        if (gpuFan != null)
        {
            bool fresh = gpuFan.IsFresh(nowTs) && gpuFan.RawValue != null;
            fans.Add(new MyHomeFanInput(true, Input(true, false, fresh,
                fresh ? gpuFan.Value : null)));
        }
        return fans;
    }

    /// <summary>"Ver em..." da My Home: a casca marca o item de
    /// navegação do destino e o Nav_Checked faz o resto (título,
    /// grupo e ações de abertura são os de qualquer navegação).</summary>
    private void OnMyHomePartActivated(object? sender, string target)
    {
        if (HistoryPresentation.NavNameFor(target) is { } navName
            && FindName(navName) is System.Windows.Controls.RadioButton nav)
            nav.IsChecked = true;
    }
}
