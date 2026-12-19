using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Painel: linha de componente atualiza no lugar (foco do teclado
/// não é destruído a cada segundo) e só reconstrói quando a
/// estrutura muda.
/// </summary>
public sealed class DashComponentTests
{
    private static DashComponent Row(string name, string temp, string target) =>
        new("i", name, "modelo", temp, "10 %", "3000 MHz", "50 W", target);

    [Fact]
    public void UpdateFrom_MudaValoresENotificaSemTrocarObjeto()
    {
        DashComponent row = Row("Processador", "50 °C", "PageSensors");
        var notified = new List<string?>();
        row.PropertyChanged += (_, e) => notified.Add(e.PropertyName);

        row.UpdateFrom(Row("Processador", "55 °C", "PageSensors"));

        Assert.Equal("55 °C", row.Temp);
        Assert.Equal(new string?[] { nameof(DashComponent.Temp) }, notified);

        // Mesmo valor de novo: nenhuma notificação à toa.
        row.UpdateFrom(Row("Processador", "55 °C", "PageSensors"));
        Assert.Single(notified);
    }

    [Fact]
    public void SameStructure_SoMesmaQuantidadeOrdemEDestino()
    {
        var current = new[]
        {
            Row("Processador", "50 °C", "PageSensors"),
            Row("Placa de vídeo", "40 °C", "PageComponents"),
        };
        Assert.True(DashComponent.SameStructure(current, new[]
        {
            Row("Processador", "51 °C", "PageSensors"),
            Row("Placa de vídeo", "41 °C", "PageComponents"),
        }));
        Assert.False(DashComponent.SameStructure(current, new[]
        {
            Row("Processador", "51 °C", "PageSensors"),
        }));
        Assert.False(DashComponent.SameStructure(current, new[]
        {
            Row("Placa de vídeo", "41 °C", "PageComponents"),
            Row("Processador", "51 °C", "PageSensors"),
        }));
        Assert.False(DashComponent.SameStructure(
            Array.Empty<DashComponent>(), current));
        Assert.True(DashComponent.SameStructure(
            Array.Empty<DashComponent>(), Array.Empty<DashComponent>()));
    }
}
