using System.Xml.Linq;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Refação do Stress (spec executável PARTE C do batedor de
/// Portas/Biblioteca/Stress): a altura do cartão REGISTRO vinha da
/// linha 5 da grade da página (170/MinHeight 90) + GridSplitter — não
/// de estilo herdado. A linha 5 vira Auto, o splitter é REMOVIDO
/// (incompatível com Auto: sem duas áreas flexíveis, ele perde a
/// função), o StressLog ganha o teto MaxHeight=170 que a linha tinha
/// e nasce o estado vazio StressEmpty com gatilho nomeado
/// RefreshStressEmpty em Log() e na abertura (UpdateStressHardware).
/// NENHUM limite do stress muda nesta frente (C-21 é decisão
/// pendente de Gabriel — aqui é só layout/estado vazio).
/// </summary>
public sealed class StressRefacaoGuardTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2006/xaml";

    private const string TextoVazio =
        "Nenhum registro de teste ainda. Quando um teste de estresse rodar, o resultado fica guardado aqui.";

    private static XElement Pagina()
    {
        var janela = XDocument.Load(Path.Combine(Raiz, "MainWindow.xaml"));
        return janela.Descendants(Xaml + "Grid")
            .Single(e => e.Attribute(X + "Name")?.Value == "PageStress");
    }

    private static XElement Nomeado(XElement raiz, string nome) =>
        raiz.Descendants()
            .Single(e => e.Attribute(X + "Name")?.Value == nome);

    private static string Fonte(string rel) =>
        File.ReadAllText(Path.Combine(Raiz, rel)).Replace("\r\n", "\n");

    private static string Corpo(string fonte, string assinatura)
    {
        int i = fonte.IndexOf(assinatura, StringComparison.Ordinal);
        Assert.True(i >= 0, assinatura);
        int abre = fonte.IndexOf('{', i);
        int profundidade = 0;
        for (int j = abre; j < fonte.Length; j++)
        {
            if (fonte[j] == '{') profundidade++;
            else if (fonte[j] == '}' && --profundidade == 0)
                return fonte[abre..(j + 1)];
        }
        throw new InvalidOperationException(assinatura);
    }

    // ---------- C.1/C.2: grade, linha 5 Auto, splitter removido ----------

    [Fact]
    public void Grade_SemSplitter_LinhaDoRegistroAuto()
    {
        var pagina = Pagina();
        // Splitter REMOVIDO da página inteira (C.2).
        Assert.DoesNotContain(pagina.Descendants(), e => e.Name.LocalName == "GridSplitter");
        // A grade passa a 5 linhas: Auto/Auto/Auto/*/Auto.
        var defs = pagina.Elements(Xaml + "Grid.RowDefinitions").Single()
            .Elements(Xaml + "RowDefinition").ToList();
        Assert.Equal(5, defs.Count);
        Assert.Equal("Auto", (string?)defs[0].Attribute("Height"));
        Assert.Equal("Auto", (string?)defs[1].Attribute("Height"));
        Assert.Equal("Auto", (string?)defs[2].Attribute("Height"));
        Assert.Equal("*", (string?)defs[3].Attribute("Height"));
        Assert.Equal("140", (string?)defs[3].Attribute("MinHeight"));
        // Linha do registro: Auto, sem MinHeight — nada de 170 fixo.
        Assert.Equal("Auto", (string?)defs[4].Attribute("Height"));
        Assert.Null(defs[4].Attribute("MinHeight"));
        Assert.DoesNotContain(pagina.Descendants().SelectMany(e => e.Attributes()),
            a => a.Value == "170" && a.Name.LocalName == "Height");
    }

    [Fact]
    public void CartaoRegistro_MigraParaLinha4()
    {
        var pagina = Pagina();
        var log = Nomeado(pagina, "StressLog");
        var cartao = log.Ancestors(Xaml + "Border").First();
        Assert.Equal("4", (string?)cartao.Attribute("Grid.Row"));
        Assert.Equal("{StaticResource GlassCard}", (string?)cartao.Attribute("Style"));
    }

    // ---------- C.1.3/C.3: teto do log e estado vazio ----------

    [Fact]
    public void StressLog_Teto170ENasceCollapsed()
    {
        var pagina = Pagina();
        var log = Nomeado(pagina, "StressLog");
        // O teto que a linha 5 tinha migra para o ListBox: o registro
        // rola dentro dele e a página não estoura com registro longo.
        Assert.Equal("170", (string?)log.Attribute("MaxHeight"));
        // Sem linhas, o log não ocupa nada: nasce Collapsed.
        Assert.Equal("Collapsed", (string?)log.Attribute("Visibility"));
    }

    [Fact]
    public void StressEmpty_DesenhoDaSpec()
    {
        var pagina = Pagina();
        var vazio = Nomeado(pagina, "StressEmpty");
        Assert.Equal("TextBlock", vazio.Name.LocalName);
        Assert.Equal("{StaticResource Sub}", (string?)vazio.Attribute("Style"));
        Assert.Equal(TextoVazio, (string?)vazio.Attribute("Text"));
        Assert.Equal("Center", (string?)vazio.Attribute("TextAlignment"));
        Assert.Equal("Center", (string?)vazio.Attribute("HorizontalAlignment"));
        Assert.Equal("520", (string?)vazio.Attribute("MaxWidth"));
        Assert.Equal("0,10,0,6", (string?)vazio.Attribute("Margin"));
        Assert.Equal("Wrap", (string?)vazio.Attribute("TextWrapping"));
        Assert.Equal("False", (string?)vazio.Attribute("IsHitTestVisible"));
        Assert.Equal("Nenhum registro de teste ainda",
            (string?)vazio.Attribute("AutomationProperties.Name"));
        // Mora no mesmo DockPanel do cartão que o StressLog e o StressHw
        // (a linha da máquina continua visível também no estado vazio).
        var painel = vazio.Parent;
        Assert.NotNull(painel);
        Assert.Equal("DockPanel", painel!.Name.LocalName);
        Assert.Same(painel, Nomeado(pagina, "StressLog").Parent);
        Assert.Same(painel, Nomeado(pagina, "StressHw").Parent);
    }

    // ---------- C.3: gatilho nomeado, ponto único ----------

    [Fact]
    public void Gatilho_RefreshStressEmpty_LogEAbertura()
    {
        string fonte = Fonte("MainWindow.xaml.cs");
        string regua = Corpo(fonte, "private void RefreshStressEmpty()");
        Assert.Contains("StressLog.Items.Count == 0", regua);
        Assert.Contains("StressEmpty.Visibility", regua);
        Assert.Contains("StressLog.Visibility", regua);
        Assert.Contains("Visibility.Visible", regua);
        Assert.Contains("Visibility.Collapsed", regua);

        // Última providência de Log(): a primeira linha gravada troca
        // o estado vazio pelo registro.
        string log = Corpo(fonte, "private void Log(string msg)");
        Assert.Contains("StressLog.Items.Add", log);
        Assert.Contains("RefreshStressEmpty();", log);

        // Inicialização na abertura da página: UpdateStressHardware é
        // chamado pelo PageOpenAction.StressHardware.
        string hw = Corpo(fonte, "private void UpdateStressHardware()");
        Assert.Contains("RefreshStressEmpty();", hw);
    }

    [Fact]
    public void Registro_NuncaApagado_TransicaoDeMaoUnica()
    {
        // Não há caminho de "voltar a ficar vazio": nenhum Clear/Remove
        // sobre os itens do registro em todo o code-behind.
        string fonte = Fonte("MainWindow.xaml.cs");
        Assert.DoesNotContain("StressLog.Items.Clear", fonte);
        Assert.DoesNotContain("StressLog.Items.Remove", fonte);
    }
}
