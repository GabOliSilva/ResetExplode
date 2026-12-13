using Xunit;

namespace ResetExplode.Tests;

/// <summary>Geometria dos gráficos de temperatura e de frametime.</summary>
public sealed class ChartGeometryTests
{
    [Fact]
    public void Temperature_AreaPequena_NadaADesenhar()
    {
        Assert.Null(ChartGeometry.Temperature(49, 100, 95, 88,
                                              new List<double>(), new List<double>(), 300));
        Assert.Null(ChartGeometry.Temperature(400, 39, 95, 88,
                                              new List<double>(), new List<double>(), 300));
    }

    [Fact]
    public void Temperature_EscalaGradeELimites()
    {
        var layout = ChartGeometry.Temperature(436, 112, 95, 88,
                                               new List<double>(), new List<double>(), 300)!;
        // Escala 20..110: grade a cada 20, do topo (110) à base (20).
        Assert.Equal(new[] { 20.0, 40.0, 60.0, 80.0, 100.0 },
                     layout.Ticks.Select(t => t.Value));
        Assert.True(layout.Ticks[0].Y > layout.Ticks[^1].Y);
        // Limite da CPU acima do da GPU fica mais alto no gráfico (Y menor).
        Assert.True(layout.CpuLimitY < layout.GpuLimitY);
        Assert.Empty(layout.Cpu);
        Assert.Empty(layout.Gpu);
    }

    [Fact]
    public void Temperature_LimiteAltoExpandeEscala()
    {
        var layout = ChartGeometry.Temperature(436, 112, 120, 88,
                                               new List<double>(), new List<double>(), 300)!;
        Assert.Contains(layout.Ticks, t => t.Value == 120);
    }

    [Fact]
    public void Temperature_SerieAlinhadaADireitaEClamp()
    {
        var cpu = new List<double> { 20, 65, 500 };
        var layout = ChartGeometry.Temperature(436, 112, 95, 88, cpu, new List<double> { 70 }, 300)!;
        Assert.Equal(3, layout.Cpu.Count);
        // Última amostra na borda direita; primeira perto dela (janela parcial).
        Assert.Equal(436, layout.Cpu[^1].X, precision: 9);
        Assert.True(layout.Cpu[0].X > 400);
        // 20 °C na base, 500 °C cortado no topo.
        Assert.Equal(layout.Top + layout.PlotHeight, layout.Cpu[0].Y, precision: 9);
        Assert.Equal(layout.Top, layout.Cpu[^1].Y, precision: 9);
        Assert.Empty(layout.Gpu); // 1 ponto não desenha linha
    }

    [Fact]
    public void FrameTimes_SerieConstanteNaMetade()
    {
        var points = ChartGeometry.FrameTimes(new List<double> { 16.7, 16.7, 16.7 }, 200, 42);
        Assert.Equal(3, points.Count);
        Assert.Equal(0, points[0].X);
        Assert.Equal(200, points[^1].X);
        // Escala = dobro da média: valor constante fica na metade da altura.
        Assert.All(points, p => Assert.Equal(21, p.Y, precision: 9));
    }

    [Fact]
    public void FrameTimes_PicoCortadoNoTopo()
    {
        var points = ChartGeometry.FrameTimes(new List<double> { 10, 10, 100 }, 200, 42);
        Assert.Equal(1, points[^1].Y, precision: 9);
        Assert.True(points[0].Y > points[^1].Y);
    }

    [Fact]
    public void FrameTimes_Degenerados()
    {
        Assert.Empty(ChartGeometry.FrameTimes(null, 200, 42));
        Assert.Empty(ChartGeometry.FrameTimes(new List<double> { 16.7 }, 200, 42));
        Assert.Empty(ChartGeometry.FrameTimes(new List<double> { 0, 0, 0 }, 200, 42));
        Assert.Empty(ChartGeometry.FrameTimes(new List<double> { double.NaN, double.NaN }, 200, 42));
        // Um NaN no meio cai na base, sem contaminar os demais pontos.
        var points = ChartGeometry.FrameTimes(new List<double> { 16.7, double.NaN, 16.7 }, 200, 42);
        Assert.Equal(41, points[1].Y, precision: 9);
        Assert.All(points, p => Assert.True(double.IsFinite(p.Y)));
    }
}
