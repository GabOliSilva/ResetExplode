using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Reconstrução do My Home (defeito 9 do rodízio de 2026-12-23:
/// Gabriel — "todo quebrado e sem funcionar"). O diagnóstico, com
/// evidência de código, está no checkpoint do goal: (1) a silhueta
/// do gabinete é um Path só com subcaminhos de construção
/// sobrepostos (retângulo que vaza do contorno, diagonal do "vidro"
/// cortando o gabinete, idem a diagonal da tela do notebook);
/// (2) ventoinhas do topo desenhadas FORA do gabinete e 6
/// ventoinhas desenhadas contra no máximo 3 caixas de ponto reais;
/// (3) armazenamento desenhado SOBRE a fonte (caixa do disco do
/// núcleo também intersecta a região da fonte); (4) ponto de 10 px
/// em botão de 32 — alvo quase invisível e nenhuma leitura junto
/// ao ponto no desenho. Estas guardas prendem a geometria nova:
/// caixas do núcleo dentro do palco e casadas com a arte, arte
/// dentro do contorno e sem peças sobrepostas, ventoinhas
/// desenhadas inteiras dentro do gabinete e ponto com alvo e
/// miolo de verdade, com a leitura escrita junto ao ponto.
/// </summary>
public sealed class MyHomeReconstrucaoGuardTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static readonly XNamespace Ns =
        XNamespace.Get("http://schemas.microsoft.com/winfx/2006/xaml/presentation");
    private static readonly XNamespace XNs =
        XNamespace.Get("http://schemas.microsoft.com/winfx/2006/xaml");

    private static MyHomePointInput Ok(string text) =>
        new(Exists: true, StructuralAbsence: false, Loading: false,
            Error: false, Fresh: true, MainText: text,
            Health: MyHomePointHealth.Normal, ErrorText: null);

    private static MyHomeReadings GabineteCompleto() => new(
        Cpu: Ok("62 °C"), Gpu: Ok("55 °C"), Board: Ok("48 °C"),
        Ram: Ok("62 %"), Disk: Ok("71 %"), Battery: null, Network: null,
        Fans: new[]
        {
            new MyHomeFanInput(false, Ok("1.120 rpm")),
            new MyHomeFanInput(false, Ok("980 rpm")),
            new MyHomeFanInput(true, Ok("900 rpm")),
        });

    private static MyHomeReadings NotebookCompleto() => new(
        Cpu: Ok("70 °C"), Gpu: Ok("65 °C"), Board: null,
        Ram: Ok("55 %"), Disk: Ok("40 %"), Battery: Ok("87 %"),
        Network: Ok("Wi-Fi"),
        Fans: new[]
        {
            new MyHomeFanInput(false, Ok("2.100 rpm")),
            new MyHomeFanInput(true, Ok("1.800 rpm")),
        });

    // ---- Caixas do núcleo: palco, tamanho e casamento ----

    [Fact]
    public void Caixas_DentroDoPalcoComTamanhoMinimo()
    {
        foreach (var state in new[]
        {
            MyHomePagePresentation.Build(NotebookKind.Desktop, GabineteCompleto()),
            MyHomePagePresentation.Build(NotebookKind.Notebook, NotebookCompleto()),
        })
        {
            Assert.NotEmpty(state.Points);
            foreach (var p in state.Points)
            {
                Assert.True(p.BoxX >= 0 && p.BoxY >= 0
                    && p.BoxX + p.BoxWidth <= 880 && p.BoxY + p.BoxHeight <= 560,
                    $"Caixa fora do palco: {p.Key}");
                Assert.True(p.BoxWidth >= 26 && p.BoxHeight >= 26,
                    $"Caixa pequena demais para a peça: {p.Key}");
            }
        }
    }

    [Fact]
    public void Gabinete_AncorasDistintasSeparadasPor48()
    {
        var state = MyHomePagePresentation.Build(
            NotebookKind.Desktop, GabineteCompleto());
        var anchors = state.Points.Select(p => (p.Key, p.AnchorX, p.AnchorY)).ToList();
        for (int i = 0; i < anchors.Count; i++)
        for (int j = i + 1; j < anchors.Count; j++)
        {
            double dx = anchors[i].AnchorX - anchors[j].AnchorX;
            double dy = anchors[i].AnchorY - anchors[j].AnchorY;
            Assert.True(Math.Sqrt(dx * dx + dy * dy) >= 48,
                $"Âncoras coladas: {anchors[i].Key} x {anchors[j].Key}");
        }
    }

    [Fact]
    public void Gabinete_CaixaDoDiscoNaoIntersectaARegiaoDaFonte()
    {
        // Região da fonte no desenho do gabinete: (78,418)-(258,512).
        var state = MyHomePagePresentation.Build(
            NotebookKind.Desktop, GabineteCompleto());
        var disk = state.Points.Single(p => p.Key == "disco");
        bool intersecta = disk.BoxX < 258 && disk.BoxX + disk.BoxWidth > 78
            && disk.BoxY < 512 && disk.BoxY + disk.BoxHeight > 418;
        Assert.False(intersecta,
            "A caixa do disco caiu sobre a região da fonte no desenho");
    }

    [Fact]
    public void Gabinete_VentoinhaDaGpuDentroDaCaixaDaGpu()
    {
        var state = MyHomePagePresentation.Build(
            NotebookKind.Desktop, GabineteCompleto());
        var gpu = state.Points.Single(p => p.Key == "gpu");
        var fan = state.Points.Single(p => p.Key == "ventoinha-gpu");
        Assert.True(fan.BoxX >= gpu.BoxX && fan.BoxY >= gpu.BoxY
            && fan.BoxX + fan.BoxWidth <= gpu.BoxX + gpu.BoxWidth
            && fan.BoxY + fan.BoxHeight <= gpu.BoxY + gpu.BoxHeight,
            "A ventoinha da placa de vídeo precisa morar dentro da caixa da placa");
    }

    // ---- Arte: contorno limpo e peças sem sobreposição ----

    private static XDocument Arte() =>
        XDocument.Load(Path.Combine(Raiz, "MyHomeArt.xaml"));

    private static string Geometria(string chave) =>
        Arte().Descendants(Ns + "StreamGeometry")
            .Single(g => g.Attribute(XNs + "Key")!.Value == chave).Value;

    /// <summary>Pontos de uma geometria: comandos M/L contribuem os
    /// pares; o arco (A) contribui só o par final dos 7 parâmetros;
    /// Z não contribui. Suficiente para as geometrias da arte, que
    /// só usam M, L, A e Z.</summary>
    private static List<(double X, double Y)> PontosDe(string geometria)
    {
        var tokens = Regex.Matches(geometria, "[A-Za-z]|-?\\d+(?:\\.\\d+)?")
            .Select(m => m.Value).ToList();
        var pontos = new List<(double X, double Y)>();
        double Num(string s) => double.Parse(s, CultureInfo.InvariantCulture);
        int i = 0;
        while (i < tokens.Count)
        {
            string t = tokens[i++];
            if (t is "M" or "L")
            {
                while (i + 1 < tokens.Count && !char.IsLetter(tokens[i][0]))
                {
                    pontos.Add((Num(tokens[i]), Num(tokens[i + 1])));
                    i += 2;
                }
            }
            else if (t is "A")
            {
                while (i + 6 < tokens.Count && !char.IsLetter(tokens[i][0]))
                {
                    pontos.Add((Num(tokens[i + 5]), Num(tokens[i + 6])));
                    i += 7;
                }
            }
        }
        return pontos;
    }

    private static (double MinX, double MinY, double MaxX, double MaxY) CaixaDe(string chave)
    {
        var pts = PontosDe(Geometria(chave));
        return (pts.Min(p => p.X), pts.Min(p => p.Y),
            pts.Max(p => p.X), pts.Max(p => p.Y));
    }

    [Fact]
    public void Arte_SilhuetaDoGabineteSemPontoForaDoContorno()
    {
        // O contorno externo do gabinete é (62,46)-(818,528):
        // nenhum subcaminho de construção pode vazar dele.
        foreach (var (x, y) in PontosDe(Geometria("MyHomeArtGabineteGeometry")))
        {
            Assert.True(x >= 62 && x <= 818 && y >= 46 && y <= 528,
                $"Ponto da silhueta fora do contorno: ({x}, {y})");
        }
    }

    [Fact]
    public void Arte_ArmazenamentoNaoIntersectaAFonte()
    {
        var arm = CaixaDe("MyHomeArtGabineteArmazenamentoGeometry");
        var fonte = CaixaDe("MyHomeArtGabineteFonteGeometry");
        bool intersecta = arm.MinX < fonte.MaxX && arm.MaxX > fonte.MinX
            && arm.MinY < fonte.MaxY && arm.MaxY > fonte.MinY;
        Assert.False(intersecta,
            "Armazenamento e fonte desenhados um sobre o outro");
    }

    [Fact]
    public void Arte_TelaDoNotebookSemDiagonalERedeDentroDaBase()
    {
        // Cada subcaminho da tela é um retângulo alinhado aos eixos
        // (no máximo 2 valores distintos de X): a diagonal antiga
        // tinha 3 e cortava a tela inteira.
        string tela = Geometria("MyHomeArtNotebookTelaGeometry");
        foreach (string sub in tela.Split('M', StringSplitOptions.RemoveEmptyEntries))
        {
            var pts = PontosDe("M" + sub);
            if (pts.Count == 0) continue;
            Assert.True(pts.Select(p => p.X).Distinct().Count() <= 2,
                "Subcaminho diagonal na tela do notebook");
        }
        // A base do notebook termina em y=488: a rede não vaza dela.
        var rede = CaixaDe("MyHomeArtNotebookRedeGeometry");
        Assert.True(rede.MaxY <= 488,
            $"Rede fora da base do notebook: MaxY={rede.MaxY}");
    }

    // ---- Página: ventoinhas desenhadas e ponto de verdade ----

    [Fact]
    public void Pagina_VentoinhasDoGabineteInteirasDentroDoGabinete()
    {
        string xaml = File.ReadAllText(Path.Combine(Raiz, "MyHomePage.xaml"));
        var fans = Regex.Matches(xaml,
                "MyHomeArtVentoinhaGeometry[\\s\\S]{0,500}?TranslateTransform X=\"(\\d+)\" Y=\"(\\d+)\"")
            .Select(m => (X: int.Parse(m.Groups[1].Value), Y: int.Parse(m.Groups[2].Value)))
            .ToList();
        // Só as 3 frontais: são as posições com caixa de ponto real
        // no núcleo (frontais 1 e 2) — nada de ventoinha decorativa
        // fora do lugar nem colada no topo.
        Assert.Equal(3, fans.Count);
        foreach (var (cx, cy) in fans)
        {
            Assert.True(cx - 52 >= 62 && cx + 52 <= 818
                && cy - 52 >= 46 && cy + 52 <= 528,
                $"Ventoinha desenhada fora do gabinete: centro ({cx}, {cy})");
        }
    }

    [Fact]
    public void Pagina_PontoComAlvoMioloEValorJunto()
    {
        string codigo = File.ReadAllText(
            Path.Combine(Raiz, "MyHomePage.xaml.cs"));
        // Alvo de toque de 44 e miolo visível de 14 (antes: 32/10 —
        // o "sem funcionar" do rodízio).
        Assert.Contains("Width = 44", codigo);
        Assert.Contains("Width = 14", codigo);
        // A leitura aparece escrita junto ao ponto no desenho,
        // não só em etiqueta de hover ou no painel de detalhe.
        Assert.Contains("AddValueLabel", codigo);
    }
}
