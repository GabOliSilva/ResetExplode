using System.Globalization;
using LibreHardwareMonitor.Hardware;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Formatação do painel de sensores: unidade certa por tipo, ordem de exibição
/// e notificação para a UI. A cultura é fixada porque o separador decimal do
/// Windows do usuário (pt-BR usa vírgula) não pode mudar o resultado do teste.
/// </summary>
public sealed class SensorRowTests : IDisposable
{
    private readonly CultureInfo _previous = CultureInfo.CurrentCulture;

    public SensorRowTests() => CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

    public void Dispose() => CultureInfo.CurrentCulture = _previous;

    private static SensorRow Row(SensorType type, float? value, float? min = null, float? max = null)
    {
        var row = new SensorRow { Type = type };
        row.Update(value, min, max);
        return row;
    }

    [Theory]
    [InlineData(SensorType.Temperature, 65.5f, "65.5 °C")]
    [InlineData(SensorType.Load, 98.26f, "98.3 %")]
    [InlineData(SensorType.Control, 50f, "50 %")]
    [InlineData(SensorType.Clock, 2790.4f, "2790 MHz")]
    [InlineData(SensorType.Power, 320.5f, "320.5 W")]
    [InlineData(SensorType.Voltage, 1.05f, "1.05 V")]
    [InlineData(SensorType.Current, 12.5f, "12.5 A")]
    [InlineData(SensorType.Fan, 1500f, "1500 RPM")]
    [InlineData(SensorType.Data, 12.3f, "12.3 GB")]
    [InlineData(SensorType.SmallData, 512f, "512 MB")]
    [InlineData(SensorType.Throughput, 10485760f, "10 MB/s")]
    [InlineData(SensorType.Frequency, 60f, "60 Hz")]
    public void Value_FormataComAUnidadeDoTipo(SensorType type, float value, string expected)
    {
        Assert.Equal(expected, Row(type, value).Value);
    }

    [Fact]
    public void Value_SemLeitura_MostraTravessao()
    {
        var row = Row(SensorType.Temperature, null);
        Assert.Equal("—", row.Value);
        Assert.Equal("—", row.Min);
        Assert.Equal("—", row.Max);
        Assert.Null(row.RawValue);
    }

    [Fact]
    public void Update_AtualizaMinMaxENotificaAInterface()
    {
        var row = new SensorRow { Type = SensorType.Load };
        var notified = new List<string?>();
        row.PropertyChanged += (_, e) => notified.Add(e.PropertyName);

        row.Update(80f, 10f, 99f);

        Assert.Equal(80f, row.RawValue);
        Assert.Equal("80 %", row.Value);
        Assert.Equal("10 %", row.Min);
        Assert.Equal("99 %", row.Max);
        Assert.Equal(new[] { "Value", "Min", "Max" }, notified);
    }

    [Fact]
    public void Update_MesmoTextoExibido_NaoNotificaDeNovo()
    {
        var row = new SensorRow { Type = SensorType.Clock };
        row.Update(2790.4f, 1000f, 3000f);
        var notified = new List<string?>();
        row.PropertyChanged += (_, e) => notified.Add(e.PropertyName);

        // 2790,2 MHz formata igual a 2790,4 MHz ("2790 MHz"): nada
        // muda na tela, então nada é notificado (O-3).
        row.Update(2790.2f, 1000f, 3000f);

        Assert.Empty(notified);
        Assert.Equal(2790.2f, row.RawValue);
    }

    [Fact]
    public void Update_SoUmTextoMuda_NotificaSoEle()
    {
        var row = new SensorRow { Type = SensorType.Load };
        row.Update(80f, 10f, 99f);
        var notified = new List<string?>();
        row.PropertyChanged += (_, e) => notified.Add(e.PropertyName);

        row.Update(81f, 10f, 99f);

        Assert.Equal(new[] { "Value" }, notified);
    }

    [Fact]
    public void Update_SemLeituraDepoisDeLeitura_NotificaAUmaVez()
    {
        var row = new SensorRow { Type = SensorType.Temperature };
        row.Update(65f, 60f, 70f);
        var notified = new List<string?>();
        row.PropertyChanged += (_, e) => notified.Add(e.PropertyName);

        row.Update(null, null, null);
        Assert.Equal(new[] { "Value", "Min", "Max" }, notified);

        notified.Clear();
        row.Update(null, null, null);
        Assert.Empty(notified);
    }

    [Theory]
    [InlineData(SensorType.Clock, 0)]
    [InlineData(SensorType.Temperature, 1)]
    [InlineData(SensorType.Load, 2)]
    [InlineData(SensorType.Fan, 3)]
    [InlineData(SensorType.Power, 5)]
    [InlineData(SensorType.Voltage, 6)]
    [InlineData(SensorType.Throughput, 10)]
    [InlineData(SensorType.Factor, 11)]
    public void Order_ClocksETemperaturasPrimeiro(SensorType type, int expected)
    {
        Assert.Equal(expected, new SensorRow { Type = type }.Order);
    }

    [Theory]
    [InlineData(SensorType.Temperature, "Temperatura")]
    [InlineData(SensorType.Load, "Carga")]
    [InlineData(SensorType.Clock, "Clock")]
    [InlineData(SensorType.Fan, "Ventoinhas")]
    [InlineData(SensorType.Data, "Dados")]
    [InlineData(SensorType.SmallData, "Dados")]
    [InlineData(SensorType.Throughput, "Taxa")]
    [InlineData(SensorType.TimeSpan, "Tempo")]
    [InlineData(SensorType.Noise, "Ruído")]
    [InlineData(SensorType.Conductivity, "Condutividade")]
    public void CategoryName_TraduzOTipo(SensorType type, string expected)
    {
        Assert.Equal(expected, SensorRow.CategoryName(type));
    }

    [Theory]
    [InlineData(SensorType.Temperature, 255f)] // sentinela de placa-mãe
    [InlineData(SensorType.Temperature, 131f)]
    [InlineData(SensorType.Load, 101f)]
    [InlineData(SensorType.Load, -1f)]
    [InlineData(SensorType.Control, 150f)]
    [InlineData(SensorType.Fan, -100f)]
    [InlineData(SensorType.Temperature, -5f)]
    [InlineData(SensorType.Temperature, 0f)]
    [InlineData(SensorType.Data, -1f)]
    [InlineData(SensorType.SmallData, -1f)]
    [InlineData(SensorType.Throughput, -1f)]
    [InlineData(SensorType.Frequency, -60f)]
    [InlineData(SensorType.Energy, -1f)]
    [InlineData(SensorType.Clock, 1_000_000_000f)]
    [InlineData(SensorType.Clock, -100f)]
    [InlineData(SensorType.Power, 99_999f)]
    [InlineData(SensorType.Fan, 999_999f)]
    [InlineData(SensorType.Data, 2_000_000f)]
    [InlineData(SensorType.SmallData, 20_000_000f)]
    [InlineData(SensorType.Throughput, 2_000_000_000_000f)]
    [InlineData(SensorType.Frequency, 2_000_000_000f)]
    [InlineData(SensorType.Flow, 99_999f)]
    [InlineData(SensorType.Energy, 2_000_000_000f)]
    [InlineData(SensorType.Voltage, 999f)]
    [InlineData(SensorType.Voltage, -999f)]
    [InlineData(SensorType.Current, 99_999f)]
    [InlineData(SensorType.Factor, -1f)]
    [InlineData(SensorType.Factor, 99_999f)]
    [InlineData(SensorType.TimeSpan, -60f)]
    [InlineData(SensorType.TimeSpan, 2_000_000_000f)]
    [InlineData(SensorType.Noise, -1f)]
    [InlineData(SensorType.Noise, 999f)]
    [InlineData(SensorType.Conductivity, -1f)]
    [InlineData(SensorType.Conductivity, 2_000_000f)]
    public void Update_LeituraImplausivelViraSemLeitura(SensorType type, float value)
    {
        var row = new SensorRow { Type = type };
        row.Update(value, value, value);
        Assert.Equal("—", row.Value);
        Assert.Null(row.RawValue);
    }

    [Theory]
    [InlineData(SensorType.Temperature, 95f)]
    [InlineData(SensorType.Temperature, 130f)]
    [InlineData(SensorType.Load, 0f)]
    [InlineData(SensorType.Load, 100f)]
    [InlineData(SensorType.Fan, 0f)]
    [InlineData(SensorType.Clock, 4200f)]
    [InlineData(SensorType.Clock, 100_000f)]
    [InlineData(SensorType.Power, 2000f)]
    [InlineData(SensorType.Fan, 30_000f)]
    [InlineData(SensorType.Data, 0f)]
    [InlineData(SensorType.Data, 1_000_000f)]
    [InlineData(SensorType.SmallData, 10_000_000f)]
    [InlineData(SensorType.Throughput, 1_000_000_000_000f)]
    [InlineData(SensorType.Frequency, 1_000_000_000f)]
    [InlineData(SensorType.Flow, 10_000f)]
    [InlineData(SensorType.Energy, 1_000_000_000f)]
    [InlineData(SensorType.Voltage, -12f)]
    [InlineData(SensorType.Current, -50f)]
    [InlineData(SensorType.Factor, 1.5f)]
    [InlineData(SensorType.Factor, 0f)]
    [InlineData(SensorType.TimeSpan, 3600f)]
    [InlineData(SensorType.Noise, 45f)]
    [InlineData(SensorType.Conductivity, 500f)]
    public void Update_LeituraPlausivelPermanece(SensorType type, float value)
    {
        var row = new SensorRow { Type = type };
        row.Update(value, value, value);
        Assert.Equal(value, row.RawValue);
        Assert.NotEqual("—", row.Value);
    }

    [Fact]
    public void Update_LeituraNaoFinitaViraSemLeitura()
    {
        var row = new SensorRow { Type = SensorType.Temperature };
        row.Update(float.NaN, float.NegativeInfinity, float.PositiveInfinity);
        Assert.Equal("—", row.Value);
        Assert.Equal("—", row.Min);
        Assert.Equal("—", row.Max);
        Assert.Null(row.RawValue);
    }

    [Theory]
    [InlineData("CPU Package", "Pacote da CPU")]
    [InlineData("GPU Hot Spot", "Ponto mais quente da GPU")]
    [InlineData("Core #1", "Núcleo 1")]
    [InlineData("Core #12", "Núcleo 12")]
    [InlineData("CPU Core #3", "Núcleo 3")]
    [InlineData("P-Core #3", "Núcleo de desempenho 3")]
    [InlineData("E-Core #3", "Núcleo de eficiência 3")]
    [InlineData("GPU Memory Used", "Memória da GPU usada")]
    [InlineData("GPU Memory Total", "Memória total da GPU")]
    [InlineData("Fan #2", "Ventoinha 2")]
    [InlineData("GPU Fan", "Ventoinha da GPU")]
    [InlineData("Memory Used", "Memória usada")]
    [InlineData("Bus Speed", "Clock do barramento")]
    [InlineData("VDDC", "VDDC")]
    [InlineData("", "")]
    [InlineData(null, "")]
    public void DisplayNameFor_TraduzComunsEMantemOResto(string? name, string expected) =>
        Assert.Equal(expected, SensorRow.DisplayNameFor(name));

    [Fact]
    public void DisplayName_NaoMudaAChaveInternaName()
    {
        var row = new SensorRow { Name = "CPU Package" };
        Assert.Equal("CPU Package", row.Name);
        Assert.Equal("Pacote da CPU", row.DisplayName);
    }

}

