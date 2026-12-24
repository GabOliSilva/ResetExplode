using System.Globalization;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>Matemática do gráfico do painel e dos anéis de uso.</summary>
public sealed class DashChartMathTests
{
    [Fact]
    public void ScaleFor_PorMetrica()
    {
        Assert.Equal(new DashChartMath.Scale(20, 90),
                     DashChartMath.ScaleFor("temp", Array.Empty<double>()));
        Assert.Equal(new DashChartMath.Scale(20, 105),
                     DashChartMath.ScaleFor("temp", new[] { 60.0, 100.0 }));
        Assert.Equal(new DashChartMath.Scale(0, 100),
                     DashChartMath.ScaleFor("load", new[] { 250.0 }));
        Assert.Equal(new DashChartMath.Scale(0, 50),
                     DashChartMath.ScaleFor("power", Array.Empty<double>()));
        Assert.Equal(new DashChartMath.Scale(0, 120),
                     DashChartMath.ScaleFor("power", new[] { 100.0 }));
        // Leitura não finita não contamina a escala.
        Assert.Equal(new DashChartMath.Scale(20, 90),
                     DashChartMath.ScaleFor("temp", new[] { double.NaN, double.PositiveInfinity }));
    }

    [Fact]
    public void UnitEName_PadraoTemperatura()
    {
        Assert.Equal(" °C", DashChartMath.Unit("temp"));
        Assert.Equal("%", DashChartMath.Unit("load"));
        Assert.Equal(" W", DashChartMath.Unit("power"));
        Assert.Equal("TEMPERATURA", DashChartMath.Name(null));
        Assert.Equal("CARGA", DashChartMath.Name("load"));
        Assert.Equal("CONSUMO", DashChartMath.Name("power"));
    }

    [Fact]
    public void X_JanelaParcialOcupaLarguraToda()
    {
        // Janela cheia: primeiro na esquerda, último na direita.
        Assert.Equal(48, DashChartMath.X(0, 300, 300, 48, 598), precision: 9);
        Assert.Equal(646, DashChartMath.X(299, 300, 300, 48, 598), precision: 9);
        // Janela parcial (rodízio defeito 10): a série presente
        // ocupa a largura toda — primeira amostra na esquerda e
        // última na borda direita. A forma antiga alinhava à
        // direita com o passo da faixa inteira e a série virava
        // um fiapo no canto, com o gráfico quase todo vazio.
        Assert.Equal(646, DashChartMath.X(99, 100, 300, 48, 598), precision: 9);
        Assert.Equal(48, DashChartMath.X(0, 100, 300, 48, 598), precision: 9);
    }

    [Fact]
    public void Y_ClampENaoFinito()
    {
        var scale = new DashChartMath.Scale(20, 90);
        Assert.Equal(8, DashChartMath.Y(90, scale, 8, 140), precision: 9);       // topo
        Assert.Equal(148, DashChartMath.Y(20, scale, 8, 140), precision: 9);     // base
        Assert.Equal(78, DashChartMath.Y(55, scale, 8, 140), precision: 9);      // meio
        Assert.Equal(8, DashChartMath.Y(500, scale, 8, 140), precision: 9);      // clamp
        Assert.Equal(148, DashChartMath.Y(-10, scale, 8, 140), precision: 9);
        Assert.Equal(148, DashChartMath.Y(double.NaN, scale, 8, 140), precision: 9);
    }

    [Fact]
    public void GridValueE_TimeLabels()
    {
        var scale = new DashChartMath.Scale(20, 90);
        Assert.Equal(new[] { 20.0, 55.0, 90.0 },
                     new[] { 0, 1, 2 }.Select(k => DashChartMath.GridValue(scale, k)));
        Assert.Equal(new[] { "-5 min", "-2 min", "agora" }, DashChartMath.TimeLabels(300));
        Assert.Equal(new[] { "-1 min", "-30 s", "agora" }, DashChartMath.TimeLabels(60));
        Assert.Equal(new[] { "-30 s", "-15 s", "agora" }, DashChartMath.TimeLabels(30));
    }

    [Fact]
    public void DeltaText_VariacaoEEstados()
    {
        var inv = CultureInfo.InvariantCulture;
        Assert.Equal("+3.5 °C em 5 min", DashChartMath.DeltaText(73.5f, 70, "temp", 300, inv));
        Assert.Equal("-2% em 30 s", DashChartMath.DeltaText(40, 42, "load", 30, inv));
        // Variação que arredonda para zero não leva sinal.
        Assert.Equal("0 °C em 5 min", DashChartMath.DeltaText(70, 70, "temp", 300, inv));
        Assert.Equal("0 °C em 5 min", DashChartMath.DeltaText(69.96f, 70, "temp", 300, inv));
        Assert.Equal("sem leitura da CPU (veja o aviso no menu)",
                     DashChartMath.DeltaText(null, null, "temp", 300, inv));
        Assert.Equal("coletando…", DashChartMath.DeltaText(null, null, "load", 300, inv));
        Assert.Equal("coletando…", DashChartMath.DeltaText(70, null, "temp", 300, inv));
    }

    [Theory]
    [InlineData(50, 100, 0.5)]
    [InlineData(150, 100, 1.0)]
    [InlineData(-10, 100, 0.0)]
    [InlineData(50, 0, 0.0)]
    [InlineData(double.NaN, 100, 0.0)]
    public void UsageFraction_Guardas(double used, double total, double expected) =>
        Assert.Equal(expected, DashChartMath.UsageFraction(used, total));

    [Fact]
    public void RingArcEnd_PontosEArcoMaior()
    {
        Assert.Null(DashChartMath.RingArcEnd(0, 100, 100, 50));
        Assert.Null(DashChartMath.RingArcEnd(double.NaN, 100, 100, 50));
        var quarter = DashChartMath.RingArcEnd(0.25, 100, 100, 50)!.Value;
        Assert.Equal(150, quarter.EndX, precision: 9);
        Assert.Equal(100, quarter.EndY, precision: 9);
        Assert.False(quarter.LargeArc);
        var half = DashChartMath.RingArcEnd(0.5, 100, 100, 50)!.Value;
        Assert.Equal(100, half.EndX, precision: 9);
        Assert.Equal(150, half.EndY, precision: 9);
        Assert.False(half.LargeArc);
        Assert.True(DashChartMath.RingArcEnd(0.75, 100, 100, 50)!.Value.LargeArc);
        // 100% para em 99,99%: ponto perto do topo, sem fechar o arco.
        var full = DashChartMath.RingArcEnd(1, 100, 100, 50)!.Value;
        Assert.True(full.LargeArc);
        Assert.Equal(50, full.EndY, precision: 2);
    }

    [Fact]
    public void Header_ValorAtualEVariacao()
    {
        var inv = CultureInfo.InvariantCulture;
        var header = DashChartMath.Header(
            new float?[] { null, 60f, 65.5f }, new float?[] { 50f, 55f, null },
            "temp", 300, inv);
        Assert.Equal("CPU · TEMPERATURA", header.Label);
        Assert.Equal("65.5 °C", header.CpuValue);
        Assert.Equal("—", header.GpuValue);
        // Rodízio defeito 10: duas leituras consecutivas (1 s) não
        // geram variação — é o transitório de entrada da leitura,
        // não tendência; a variação exige o período mínimo de
        // leituras consecutivas (RodizioGraficoGuardTests cobre a
        // variação real com sequência longa). A forma antiga
        // fixava "+5.5 °C em 1 s" aqui.
        Assert.Equal("coletando…", header.Delta);
    }

    [Fact]
    public void Header_SemDadosEMetricaDesconhecida()
    {
        var inv = CultureInfo.InvariantCulture;
        var header = DashChartMath.Header(
            Array.Empty<float?>(), Array.Empty<float?>(), "outra", 60, inv);
        Assert.Equal("CPU · TEMPERATURA", header.Label);
        Assert.Equal("—", header.CpuValue);
        Assert.Equal("—", header.GpuValue);
        var load = DashChartMath.Header(
            new float?[] { 42f }, new float?[] { 98f }, "load", 60, inv);
        Assert.Equal("CPU · CARGA", load.Label);
        Assert.Equal("42%", load.CpuValue);
        Assert.Equal("98%", load.GpuValue);
    }


    [Fact]
    public void Header_SemLeituraDistingueColetandoDeSemLeitura()
    {
        var inv = CultureInfo.InvariantCulture;
        var coletando = DashChartMath.Header(
            Array.Empty<float?>(), Array.Empty<float?>(), "temp", 60, inv);
        Assert.Equal("Coletando leituras…", coletando.Note);

        var semLeitura = DashChartMath.Header(
            new float?[] { null, null }, new float?[] { null }, "temp", 60, inv);
        Assert.Equal("Sem leitura nesta métrica por enquanto", semLeitura.Note);
        Assert.Equal("—", semLeitura.CpuValue);

        var comLeitura = DashChartMath.Header(
            new float?[] { 55f }, new float?[] { null }, "temp", 60, inv);
        Assert.Equal("", comLeitura.Note);
    }

    [Fact]
    public void GridLabelEPosicoes()
    {
        var inv = CultureInfo.InvariantCulture;
        Assert.Equal("90°C", DashChartMath.GridLabel(90, "temp", inv));
        Assert.Equal("100%", DashChartMath.GridLabel(99.6, "load", inv));
        // Rótulo de tempo: centrado, limitado às bordas.
        Assert.Equal(48, DashChartMath.TimeLabelLeft(48, 400, 0, 40, 448));
        Assert.Equal(228, DashChartMath.TimeLabelLeft(48, 400, 1, 40, 448));
        Assert.Equal(408, DashChartMath.TimeLabelLeft(48, 400, 2, 40, 448));
        // O balão do valor atual saiu na refação Mac da Visão
        // geral (fatia PageDash; o valor mora na legenda) e a
        // BubblePos foi removida junto — sem código morto.
    }

    [Fact]
    public void GridValue4_QuatroLinhas()
    {
        var scale = new DashChartMath.Scale(20, 90);
        Assert.Equal(20.0, DashChartMath.GridValue4(scale, 0), precision: 9);
        Assert.Equal(43.333333333, DashChartMath.GridValue4(scale, 1), precision: 9);
        Assert.Equal(66.666666667, DashChartMath.GridValue4(scale, 2), precision: 9);
        Assert.Equal(90.0, DashChartMath.GridValue4(scale, 3), precision: 9);
    }

    [Fact]
    public void SmoothSegments_PassaPelosPontosEDentroDoEnvelope()
    {
        var pts = new[]
        {
            new DashChartMath.ChartPoint(0, 100),
            new DashChartMath.ChartPoint(10, 40),
            new DashChartMath.ChartPoint(20, 80),
            new DashChartMath.ChartPoint(30, 20),
        };
        var segs = DashChartMath.SmoothSegments(pts);
        Assert.Equal(3, segs.Count);
        // Cada segmento termina no ponto original seguinte:
        // a curva passa pelos pontos, extremos preservados.
        for (int i = 0; i < segs.Count; i++)
            Assert.Equal(pts[i + 1], segs[i].End);
        // Pontos de controle dentro do envelope das leituras.
        double min = pts.Min(p => p.Y), max = pts.Max(p => p.Y);
        foreach (var s in segs)
        {
            Assert.InRange(s.C1.Y, min, max);
            Assert.InRange(s.C2.Y, min, max);
        }
        // Menos de 2 pontos: nenhum segmento.
        Assert.Empty(DashChartMath.SmoothSegments(Array.Empty<DashChartMath.ChartPoint>()));
        Assert.Empty(DashChartMath.SmoothSegments(new[] { pts[0] }));
        var dois = DashChartMath.SmoothSegments(new[] { pts[0], pts[1] });
        Assert.Single(dois);
        Assert.Equal(pts[1], dois[0].End);
    }

    [Fact]
    public void SmoothSegments_ControlesDentroDoEnvelopeDeCadaSegmento()
    {
        // Correção do ALTO 2 da revisão da PR #1233: o envelope
        // vigiado é o de CADA segmento (extremos dele), não o
        // global da série. No conjunto abaixo, o Catmull-Rom
        // puro punha o C1 do segmento 40→80 em 36,7 — abaixo
        // dos dois extremos; grampeado, ele para em 40.
        var pts = new[]
        {
            new DashChartMath.ChartPoint(0, 100),
            new DashChartMath.ChartPoint(10, 40),
            new DashChartMath.ChartPoint(20, 80),
            new DashChartMath.ChartPoint(30, 20),
        };
        var segs = DashChartMath.SmoothSegments(pts);
        Assert.Equal(3, segs.Count);
        for (int i = 0; i < segs.Count; i++)
        {
            double lo = Math.Min(pts[i].Y, pts[i + 1].Y);
            double hi = Math.Max(pts[i].Y, pts[i + 1].Y);
            Assert.InRange(segs[i].C1.Y, lo, hi);
            Assert.InRange(segs[i].C2.Y, lo, hi);
        }
        Assert.Equal(40.0, segs[1].C1.Y, precision: 9);
        // Caso em degrau (10, 0, 0): sem o grampo, o controle
        // do primeiro segmento ia a −1,67 — fora até do
        // envelope dos vizinhos. Grampeado, fica em [0, 10] no
        // primeiro segmento e em [0, 0] no segundo.
        var degrau = new[]
        {
            new DashChartMath.ChartPoint(0, 10),
            new DashChartMath.ChartPoint(10, 0),
            new DashChartMath.ChartPoint(20, 0),
        };
        var segsDegrau = DashChartMath.SmoothSegments(degrau);
        Assert.Equal(2, segsDegrau.Count);
        Assert.InRange(segsDegrau[0].C1.Y, 0, 10);
        Assert.InRange(segsDegrau[0].C2.Y, 0, 10);
        Assert.Equal(0.0, segsDegrau[1].C1.Y, precision: 9);
        Assert.Equal(0.0, segsDegrau[1].C2.Y, precision: 9);
    }

    [Fact]
    public void Y_EscalaDegeneradaCaiNaBaseSemNaN()
    {
        // YMax == YMin: 0/0 era NaN; YMax < YMin invertia a coordenada.
        Assert.Equal(148, DashChartMath.Y(30, new DashChartMath.Scale(30, 30), 8, 140));
        Assert.Equal(148, DashChartMath.Y(30, new DashChartMath.Scale(90, 20), 8, 140));
        Assert.Equal(148, DashChartMath.Y(30, new DashChartMath.Scale(double.NaN, 90), 8, 140));
    }
}
