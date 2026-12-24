using LibreHardwareMonitor.Hardware;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Rodízio de 2026-12-23, defeito 3 (sensores duplicados em
/// Componentes): nas capturas do Gabriel, a grade de sensores
/// ao vivo da RX 570 mostrava "D3D Video Encode" cinco vezes e
/// "D3D Copy" duas, cartões idênticos lado a lado. Causa: o
/// LibreHardwareMonitor enumera sensores de carga D3D DISTINTOS
/// com o mesmo nome cru (um por motor), cada um com o seu
/// Identifier; a tela exibia o nome puro de todos.
/// Contrato da correção: linhas do mesmo hardware, tipo e nome
/// ganham ordinal de instância (1, 2, 3...) na ordem do índice
/// final do Identifier — nome diferenciado pelo identificador
/// real, sem esconder nem fundir leitura nenhuma. Sensor único
/// no seu grupo mantém o nome puro.
/// </summary>
public sealed class RodizioSensoresDuplicadosGuardTests
{
    private static SensorRow Row(string id, string hardware,
        string name, SensorType type = SensorType.Load) =>
        new() { Id = id, Hardware = hardware, Name = name, Type = type };

    [Fact]
    public void GemeosDoMesmoHardware_GanhamOrdinalPeloIdentificador()
    {
        var rows = new[]
        {
            Row("/gpu/0/load/12", "Radeon RX 570 Series", "D3D Video Encode"),
            Row("/gpu/0/load/9", "Radeon RX 570 Series", "D3D Video Encode"),
            Row("/gpu/0/load/10", "Radeon RX 570 Series", "D3D Video Encode"),
        };
        SensorRow.ApplyInstanceOrdinals(rows);
        // A ordem é a do índice final do identificador real
        // (9 → 1, 10 → 2, 12 → 3), não a da chegada das linhas:
        // rows[0] é o "/load/12", rows[1] o "/load/9", rows[2]
        // o "/load/10".
        Assert.Equal("D3D Video Encode 3", rows[0].DisplayName);
        Assert.Equal("D3D Video Encode 1", rows[1].DisplayName);
        Assert.Equal("D3D Video Encode 2", rows[2].DisplayName);
        Assert.Equal(3, rows.Select(r => r.DisplayName).Distinct().Count());
    }

    [Fact]
    public void SensorSemGemeo_MantemONomePuro()
    {
        var rows = new[]
        {
            Row("/gpu/0/load/9", "Radeon RX 570 Series", "D3D Video Encode"),
            Row("/gpu/0/load/4", "Radeon RX 570 Series", "D3D Copy"),
        };
        SensorRow.ApplyInstanceOrdinals(rows);
        Assert.Equal("D3D Video Encode", rows[0].DisplayName);
        Assert.Equal("D3D Copy", rows[1].DisplayName);
        Assert.Equal(0, rows[0].InstanceOrdinal);
        Assert.Equal(0, rows[1].InstanceOrdinal);
    }

    [Fact]
    public void MesmoNomeEmHardwareOuTipoDiferente_NaoColide()
    {
        var rows = new[]
        {
            Row("/gpu-a/0/load/1", "Placa A", "D3D Copy"),
            Row("/gpu-b/0/load/1", "Placa B", "D3D Copy"),
            Row("/gpu-a/0/control/2", "Placa A", "D3D Copy",
                SensorType.Control),
        };
        SensorRow.ApplyInstanceOrdinals(rows);
        // Grupo é (hardware, tipo, nome): nenhum destes é gêmeo
        // do outro, então nenhum ganha ordinal.
        Assert.All(rows, r => Assert.Equal(0, r.InstanceOrdinal));
        Assert.All(rows, r => Assert.Equal("D3D Copy", r.DisplayName));
    }

    [Fact]
    public void Reaplicar_MantemOsMesmosOrdinais()
    {
        var rows = new[]
        {
            Row("/gpu/0/load/9", "Radeon RX 570 Series", "D3D Video Encode"),
            Row("/gpu/0/load/10", "Radeon RX 570 Series", "D3D Video Encode"),
        };
        SensorRow.ApplyInstanceOrdinals(rows);
        string[] antes = rows.Select(r => r.DisplayName).ToArray();
        SensorRow.ApplyInstanceOrdinals(rows);
        Assert.Equal(antes, rows.Select(r => r.DisplayName).ToArray());
    }
}
