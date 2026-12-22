using System.Xml.Linq;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Frente S13 da Onda Excelência Visual (ficha do Teste de estresse
/// remedida contra a main 3b615f8 em especificacao-s13-estresse.md):
/// a página fecha 11 itens — teto/respiro da casa, leituras herói
/// 28px mono em grade 4×2 com padding 20, pílula de estado com tom
/// puro (decisão D-S13-1: a pílula SUBSTITUI a inversão do cartão),
/// caixa-sentença do primário nos dois lugares (XAML e
/// SetStressControls), respiro 24 entre blocos, legenda do gráfico
/// mono 12 e StressHw promovido no lugar (mesmo DockPanel do
/// registro — a guarda forte do StressRefacaoGuardTests trava a
/// posição dos irmãos StressEmpty/StressLog/StressHw).
/// Guardas ancoradas por elemento nomeado e por fatia PageStress:
/// compilam contra a main e falham por asserção sem a frente (a
/// função pura e o conversor nascem na branch de prova, no padrão
/// aceito da S5/S11/S12 — os casos do tom nascem verdes; o vermelho
/// da prova é das guardas de XAML/código).
/// Fora da frente, nomeado na especificação: #4/#5 (débito global
/// de fundação), #18 (densidade pede decisão de desenho), #20
/// (teto do StressLog é decisão travada da Refação do Stress,
/// D-S13-2) e a tensão C-21 do campo Duração (D-S13-3).
/// </summary>
public sealed class StressPaginaGuardTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2006/xaml";

    private static XDocument Janela() =>
        XDocument.Load(Path.Combine(Raiz, "MainWindow.xaml"));

    private static XElement Pagina() =>
        Janela().Descendants(Xaml + "Grid")
            .Single(e => e.Attribute(X + "Name")?.Value == "PageStress");

    private static XElement PorNome(XContainer raiz, string nome) =>
        raiz.Descendants()
            .Single(e => e.Attribute(X + "Name")?.Value == nome);

    private static string Codigo() => File.ReadAllText(
        Path.Combine(Raiz, "MainWindow.xaml.cs"));

    private static string CorpoDoMetodo(string codigo, string assinatura)
    {
        int inicio = codigo.IndexOf(assinatura, StringComparison.Ordinal);
        Assert.True(inicio >= 0, $"método não localizado: {assinatura}");
        int abre = codigo.IndexOf('{', inicio);
        int profundidade = 0;
        for (int i = abre; i < codigo.Length; i++)
        {
            if (codigo[i] == '{') profundidade++;
            else if (codigo[i] == '}' && --profundidade == 0)
                return codigo[abre..(i + 1)];
        }
        throw new InvalidOperationException("corpo sem fechamento");
    }

    // ---------- teto/respiro da página (#01/#02) e respiro 24 (#17) ----------

    [Fact]
    public void Pagina_TetoRespiroDaCasaERespiro24()
    {
        var pagina = Pagina();
        Assert.Equal("32,24,32,40", (string?)pagina.Attribute("Margin"));
        Assert.Equal("1280", (string?)pagina.Attribute("MaxWidth"));
        Assert.Equal("Center", (string?)pagina.Attribute("HorizontalAlignment"));
        var cabecalho = pagina.Elements(Xaml + "StackPanel").First();
        Assert.Equal("0,0,0,24", (string?)cabecalho.Attribute("Margin"));
        var config = pagina.Descendants(Xaml + "Border")
            .First(b => (string?)b.Attribute("Grid.Row") == "1");
        Assert.Equal("0,0,0,24", (string?)config.Attribute("Margin"));
        var leituras = pagina.Descendants(Xaml + "UniformGrid").Single();
        Assert.Equal("-4,0,-4,24", (string?)leituras.Attribute("Margin"));
    }

    // ---------- leituras herói (#07/#08/#09) ----------

    [Fact]
    public void Leituras_Grade4Padding20EValor28Mono()
    {
        var grade = Pagina().Descendants(Xaml + "UniformGrid").Single();
        Assert.Equal("4", (string?)grade.Attribute("Columns"));
        var estilos = grade.Element(Xaml + "UniformGrid.Resources")!.Elements(Xaml + "Style").ToList();
        var cartao = estilos.Single(e => e.Attribute("TargetType")?.Value == "Border");
        var padding = cartao.Elements(Xaml + "Setter")
            .Single(s => (string?)s.Attribute("Property") == "Padding");
        Assert.Equal("20", (string?)padding.Attribute("Value"));
        var valor = estilos.Single(e => (string?)e.Attribute(X + "Key") == "StatValue");
        var fonte = valor.Elements(Xaml + "Setter")
            .Single(s => (string?)s.Attribute("Property") == "FontSize");
        Assert.Equal("28", (string?)fonte.Attribute("Value"));
        // O 28 mono vem do Big herdado (Mono no tema): o estilo local
        // não pode derrubar a família para fonte proporcional.
        Assert.DoesNotContain("Segoe", valor.ToString(), StringComparison.Ordinal);
    }

    // ---------- pílula de estado (#11/#24, decisão D-S13-1) ----------

    [Fact]
    public void PilulaDeEstado_EstruturaDaCasaNoCartaoDeStatus()
    {
        var cartao = PorNome(Pagina(), "StatusCard");
        var pilula = PorNome(cartao, "StressStatusPill");
        Assert.Equal("{StaticResource StatePillNeutral}", (string?)pilula.Attribute("Style"));
        var ponto = PorNome(pilula, "StressStatusDot");
        Assert.Equal("{StaticResource StatePillDotNeutral}", (string?)ponto.Attribute("Style"));
        var texto = PorNome(pilula, "StStatus");
        Assert.Equal("{StaticResource StatePillText}", (string?)texto.Attribute("Style"));
        Assert.Equal("Parado", (string?)texto.Attribute("Text"));
        Assert.Null(texto.Attribute("FontFamily"));
        Assert.Null(texto.Attribute("FontWeight"));
    }

    [Fact]
    public void SetStatus_AplicaTomPuroNaPilulaESemInversaoDoCartao()
    {
        string codigo = Codigo();
        string corpo = CorpoDoMetodo(codigo, "private void SetStatus(string text)");
        Assert.Contains("StressPresentation.StatusTone(text)", corpo);
        Assert.Contains("StressStatusPill.Style", corpo);
        Assert.Contains("StressStatusDot.Style", corpo);
        Assert.Contains("StatePill{toneName}", corpo);
        Assert.Contains("StatePillDot{toneName}", corpo);
        // D-S13-1: a inversão do cartão não pode voltar em lugar nenhum.
        Assert.DoesNotContain("StatusCard.Background", codigo);
        Assert.DoesNotContain("StatusCard.ClearValue", codigo);
    }

    [Fact]
    public void ConversorDoTom_RegistradoNosRecursosDaJanela()
    {
        string xaml = File.ReadAllText(Path.Combine(Raiz, "MainWindow.xaml"));
        Assert.Contains("<local:StressStateToneConverter x:Key=\"StressStateTone\"/>", xaml);
    }

    // ---------- caixa-sentença do primário (#16, dois lugares) ----------

    [Fact]
    public void Primario_CaixaSentencaNoXamlENoCodigo()
    {
        var botao = PorNome(Pagina(), "BtnStress");
        Assert.Equal("Iniciar", (string?)botao.Attribute("Content"));
        string nome = botao.Attribute(Xaml + "AutomationProperties.Name")?.Value
            ?? botao.Attributes().FirstOrDefault(a => a.Name.LocalName == "Name"
                && a.Name.NamespaceName.Contains("Automation"))?.Value
            ?? "";
        // AutomationProperties.Name vive no namespace de apresentação:
        // conferido pelo texto bruto do elemento.
        Assert.Contains("AutomationProperties.Name=\"Iniciar teste de estresse\"",
            botao.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("INICIAR", Pagina().ToString(), StringComparison.Ordinal);
        string corpo = CorpoDoMetodo(Codigo(), "private void SetStressControls(bool running)");
        Assert.Contains("\"Iniciar\", \"Iniciar teste de estresse\", \"Parar\", \"Parar teste de estresse\"", corpo);
        Assert.DoesNotContain("INICIAR", corpo);
        Assert.DoesNotContain("PARAR", corpo);
        _ = nome;
    }

    // ---------- legenda do gráfico mono 12 (#19) ----------

    [Fact]
    public void LegendaDoGrafico_Mono12()
    {
        var textos = Pagina().Descendants(Xaml + "TextBlock")
            .Where(b => new[] { "CPU", "GPU", "limites" }
                .Contains((string?)b.Attribute("Text")))
            .Where(b => b.Attribute("FontFamily") != null
                || (string?)b.Attribute("FontSize") == "12")
            .ToList();
        Assert.Equal(3, textos.Count);
        foreach (var texto in textos)
        {
            Assert.Equal("{StaticResource Mono}", (string?)texto.Attribute("FontFamily"));
            Assert.Equal("12", (string?)texto.Attribute("FontSize"));
        }
    }

    // ---------- linha de hardware promovida no lugar (#21) ----------

    [Fact]
    public void StressHw_PromovidoNoMesmoDockPanelDoRegistro()
    {
        var hw = PorNome(Pagina(), "StressHw");
        Assert.Equal("15", (string?)hw.Attribute("FontSize"));
        Assert.Equal("SemiBold", (string?)hw.Attribute("FontWeight"));
        Assert.Null(hw.Attribute("Foreground"));
        // NO LUGAR: o painel do registro continua pai de Hw, Empty e Log
        // (a guarda forte da Refação trava os três como irmãos).
        var painel = hw.Parent!;
        Assert.Equal("DockPanel", painel.Name.LocalName);
        Assert.NotNull(PorNome(painel, "StressEmpty"));
        Assert.NotNull(PorNome(painel, "StressLog"));
    }
}
