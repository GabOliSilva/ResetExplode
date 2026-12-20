using System.Globalization;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>Regras puras do painel e da coleta do overlay.</summary>
public sealed class DashOverlayRulesTests
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    private const long Gb = 1073741824L;

    [Fact]
    public void BuffersLimitados()
    {
        var list = new List<int>();
        for (int i = 0; i < 5; i++) DashOverlayRules.AddBounded(list, i, 3);
        Assert.Equal(new[] { 2, 3, 4 }, list);
        var events = new List<int>();
        for (int i = 0; i < 5; i++) DashOverlayRules.InsertBounded(events, i, 3);
        Assert.Equal(new[] { 4, 3, 2 }, events);
    }

    [Fact]
    public void TextosDoPainel()
    {
        Assert.Equal("70 °C", DashOverlayRules.FormatValue(70.4f, "0", " °C", Inv));
        Assert.Equal("—", DashOverlayRules.FormatValue(null, "0", " °C", Inv));
        Assert.Equal("32 GB instalados", DashOverlayRules.RamModel(32 * Gb, Inv));
        Assert.Equal("75 %", DashOverlayRules.RamLoadText(24 * Gb, 32 * Gb, Inv));
        Assert.Equal("24.0 GB", DashOverlayRules.RamUsedText(24 * Gb, Inv));
        Assert.Equal("SSD X", DashOverlayRules.DiskModel("SSD X", "SSD"));
        Assert.Equal("SSD", DashOverlayRules.DiskModel("", "SSD"));
        var hero = DashOverlayRules.MemHero(32 * Gb, 8 * Gb, Inv);
        Assert.Equal("24.0 GB", hero.Hero);
        Assert.Contains("32 GB instalados", hero.Sub);
        Assert.Equal(("—", ""), DashOverlayRules.MemHero(0, 0, Inv));
        Assert.Equal(86, DashOverlayRules.RingRadius(0));
        Assert.Equal(42, DashOverlayRules.RingRadius(2));
        Assert.Equal("75 %", DashOverlayRules.PercentText(0.75, Inv));
    }

    [Fact]
    public void SaudeEIntervalo()
    {
        var now = new DateTime(2026, 12, 13, 8, 5, 0);
        Assert.True(DashOverlayRules.HealthDue(true, now, now));
        Assert.False(DashOverlayRules.HealthDue(false, now.AddSeconds(-30), now));
        Assert.True(DashOverlayRules.HealthDue(false, now.AddSeconds(-61), now));
        Assert.Equal(300, DashOverlayRules.RangeSeconds(null));
        Assert.Equal(300, DashOverlayRules.RangeSeconds("abc"));
        Assert.Equal(900, DashOverlayRules.RangeSeconds("900"));
    }

    [Fact]
    public void Overlay_SelecaoSensorEFallbacks()
    {
        var defaults = () => new HashSet<string> { "fps" };
        Assert.Equal(new HashSet<string> { "fps" },
            DashOverlayRules.InitialSelection(null, defaults));
        Assert.Empty(DashOverlayRules.InitialSelection(new List<string>(), defaults));
        var saved = new List<string> { "fps", "graph" };
        var selection = DashOverlayRules.InitialSelection(saved, defaults);
        selection.Add("low1");
        Assert.Equal(2, saved.Count); // cópia: não mexe na lista salva

        var rows = new[]
        {
            ("RTX", "Load", "GPU Core", (float?)99),
            ("RTX", "Temperature", "GPU Hot Spot", (float?)80),
            ("Outra", "Load", "GPU Core", (float?)10),
            ("RTX", "Fan", "GPU Fan 1", (float?)1200),
            ("RTX", "Voltage", "GPU Core", (float?)null),
        };
        Assert.Equal(99f, DashOverlayRules.PickGpuSensor(rows, "RTX", "Load", "GPU Core"));
        Assert.Equal(1200f, DashOverlayRules.PickGpuSensor(rows, "RTX", "Fan", "GPU Fan", true));
        Assert.Null(DashOverlayRules.PickGpuSensor(rows, "RTX", "Voltage", "GPU Core"));

        Assert.Equal((uint)2800, DashOverlayRules.ClockFallback(2800, 2000));
        Assert.Equal((uint)2000, DashOverlayRules.ClockFallback(null, 2000.9f));
        Assert.Null(DashOverlayRules.ClockFallback(null, 0));
        Assert.Equal((8.0, 16.0), DashOverlayRules.VramFromNvml(8UL * 1073741824, 16UL * 1073741824));
        Assert.Null(DashOverlayRules.VramFromNvml(0, 0));
        Assert.Equal((8.0, 16.0), DashOverlayRules.VramFromLhm(8192, 16384));
        Assert.Null(DashOverlayRules.VramFromLhm(8192, 0));
        Assert.Equal(24.0, DashOverlayRules.RamUsedGb(32 * Gb, 8 * Gb));
        Assert.Null(DashOverlayRules.RamUsedGb(0, 0));
    }

    [Fact]
    public void PickFreshGpuSensor_LinhaVelhaNaoViraValorCongelado()
    {
        var rows = new[]
        {
            ("RTX", "Temperature", "GPU Hot Spot", (float?)91, false),
            ("RTX", "Temperature", "GPU Hot Spot", (float?)72, true),
            ("RTX", "Voltage", "GPU Core", (float?)1.1, false),
        };
        // A linha velha é pulada e a fresca, com o mesmo nome, é usada.
        Assert.Equal(72f, DashOverlayRules.PickFreshGpuSensor(
            rows, "RTX", "Temperature", "GPU Hot Spot"));
        // Só linha velha = sem leitura, nunca o valor congelado.
        Assert.Null(DashOverlayRules.PickFreshGpuSensor(
            rows, "RTX", "Voltage", "GPU Core"));
    }

    [Fact]
    public void NaoFinitoENegativoViramAusencia()
    {
        var culture = System.Globalization.CultureInfo.InvariantCulture;
        Assert.Equal("—", DashOverlayRules.FormatValue(float.NaN, "0", " °C", culture));
        Assert.Equal("—", DashOverlayRules.PercentText(double.NaN, culture));
        Assert.Null(DashOverlayRules.ClockFallback(null, float.PositiveInfinity));
        // NVML implausível não bloqueia o LHM nem aparece no overlay.
        Assert.Equal((uint)2000, DashOverlayRules.ClockFallback(0, 2000));
        Assert.Equal((uint)2000, DashOverlayRules.ClockFallback(uint.MaxValue, 2000));
        Assert.Null(DashOverlayRules.ClockFallback(uint.MaxValue, null));
        Assert.Equal((16.0, 16.0), DashOverlayRules.VramFromNvml(20UL << 30, 16UL << 30));
        Assert.Null(DashOverlayRules.VramFromNvml(0, ulong.MaxValue));
        Assert.Equal((16.0, 16.0), DashOverlayRules.VramFromLhm(20480, 16384));
        Assert.Null(DashOverlayRules.VramFromLhm(0, float.MaxValue));
        Assert.Null(DashOverlayRules.VramFromLhm(float.NaN, 16384));
        Assert.Null(DashOverlayRules.RamUsedGb(32 * Gb, 40 * Gb));
        var rows = new[] { ("RTX", "Fan", "GPU Fan", (float?)float.NaN) };
        Assert.Null(DashOverlayRules.PickGpuSensor(rows, "RTX", "Fan", "GPU Fan"));
    }

    [Fact]
    public void Ram_ImplausivelNaoVazaNegativo()
    {
        Assert.Equal("0.0 GB", DashOverlayRules.MemHero(32 * Gb, 40 * Gb, Inv).Hero);
        Assert.Equal("32.0 GB", DashOverlayRules.MemHero(32 * Gb, -8 * Gb, Inv).Hero);
        Assert.Equal("—", DashOverlayRules.RamModel(-32 * Gb, Inv));
        Assert.Equal("—", DashOverlayRules.RamUsedText(-1, Inv));
    }

    [Fact]
    public void VramFraction_SemLeituraNaoViraZero()
    {
        Assert.Null(DashOverlayRules.VramFraction(null));
        Assert.Null(DashOverlayRules.VramFraction((0, 0)));
        Assert.Null(DashOverlayRules.VramFraction((double.NaN, 8)));
        Assert.Equal(0.5, DashOverlayRules.VramFraction((4, 8))!.Value, precision: 6);
        Assert.Equal(1, DashOverlayRules.VramFraction((9, 8))!.Value, precision: 6);
    }

    [Fact]
    public void GpuTempPill_UsaOLimiarTermicoDaCasa()
    {
        // Sem leitura, estado nenhum é afirmado.
        Assert.Equal(DashPillState.None, DashOverlayRules.GpuTempPill(null));
        Assert.Equal(DashPillState.None, DashOverlayRules.GpuTempPill(float.NaN));
        // Abaixo do limiar da casa (88 °C), OK; nele ou acima, Atenção.
        Assert.Equal(DashPillState.Ok, DashOverlayRules.GpuTempPill(44f));
        Assert.Equal(DashPillState.Ok, DashOverlayRules.GpuTempPill(87.9f));
        Assert.Equal(DashPillState.Attention, DashOverlayRules.GpuTempPill(88f));
        Assert.Equal(DashPillState.Attention, DashOverlayRules.GpuTempPill(95f));
    }

    [Fact]
    public void DiskSpacePill_UsaOCriterioDeDiscoQuaseCheioDaCasa()
    {
        // Uso alto com folga de verdade (14% livres, 64 GB) não é
        // atenção: o critério da casa é 5% ou 2 GB livres.
        Assert.Equal(DashPillState.None,
            DashOverlayRules.DiskSpacePill(0.14, 64 * Gb));
        Assert.Equal(DashPillState.None,
            DashOverlayRules.DiskSpacePill(0.20, 30 * Gb));
        Assert.Equal(DashPillState.Attention,
            DashOverlayRules.DiskSpacePill(0.05, 30 * Gb));
        Assert.Equal(DashPillState.Attention,
            DashOverlayRules.DiskSpacePill(0.20, 1 * Gb));
        Assert.Equal(DashPillState.None,
            DashOverlayRules.DiskSpacePill(double.NaN, 0));
    }
}
