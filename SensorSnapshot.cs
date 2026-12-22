using LibreHardwareMonitor.Hardware;

namespace ResetExplode;

/// <summary>
/// Fotografia imutável de uma linha de sensor, tirada na thread dona
/// (MF-SNAPSHOT-IMUTAVEL, C8): SensorRow é VIVO — o Refresh o atualiza
/// a cada segundo. Quem lia em segundo plano a partir de Rows.ToList()
/// copiava só a lista, não os valores: DiskHealth/BatteryInfo em
/// Task.Run liam Value/RawValue de instantes diferentes e a seção do
/// relatório podia misturar dois momentos da mesma linha. O snapshot
/// congela os campos que os leitores de fundo e o relatório usam;
/// depois de tirado, Update na linha não o alcança.
/// </summary>
public sealed record SensorSnapshot(
    string Hardware,
    string Category,
    string Name,
    SensorType Type,
    HardwareType HardwareType,
    float? RawValue,
    string Value,
    string Min,
    string Max)
{
    public static SensorSnapshot FromRow(SensorRow row) => new(
        row.Hardware, row.Category, row.Name,
        row.Type, row.HardwareType,
        row.RawValue, row.Value, row.Min, row.Max);

    /// <summary>Fotografia de todas as linhas, na ordem dada.</summary>
    public static List<SensorSnapshot> SnapshotOf(IEnumerable<SensorRow> rows) =>
        rows.Select(FromRow).ToList();
}
