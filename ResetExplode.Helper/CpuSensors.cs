using LibreHardwareMonitor.Hardware;
using ResetExplode.Core;

namespace ResetExplode.Helper;

/// <summary>
/// Leitura de sensores da CPU via LibreHardwareMonitor (somente leitura).
/// Sensor ausente ou sem valor vira Medicao indisponivel, nunca zero (I-5).
/// </summary>
internal static class CpuSensors
{
    internal static List<Medicao> Read()
    {
        var medicoes = new List<Medicao>();
        var computer = new Computer { IsCpuEnabled = true };
        try
        {
            computer.Open();
            foreach (IHardware hardware in computer.Hardware)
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
        }
        finally
        {
            computer.Close();
        }
        if (medicoes.Count == 0)
            medicoes.Add(Medicao.Indisponivel("cpu.temp", "C", "helper/lhm"));
        return medicoes;
    }

    internal static string Serialize(IEnumerable<Medicao> medicoes) =>
        string.Join(";", medicoes.Select(m =>
            $"{m.Sensor}={(m.Disponivel ? m.Valor!.Value.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) : "indisponivel")}{m.Unidade}"));
}
