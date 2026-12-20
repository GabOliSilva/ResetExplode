using System.Xml.Linq;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// My Home versão B (MH-1/MH-2 da preparação prep-my-home-b): núcleo
/// puro MyHomePagePresentation (mapa ponto → seletor real, estados
/// §5/D3, travas de honestidade) e a arte vetorial MyHomeArt.xaml
/// (geometrias congeladas, 100% vetor, sem texto de exemplo).
/// A página (MH-3) e o encaixe na navegação (I-1) NÃO estão nesta
/// entrega: o ícone do NavMyHome (Lucide × Segoe) é decisão pendente
/// de Gabriel e nada aqui o prejulga.
/// </summary>
public sealed class MyHomePageTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static MyHomePointInput Ok(string text,
        MyHomePointHealth health = MyHomePointHealth.Normal) =>
        new(Exists: true, StructuralAbsence: false, Loading: false,
            Error: false, Fresh: true, MainText: text, Health: health,
            ErrorText: null);

    private static MyHomeReadings GabineteCompleto() => new(
        Cpu: Ok("62 °C"),
        Gpu: Ok("55 °C"),
        Board: Ok("48 °C"),
        Ram: Ok("62 %"),
        Disk: Ok("71 %"),
        Battery: null,
        Network: null,
        Fans: new[]
        {
            new MyHomeFanInput(false, Ok("1.120 rpm")),
            new MyHomeFanInput(true, Ok("900 rpm")),
        });

    // ---- Identidade com o núcleo existente (composição, §8/MH-1) ----

    [Fact]
    public void Identidade_SilhuetaTituloEPecasBaseSaoOsDoNucleoExistente()
    {
        foreach (var kind in new[]
            { NotebookKind.Notebook, NotebookKind.Desktop, NotebookKind.Unknown })
        {
            var state = MyHomePagePresentation.Build(kind,
                new MyHomeReadings(null, null, null, null, null, null, null,
                    Array.Empty<MyHomeFanInput>()));
            Assert.Equal(MyHomePresentation.ShapeFor(kind).ToString(),
                state.Shape.ToString());
            Assert.Equal(MyHomePresentation.TitleFor(state.Shape), state.Title);
        }

        var parts = MyHomePresentation.BuildParts(null, null, null, null);
        var state2 = MyHomePagePresentation.Build(
            NotebookKind.Desktop, GabineteCompleto());
        foreach (var part in parts)
        {
            var point = state2.Points.Single(p => p.Key == part.Key);
            Assert.Equal(part.Title, point.Name);
            Assert.Equal(part.Target, point.Target);
        }
    }

    // ---- Mapa de pontos do gabinete (§3.1) ----

    [Fact]
    public void Gabinete_PontosNaOrdemLogicaComSeletoresReais()
    {
        var state = MyHomePagePresentation.Build(
            NotebookKind.Desktop, GabineteCompleto());
        Assert.Equal(
            new[] { "cpu", "gpu", "placa-mae", "ram", "disco",
                "ventoinha-placa-1", "ventoinha-gpu" },
            state.Points.Select(p => p.Key).ToArray());
        Assert.Equal(MyHomePagePresentation.CpuSelector,
            state.Points[0].Selector);
        Assert.Equal(MyHomePagePresentation.GpuSelector,
            state.Points[1].Selector);
        Assert.Equal(MyHomePagePresentation.RamSelector,
            state.Points[3].Selector);
        // Ordem de Tab estável e crescente, na ordem lógica.
        Assert.Equal(
            Enumerable.Range(0, state.Points.Count).ToArray(),
            state.Points.Select(p => p.TabOrder).ToArray());
        // Âncora = centro da caixa da peça (§4.2: fração 0,50; 0,50).
        var cpu = state.Points[0];
        Assert.Equal(cpu.BoxX + cpu.BoxWidth / 2, cpu.AnchorX);
        Assert.Equal(cpu.BoxY + cpu.BoxHeight / 2, cpu.AnchorY);
    }

    [Fact]
    public void Fonte_NuncaEPontoEAusenciaEstaNaLegenda()
    {
        var state = MyHomePagePresentation.Build(
            NotebookKind.Desktop, GabineteCompleto());
        Assert.DoesNotContain(state.Points,
            p => p.Key.Contains("fonte") || p.Key.Contains("psu"));
        Assert.Contains(MyHomePagePresentation.PsuLegendText, state.LegendLines);
    }

    [Fact]
    public void PlacaMae_SemLinhaRealNaoTemPontoETemAusenciaNaLegenda()
    {
        var readings = GabineteCompleto() with { Board = null };
        var state = MyHomePagePresentation.Build(NotebookKind.Desktop, readings);
        Assert.DoesNotContain(state.Points, p => p.Key == "placa-mae");
        Assert.Contains(state.LegendLines,
            l => l.StartsWith("Placa-mãe", StringComparison.Ordinal)
                && l.Contains(MyHomePagePresentation.StructuralText));
    }

    [Fact]
    public void GpuIntegrada_NaoHerdaPontoDaDedicada()
    {
        var readings = GabineteCompleto() with
        {
            Gpu = new MyHomePointInput(false, false, false, false, false,
                null, MyHomePointHealth.Normal, null),
        };
        var state = MyHomePagePresentation.Build(NotebookKind.Desktop, readings);
        Assert.DoesNotContain(state.Points, p => p.Key == "gpu");
    }

    [Fact]
    public void Ram_EhUsoENuncaTemperatura()
    {
        var state = MyHomePagePresentation.Build(
            NotebookKind.Desktop, GabineteCompleto());
        var ram = state.Points.Single(p => p.Key == "ram");
        Assert.Equal("62 %", ram.MainText);
        Assert.DoesNotContain("°C", ram.MainText!);
        Assert.Equal("Memória RAM, 62 %, dentro do normal", ram.AccessibleName);
    }

    [Fact]
    public void Ventoinhas_RotuloNumeradoPorOrigemSemPosicaoInventada()
    {
        var state = MyHomePagePresentation.Build(
            NotebookKind.Desktop, GabineteCompleto());
        var board = state.Points.Single(p => p.Key == "ventoinha-placa-1");
        Assert.Equal("Ventoinha 1 da placa-mãe", board.Name);
        Assert.DoesNotContain("frontal", board.Name, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("traseira", board.Name, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("processador", board.Name, StringComparison.OrdinalIgnoreCase);
    }

    // ---- Notebook e genérico (§3.2/§4.3) ----

    [Fact]
    public void Notebook_BateriaERedeCondicionais_TelaNaoEPonto()
    {
        var readings = new MyHomeReadings(
            Cpu: Ok("70 °C"), Gpu: null, Board: null, Ram: Ok("55 %"),
            Disk: Ok("40 %"), Battery: Ok("87 %"), Network: null,
            Fans: Array.Empty<MyHomeFanInput>());
        var state = MyHomePagePresentation.Build(NotebookKind.Notebook, readings);
        Assert.Equal(
            new[] { "cpu", "ram", "disco", "bateria" },
            state.Points.Select(p => p.Key).ToArray());
        Assert.DoesNotContain(state.Points, p => p.Key == "rede");
        Assert.DoesNotContain(state.Points, p => p.Key == "tela");
    }

    [Fact]
    public void Generico_ZeroPontoEspacial_LeiturasNaLista()
    {
        var readings = new MyHomeReadings(
            Cpu: Ok("60 °C"), Gpu: Ok("50 °C"), Board: null, Ram: Ok("50 %"),
            Disk: Ok("30 %"), Battery: null, Network: null,
            Fans: Array.Empty<MyHomeFanInput>());
        var state = MyHomePagePresentation.Build(NotebookKind.Unknown, readings);
        Assert.Empty(state.Points);
        Assert.Equal("Meu computador", state.Title);
        Assert.Equal(
            new[] { "cpu", "gpu", "ram", "disco" },
            state.ReadingList.Select(p => p.Key).ToArray());
    }

    // ---- Estados (§5, regra composta D3) ----

    [Fact]
    public void SemLeituraTemporaria_PontoOcoEmPalavra_SemSaudeAfirmada()
    {
        var stale = new MyHomePointInput(true, false, false, false,
            Fresh: false, MainText: "62 °C",
            Health: MyHomePointHealth.Problema, ErrorText: null);
        var readings = GabineteCompleto() with { Cpu = stale };
        var state = MyHomePagePresentation.Build(NotebookKind.Desktop, readings);
        var cpu = state.Points.Single(p => p.Key == "cpu");
        Assert.Equal(MyHomePointPresence.SemLeitura, cpu.Presence);
        Assert.Equal(MyHomePointHealth.Normal, cpu.Health);
        Assert.Null(cpu.MainText);
        Assert.Equal("Processador, sem leitura no momento", cpu.AccessibleName);
        Assert.False(state.HasProblem);
    }

    [Fact]
    public void ErroECarregando_TemPrecedenciaSobreLeitura()
    {
        var erro = new MyHomePointInput(true, false, false, Error: true,
            Fresh: true, MainText: "62 °C", Health: MyHomePointHealth.Normal,
            ErrorText: "falha");
        var carga = new MyHomePointInput(true, false, Loading: true,
            Error: false, Fresh: false, MainText: null,
            Health: MyHomePointHealth.Normal, ErrorText: null);
        var readings = GabineteCompleto() with { Cpu = erro, Gpu = carga };
        var state = MyHomePagePresentation.Build(NotebookKind.Desktop, readings);
        Assert.Equal(MyHomePointPresence.Erro,
            state.Points.Single(p => p.Key == "cpu").Presence);
        Assert.Equal(MyHomePointPresence.Carregando,
            state.Points.Single(p => p.Key == "gpu").Presence);
    }

    [Fact]
    public void ProblemaComLeituraFresca_ApareceEmPalavraEComoProblema()
    {
        var readings = GabineteCompleto() with
        {
            Cpu = Ok("97 °C", MyHomePointHealth.Problema),
        };
        var state = MyHomePagePresentation.Build(NotebookKind.Desktop, readings);
        var cpu = state.Points.Single(p => p.Key == "cpu");
        Assert.Equal("com problema", cpu.StateText);
        Assert.True(state.HasProblem);
    }

    [Fact]
    public void ReguasReferenciadas_SaoAsQueJaExistemNoCodigo()
    {
        // §3.3: nenhum limiar novo — os pinos abaixo são das réguas
        // reais que a casca usa para decidir a saúde dos pontos.
        Assert.Equal(95, ThermalAlertTracker.CpuThreshold);
        Assert.Equal(88, ThermalAlertTracker.GpuThreshold);
        Assert.Equal(92, ResourceAlertTracker.RamThresholdPercent);
        Assert.Equal(85, ResourceAlertTracker.RamRearmPercent);
    }

    // ---- Arte vetorial (MH-2): guardas estáticas de MyHomeArt.xaml ----

    private static XDocument Arte()
    {
        string path = Path.Combine(Raiz, "MyHomeArt.xaml");
        Assert.True(File.Exists(path), "MyHomeArt.xaml não existe na raiz");
        return XDocument.Load(path);
    }

    [Fact]
    public void Arte_RecursosEsperadosCongeladosESoVetor()
    {
        var doc = Arte();
        var ns = XNamespace.Get("http://schemas.microsoft.com/winfx/2006/xaml/presentation");
        var x = XNamespace.Get("http://schemas.microsoft.com/winfx/2006/xaml");
        var po = XNamespace.Get("http://schemas.microsoft.com/winfx/2006/xaml/presentation/options");
        var geometrias = doc.Descendants(ns + "StreamGeometry").ToList();
        string[] esperadas =
        {
            "MyHomeArtGabineteGeometry", "MyHomeArtGabinetePlacaMaeGeometry",
            "MyHomeArtGabineteCpuGeometry", "MyHomeArtGabineteMemoriaGeometry",
            "MyHomeArtGabineteGpuGeometry", "MyHomeArtGabineteArmazenamentoGeometry",
            "MyHomeArtGabineteFonteGeometry", "MyHomeArtVentoinhaGeometry",
            "MyHomeArtNotebookGeometry", "MyHomeArtNotebookTelaGeometry",
            "MyHomeArtNotebookCpuGeometry", "MyHomeArtNotebookGpuGeometry",
            "MyHomeArtNotebookMemoriaGeometry", "MyHomeArtNotebookArmazenamentoGeometry",
            "MyHomeArtNotebookBateriaGeometry", "MyHomeArtNotebookVentoinhaGeometry",
            "MyHomeArtNotebookRedeGeometry", "MyHomeArtGenericoGeometry",
        };
        Assert.Equal(esperadas.OrderBy(k => k),
            geometrias.Select(g => g.Attribute(x + "Key")!.Value).OrderBy(k => k));
        Assert.All(geometrias, g =>
            Assert.Equal("True", g.Attribute(po + "Freeze")!.Value));
        string texto = File.ReadAllText(Path.Combine(Raiz, "MyHomeArt.xaml"));
        Assert.DoesNotContain("Effect", texto);
        Assert.DoesNotContain("Blur", texto);
        Assert.DoesNotContain("<Image", texto);
        Assert.DoesNotContain("#", texto);
    }

    [Fact]
    public void Arte_NenhumTextoDeExemploDosSvgViraDadoFixo()
    {
        string texto = File.ReadAllText(Path.Combine(Raiz, "MyHomeArt.xaml"));
        Assert.DoesNotContain("500 W", texto);
        Assert.DoesNotContain("<TextBlock", texto);
        Assert.DoesNotContain("Text=", texto);
    }
}
