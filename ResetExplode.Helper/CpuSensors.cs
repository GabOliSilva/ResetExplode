using LibreHardwareMonitor.Hardware;
using ResetExplode.Core;

namespace ResetExplode.Helper;

/// <summary>
/// Leitura de sensores da CPU via LibreHardwareMonitor (somente leitura).
/// Sensor ausente ou sem valor vira Medicao indisponivel, nunca zero (I-5).
/// A sessao longa reutiliza o Computer aberto em vez de reabrir
/// LibreHardwareMonitor/PawnIO a cada leitura; falha fecha e descarta o
/// cache para a proxima tentativa partir de estado limpo.
/// </summary>
internal static class CpuSensors
{
    private static readonly object Gate = new();
    private static Computer? _computer;

    internal static List<Medicao> Read()
    {
        lock (Gate)
        {
            try
            {
                _computer ??= OpenComputer();
                var medicoes = new List<Medicao>();
                foreach (IHardware hardware in _computer.Hardware)
                {
                    if (hardware.HardwareType != HardwareType.Cpu)
                        continue;
                    hardware.Update();
                    foreach (ISensor sensor in hardware.Sensors)
                    {
                        string? unidade = sensor.SensorType switch
                        {
                            SensorType.Temperature => "C",
                            SensorType.Power => "W",
                            SensorType.Load => "%",
                            _ => null,
                        };
                        if (unidade == null)
                            continue;
                        string nome = "cpu." + sensor.Name.ToLowerInvariant().Replace(' ', '.');
                        medicoes.Add(sensor.Value is float valor
                            ? Medicao.DeValor(nome, valor, unidade, "helper/lhm")
                            : Medicao.Indisponivel(nome, unidade, "helper/lhm"));
                    }
                }
                if (medicoes.Count == 0)
                    medicoes.Add(Medicao.Indisponivel("cpu.temp", "C", "helper/lhm"));
                return medicoes;
            }
            catch
            {
                CloseComputer();
                throw;
            }
        }
    }

    private static Computer OpenComputer()
    {
        var computer = new Computer { IsCpuEnabled = true };
        try
        {
            computer.Open();
            return computer;
        }
        catch
        {
            try { computer.Close(); }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                // Preservar o erro original de abertura.
            }
            throw;
        }
    }

    private static void CloseComputer()
    {
        Computer? computer = _computer;
        _computer = null;
        try { computer?.Close(); }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // O erro original da leitura e relancado pelo chamador; fechar um
            // cache ja quebrado nao pode mascarar esse erro nem rete-lo.
        }
    }

    internal static string Serialize(IEnumerable<Medicao> medicoes) =>
        string.Join(";", medicoes.Select(m =>
            $"{m.Sensor}={(m.Disponivel ? m.Valor!.Value.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) : "indisponivel")}{m.Unidade}"));
}
