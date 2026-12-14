using System.Collections.ObjectModel;
using LibreHardwareMonitor.Hardware;

namespace ResetExplode;

/// <summary>Encapsula o LibreHardwareMonitorLib e mantém a lista de sensores atualizada.</summary>
public sealed class SensorMonitor : IDisposable
{
    private readonly Computer _computer;
    private readonly Dictionary<string, SensorRow> _index = new();
    private readonly object _gate = new();
    private volatile bool _open;
    private bool _disposed;

    public ObservableCollection<SensorRow> Rows { get; } = new();
    public bool IsOpen => _open;

    public SensorMonitor()
    {
        _computer = new Computer
        {
            IsCpuEnabled = true,
            IsGpuEnabled = true,
            IsMemoryEnabled = true,
            IsMotherboardEnabled = true,
            IsStorageEnabled = true,
            IsNetworkEnabled = true,
            IsControllerEnabled = true
        };
    }

    /// <summary>Detecta o hardware (leva de 0,5 a alguns segundos) fora da thread da janela. Até terminar, Refresh não faz nada.</summary>
    public Task OpenAsync() => Task.Run(() =>
    {
        _computer.Open();
        lock (_gate)
        {
            // Fechar durante a detecção não pode deixar o driver aberto:
            // se já houve Dispose, fecha na hora em vez de marcar aberto.
            if (_disposed) { _computer.Close(); return; }
            _open = true;
        }
    });

    public void Refresh()
    {
        if (!_open) return;
        foreach (var hw in _computer.Hardware)
            Walk(hw);
    }

    private void Walk(IHardware hw)
    {
        hw.Update();
        foreach (var s in hw.Sensors)
        {
            string id = s.Identifier.ToString();
            if (!_index.TryGetValue(id, out var row))
            {
                row = new SensorRow
                {
                    Id = id,
                    Hardware = hw.Name,
                    Category = SensorRow.CategoryName(s.SensorType),
                    Name = s.Name,
                    Type = s.SensorType,
                    HardwareType = hw.HardwareType
                };
                _index[id] = row;
                Rows.Add(row);
            }
            row.Update(s.Value, s.Min, s.Max);
        }
        foreach (var sub in hw.SubHardware)
            Walk(sub);
    }

    /// <summary>Temperatura principal da CPU: Package (Intel) / Tctl-Tdie (AMD), senão a maior entre os núcleos.</summary>
    public float? CpuTemperature => SelectCpuTemperature(Rows);

    /// <summary>Regra pura: Package/Tctl/Tdie primeiro; senão a maior temperatura válida da CPU.</summary>
    internal static float? SelectCpuTemperature(IEnumerable<SensorRow> rows)
    {
        var temps = rows.Where(r => r.HardwareType == HardwareType.Cpu
                                 && r.Type == SensorType.Temperature
                                 && r.RawValue is > 0).ToList();
        var main = temps.FirstOrDefault(r => r.Name.Contains("Package", StringComparison.Ordinal) || r.Name.Contains("Tctl", StringComparison.Ordinal) || r.Name.Contains("Tdie", StringComparison.Ordinal));
        return main?.RawValue ?? temps.Max(r => r.RawValue);
    }

    /// <summary>Regra pura: primeiro sensor da CPU com o tipo e trecho de nome pedidos.</summary>
    internal static float? SelectCpuSensor(IEnumerable<SensorRow> rows, SensorType type, string namePart, bool exact = false) =>
        rows.FirstOrDefault(r => r.HardwareType == HardwareType.Cpu
                              && r.Type == type
                              && (exact ? r.Name == namePart : r.Name.Contains(namePart, StringComparison.Ordinal)))?.RawValue;

    /// <summary>Carga total da CPU em %.</summary>
    public float? CpuLoad => SelectCpuSensor(Rows, SensorType.Load, "CPU Total", exact: true);

    /// <summary>
    /// Consumo do pacote da CPU em W. Sem elevação/PawnIO o sensor devolve 0,
    /// que não é leitura: vira "sem leitura" como temperatura e clock.
    /// </summary>
    public float? CpuPower =>
        SelectCpuSensor(Rows, SensorType.Power, "Package") is float w && w > 0 ? w : null;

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

    /// <summary>Por que a temperatura/consumo da CPU não aparecem (o motivo mais provável primeiro).</summary>
    public CpuSensorProblem DiagnoseCpuSensors() =>
        Diagnose(CpuTemperature, IsElevated, IsPawnIOInstalled);

    /// <summary>Regra pura do diagnóstico: motivo mais provável primeiro.</summary>
    internal static CpuSensorProblem Diagnose(float? cpuTemperature, bool isElevated, bool pawnIoInstalled)
    {
        if (cpuTemperature != null) return CpuSensorProblem.None;
        if (!isElevated) return CpuSensorProblem.NotElevated;
        if (!pawnIoInstalled) return CpuSensorProblem.PawnIOMissing;
        return CpuSensorProblem.ReadFailed;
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

