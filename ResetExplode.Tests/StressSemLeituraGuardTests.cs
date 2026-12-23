using System.Globalization;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Frente MF-STRESS-SEM-LEITURA (rodízio de 2026-12-22, análise
/// profunda dos prints, 23:57, observação c3): no Teste de estresse,
/// o cartão CONSUMO CPU mostrava "—" com "carga 2 %" logo abaixo —
/// honesto sem elevação, mas o traço solitário ao lado de um dado real
/// do mesmo cartão parecia erro. Causa provada por leitura:
/// StressPresentation.PanelTexts devolvia "—" para consumo sem
/// leitura (Power), o mesmo símbolo de "nada aqui" dos cartões cuja
/// linha secundária também está vazia. Correção: consumo (CPU e GPU)
/// sem leitura se diz "sem leitura" por extenso — estado SEM LEITURA
/// desenhado, como no restante do app — e os valores iniciais do XAML
/// nascem com o mesmo texto. Com leitura, o número segue igual.
/// </summary>
public sealed class StressSemLeituraGuardTests
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private static string Raiz => GuardasContencaoTests.RaizPublica();

    [Fact]
    public void ConsumoSemLeitura_DizSemLeitura()
    {
        var p = StressPresentation.PanelTexts(
            70f, 85f, 2f, null,
            60f, 80f, null, "Power", false, 0, 0, Inv);
        Assert.Equal("sem leitura", p.Power);
        Assert.Equal("sem leitura", p.GpuPower);
        // A carga real do mesmo cartão continua aparecendo.
        Assert.Equal("carga 2 %", p.Load);
    }

    [Fact]
    public void ConsumoNaoFinitoOuNegativo_DizSemLeitura()
    {
        var p = StressPresentation.PanelTexts(
            null, 0, null, float.NaN,
            null, 0, -1f, null, false, 0, 0, Inv);
        Assert.Equal("sem leitura", p.Power);
        Assert.Equal("sem leitura", p.GpuPower);
    }

    [Fact]
    public void ConsumoComLeitura_SegueNumero()
    {
        var p = StressPresentation.PanelTexts(
            70f, 85f, 50f, 120.5f,
            60f, 80f, 220f, "Power", false, 0, 0, Inv);
        Assert.Equal("120.5 W", p.Power);
        Assert.Equal("220 W", p.GpuPower);
    }

    [Fact]
    public void Xaml_ConsumosNascemSemLeitura()
    {
        string xaml = File.ReadAllText(Path.Combine(Raiz, "MainWindow.xaml"))
            .Replace("\r\n", "\n");
        Assert.Contains("x:Name=\"StPower\" Text=\"sem leitura\"", xaml, StringComparison.Ordinal);
        Assert.Contains("x:Name=\"StGpuPower\" Text=\"sem leitura\"", xaml, StringComparison.Ordinal);
    }
}
