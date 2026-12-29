using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Onda 1, PR3 (My Home "Explodida", fatia 1: arte + caixas —
/// Direção A, Conceito 1 do estudo de design 2026-12-24): o
/// gabinete deixa de ser a cena plana montada e passa a vista
/// explodida — chassi esvaziado ao fundo, peças deslocadas para
/// fora nos eixos combinados, ventoinhas do gabinete puxadas para
/// a direita e o vidro como camada própria à frente. As caixas do
/// núcleo acompanham as peças (a caixa é o retângulo exato da peça
/// na arte), e os centros das ventoinhas de ponto casam com as
/// ventoinhas desenhadas na página. O notebook não muda.
/// </summary>
public sealed class Onda1ExplodidaGuardTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static MyHomePointInput Ok(string text) =>
        new(Exists: true, StructuralAbsence: false, Loading: false,
            Error: false, Fresh: true, MainText: text,
            Health: MyHomePointHealth.Normal, ErrorText: null);

    private static MyHomeViewState Gabinete() =>
        MyHomePagePresentation.Build(NotebookKind.Desktop, new MyHomeReadings(
            Cpu: Ok("62 °C"), Gpu: Ok("55 °C"), Board: Ok("48 °C"),
            Ram: Ok("62 %"), Disk: Ok("71 %"), Battery: null, Network: null,
            Fans: new[]
            {
                new MyHomeFanInput(false, Ok("1.120 rpm")),
                new MyHomeFanInput(false, Ok("980 rpm")),
                new MyHomeFanInput(true, Ok("900 rpm")),
            }));

    private static MyHomePoint Ponto(MyHomeViewState s, string key) =>
        s.Points.Single(p => p.Key == key);

    [Fact]
    public void Pecas_ForaDasPosicoesDaCenaPlana()
    {
        var s = Gabinete();
        var board = Ponto(s, "placa-mae");
        var cpu = Ponto(s, "cpu");
        var gpu = Ponto(s, "gpu");
        var disco = Ponto(s, "disco");
        // CPU explodiu para cima da placa; GPU para a esquerda dela;
        // disco para a direita, fora do chassi (que termina em 700).
        Assert.True(cpu.BoxY < board.BoxY, "CPU devia estar acima da placa");
        Assert.True(gpu.BoxX < board.BoxX, "GPU devia estar à esquerda da placa");
        Assert.True(disco.BoxX >= 650 && disco.BoxX + disco.BoxWidth > 700,
            "disco devia estar puxado para a direita, além do chassi");
    }

    [Fact]
    public void VentoinhasDePonto_CasamComAsDesenhadas()
    {
        var s = Gabinete();
        var centros = s.Points
            .Where(p => p.Key.StartsWith("ventoinha-placa", StringComparison.Ordinal))
            .Select(p => (p.AnchorX, p.AnchorY))
            .ToHashSet();
        Assert.Contains((748d, 112d), centros);
        Assert.Contains((748d, 256d), centros);
        string pagina = File.ReadAllText(Path.Combine(Raiz, "MyHomePage.xaml"));
        Assert.Contains("TranslateTransform X=\"748\" Y=\"112\"", pagina);
        Assert.Contains("TranslateTransform X=\"748\" Y=\"256\"", pagina);
        Assert.Contains("TranslateTransform X=\"748\" Y=\"400\"", pagina);
    }

    [Fact]
    public void Vidro_CamadaPropriaNaArteENaPagina()
    {
        string arte = File.ReadAllText(Path.Combine(Raiz, "MyHomeArt.xaml"));
        string pagina = File.ReadAllText(Path.Combine(Raiz, "MyHomePage.xaml"));
        Assert.Contains("MyHomeArtGabineteVidroGeometry", arte);
        Assert.Contains("MyHomeArtGabineteVidroGeometry", pagina);
    }
}
