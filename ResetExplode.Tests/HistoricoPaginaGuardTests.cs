using System.Globalization;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Guardas da frente S4 (Onda Excelência Visual, ficha-hist-rico.md
/// remedida na especificação S4 sobre a main 65b3876) — página
/// Histórico (PageHistory) em MainWindow.xaml, medida contra a pele
/// Mac congelada e a fundação da Frente 0: respiro 1280 centrado,
/// eyebrow de página, filtros em segmentado SegTrack/SegItem com o
/// ativo visível e separados das ações, rótulos em caixa-sentença,
/// Limpar com tinta de perigo, seções agrupadas em cartão com itens
/// em linhas de hairline e respiro 24, tendência em cartão com pílula
/// tingida por função pura, prioridade e direção em pílulas tingidas
/// (conversor puro), detalhes em 13, métricas Mono 13, vazios
/// desenhados, aviso de leitura desenhado e rodapé 12 Faint.
///
/// Fora desta frente, nomeado (não é PASSA): itens .cs 31/32 da
/// Frente P (PR #1263, arquivos disjuntos — esta guarda não toca
/// HistoryPresentation.cs nem ReportComparison.cs) e o item 35
/// (delta da Comparação sem o teto de 999%), que a #1263 NÃO fecha e
/// segue aberto para frente própria depois da integração dela.
/// Fundação/residual: 05, 06, 14, 19, 20. P-H2 segue bloqueado por
/// decisão de Gabriel. Efeito visual aguardando captura no PC dele
/// (rodízio final com o pacote fechado).
/// </summary>
public sealed class HistoricoPaginaGuardTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static string Pagina()
    {
        string xaml = File.ReadAllText(Path.Combine(Raiz, "MainWindow.xaml"));
        int ini = xaml.IndexOf("x:Name=\"PageHistory\"", StringComparison.Ordinal);
        int fim = xaml.IndexOf("x:Name=\"PageSettings\"", StringComparison.Ordinal);
        Assert.True(ini >= 0 && fim > ini, "fatia da página Histórico localizada");
        return xaml[ini..fim];
    }

    private static string Janela() =>
        File.ReadAllText(Path.Combine(Raiz, "MainWindow.xaml"));

    private static string HistoryCs() =>
        File.ReadAllText(Path.Combine(Raiz, "MainWindow.History.cs"));

    private static int Conta(string texto, string trecho) =>
        texto.Split(trecho).Length - 1;

    [Fact]
    public void Respiro_PadraoDaCasa1280()
    {
        string pg = Pagina();
        Assert.Contains("Margin=\"32,24,32,40\"", pg, StringComparison.Ordinal);
        Assert.Contains("MaxWidth=\"1280\"", pg, StringComparison.Ordinal);
        Assert.Contains("HorizontalAlignment=\"Center\"", pg, StringComparison.Ordinal);
        Assert.DoesNotContain("Margin=\"36,30,36,30\"", pg, StringComparison.Ordinal);
    }

    [Fact]
    public void Eyebrow_AbreAPaginaAntesDoH1()
    {
        string pg = Pagina();
        int eyebrow = pg.IndexOf("Style=\"{StaticResource Eyebrow}\"", StringComparison.Ordinal);
        int h1 = pg.IndexOf("Histórico e recomendações", StringComparison.Ordinal);
        Assert.True(eyebrow >= 0 && h1 > eyebrow, "eyebrow antes do H1");
        Assert.Contains("Text=\"HISTÓRICO\"", pg, StringComparison.Ordinal);
    }

    [Fact]
    public void Filtros_SegmentadoComSeteItensTagsEAtivo()
    {
        string pg = Pagina();
        Assert.Contains("Style=\"{StaticResource SegTrack}\"", pg, StringComparison.Ordinal);
        Assert.Equal(7, Conta(pg, "Style=\"{StaticResource SegItem}\""));
        Assert.Equal(7, Conta(pg, "Checked=\"HistoryFilter_Checked\""));
        Assert.Equal(7, Conta(pg, "GroupName=\"HistoryFilter\""));
        Assert.Contains("IsChecked=\"True\"", pg, StringComparison.Ordinal);
        foreach (string tag in new[] { "benchmark", "diagnostico", "jogo", "relatorio", "otimizacao", "sistema" })
            Assert.Contains($"Tag=\"{tag}\"", pg, StringComparison.Ordinal);
        Assert.DoesNotContain("Click=\"HistoryFilter_Click\"", pg, StringComparison.Ordinal);
        Assert.DoesNotContain("HistoryFilter_Click", HistoryCs(), StringComparison.Ordinal);
        Assert.Contains("HistoryFilter_Checked", HistoryCs(), StringComparison.Ordinal);
    }

    [Fact]
    public void Rotulos_CaixaSentenca_SemGritoNoTopo()
    {
        string pg = Pagina();
        foreach (string caixaAlta in new[]
                 {
                     "Content=\"TODOS\"", "Content=\"BENCHMARKS\"", "Content=\"DIAGNÓSTICOS\"",
                     "Content=\"JOGOS\"", "Content=\"RELATÓRIOS\"", "Content=\"OTIMIZAÇÕES\"",
                     "Content=\"SISTEMA\"", "Content=\"ATUALIZAR\"", "Content=\"EXPORTAR\"",
                     "Content=\"IMPORTAR\"", "Content=\"COMPARAR RELATÓRIO\"", "Content=\"LIMPAR\"",
                     "COMPARAR RELATÓRIO",
                 })
            Assert.DoesNotContain(caixaAlta, pg, StringComparison.Ordinal);
        foreach (string sentenca in new[]
                 {
                     "Content=\"Todos\"", "Content=\"Benchmarks\"", "Content=\"Diagnósticos\"",
                     "Content=\"Jogos\"", "Content=\"Relatórios\"", "Content=\"Otimizações\"",
                     "Content=\"Sistema\"", "Content=\"Atualizar\"", "Content=\"Exportar\"",
                     "Content=\"Importar\"", "Content=\"Comparar relatório\"", "Content=\"Limpar\"",
                 })
            Assert.Contains(sentenca, pg, StringComparison.Ordinal);
    }

    [Fact]
    public void Limpar_DistintoComTintaDePerigoEPosicaoSeparada()
    {
        string pg = Pagina();
        int i = pg.IndexOf("Content=\"Limpar\"", StringComparison.Ordinal);
        Assert.True(i >= 0, "botão Limpar localizado");
        string bloco = pg[i..Math.Min(pg.Length, i + 500)];
        Assert.Contains("DangerText", bloco, StringComparison.Ordinal);
        Assert.Contains("PillErrorSoft", bloco, StringComparison.Ordinal);
        // Posição separada das ações comuns (item 24 da especificação):
        // coluna própria do Grid, fora do WrapPanel das ações.
        string antes = pg[Math.Max(0, i - 300)..i];
        Assert.Contains("Grid.Column=\"1\"", antes, StringComparison.Ordinal);
    }

    [Fact]
    public void Secoes_EmCartaoComLinhasDeHairlineERespiro24()
    {
        string pg = Pagina();
        Assert.Equal(5, Conta(pg, "Style=\"{StaticResource GlassCard}\""));
        Assert.True(Conta(pg, "Padding=\"24\"") >= 5, "cartões de seção com padding 24");
        Assert.True(Conta(pg, "BorderThickness=\"0,0,0,1\"") >= 4,
            "os quatro templates de itens viram linhas com hairline");
        Assert.DoesNotContain("Margin=\"0,0,0,10\"", pg, StringComparison.Ordinal);
        Assert.DoesNotContain("Margin=\"0,0,0,20\"", pg, StringComparison.Ordinal);
    }

    [Fact]
    public void Pilulas_TingidasPorConversorPuro()
    {
        string pg = Pagina();
        // Delimitador final "}" ancorado (correção do Fiscal 1001):
        // "ConverterParameter=PriorityX" NÃO pode passar — o conversor
        // só reconhece o parâmetro exato e o resto cairia em neutro.
        Assert.Contains("ConverterParameter=Priority}", pg, StringComparison.Ordinal);
        Assert.Contains("ConverterParameter=Direction}", pg, StringComparison.Ordinal);
        Assert.Contains("{StaticResource HistoryPillTone}", pg, StringComparison.Ordinal);
        Assert.Contains("HistoryPillToneConverter", Janela(), StringComparison.Ordinal);
        Assert.Contains("HistoryDirectionTextConverter", Janela(), StringComparison.Ordinal);
        Assert.Contains("Value=\"Ok\"", pg, StringComparison.Ordinal);
        Assert.Contains("Value=\"Warn\"", pg, StringComparison.Ordinal);
        Assert.Contains("Value=\"Error\"", pg, StringComparison.Ordinal);
        Assert.Contains("StatePillText", pg, StringComparison.Ordinal);
        // Pílula sem ponto não passa: os três templates têm o ponto
        // StatePillDot, e a tendência tem o seu nomeado.
        Assert.True(Conta(pg, "{StaticResource StatePillDot}") >= 3,
            "ponto de 6px nos templates de prioridade/direção");
        // Dentro da pílula vai só o veredito; a régua segue como
        // texto fora dela (correção C4 do Fiscal 1001).
        Assert.Equal(2, Conta(pg, "ConverterParameter=Verdict}"));
        Assert.Equal(2, Conta(pg, "ConverterParameter=Rule}"));
    }

    [Fact]
    public void Tendencia_CartaoComPilulaFiadaNoCodigo()
    {
        string pg = Pagina();
        Assert.Contains("x:Name=\"HealthTrendPill\"", pg, StringComparison.Ordinal);
        Assert.Contains("x:Name=\"HealthTrendDot\"", pg, StringComparison.Ordinal);
        Assert.Contains("x:Name=\"HealthTrendPillText\"", pg, StringComparison.Ordinal);
        string cs = HistoryCs();
        Assert.Contains("HistoryPillPresentation.TrendTone", cs, StringComparison.Ordinal);
        Assert.Contains("HealthTrendPill", cs, StringComparison.Ordinal);
    }

    [Fact]
    public void VaziosEAviso_DesenhadosEFiados()
    {
        string pg = Pagina();
        // Cada bloco vazio amarrado ao SEU fundo desenhado (correção
        // C5 do Fiscal 1001): nada de contagem global de PillNeutralSoft.
        foreach (string nome in new[] { "RecommendationEmpty", "ComparisonEmpty", "HistoryEmpty" })
        {
            int i = pg.IndexOf($"x:Name=\"{nome}\"", StringComparison.Ordinal);
            Assert.True(i >= 0, nome);
            string bloco = pg[i..Math.Min(pg.Length, i + 400)];
            Assert.Contains("PillNeutralSoft", bloco, StringComparison.Ordinal);
        }
        // O aviso de leitura tem tinta e ponto de erro no próprio bloco.
        int w = pg.IndexOf("x:Name=\"HistoryWarning\"", StringComparison.Ordinal);
        Assert.True(w >= 0, "HistoryWarning");
        string blocoAviso = pg[w..Math.Min(pg.Length, w + 600)];
        Assert.Contains("PillErrorSoft", blocoAviso, StringComparison.Ordinal);
        Assert.Contains("StatePillDotError", blocoAviso, StringComparison.Ordinal);
        Assert.Contains("x:Name=\"HistoryWarningText\"", pg, StringComparison.Ordinal);
        string cs = HistoryCs();
        Assert.Contains("HistoryEmpty.Visibility", cs, StringComparison.Ordinal);
        Assert.Contains("HistoryWarning.Visibility", cs, StringComparison.Ordinal);
        // Texto do vazio por estado (correção C1): o bloco distingue
        // histórico vazio de filtro vazio, e o anúncio volta a incluir
        // o aviso de leitura (correção C3).
        Assert.Contains("HistoryEmptyText.Text", cs, StringComparison.Ordinal);
        Assert.Contains("Nenhum evento nesta categoria ainda", cs, StringComparison.Ordinal);
        Assert.Contains("loadWarning", cs, StringComparison.Ordinal);
    }

    [Fact]
    public void Hierarquia_Detalhes13MetricasMono13TituloDeCartao()
    {
        string pg = Pagina();
        // Sem disjunção (correção C5 do Fiscal 1001): cada um dos 3
        // detalhes é conferido na própria ocorrência.
        Assert.Equal(3, Conta(pg, "Text=\"{Binding Detail}\""));
        int pos = 0;
        for (int n = 0; n < 3; n++)
        {
            int i = pg.IndexOf("Text=\"{Binding Detail}\"", pos, StringComparison.Ordinal);
            Assert.True(i >= 0, "detalhe " + n);
            string bloco = pg[i..Math.Min(pg.Length, i + 260)];
            Assert.Contains("FontSize=\"13\"", bloco, StringComparison.Ordinal);
            pos = i + 1;
        }
        int m = pg.IndexOf("{Binding Metrics}", StringComparison.Ordinal);
        Assert.True(m >= 0, "métricas do evento");
        string blocoMetricas = pg[m..Math.Min(pg.Length, m + 300)];
        Assert.Contains("FontSize=\"13\"", blocoMetricas, StringComparison.Ordinal);
        Assert.Contains("{StaticResource Mono}", blocoMetricas, StringComparison.Ordinal);
        Assert.Contains("{StaticResource CardTitle}", pg, StringComparison.Ordinal);
    }

    [Fact]
    public void Rodape_NotaDeFechamento12Faint()
    {
        string pg = Pagina();
        Assert.Contains("FontSize=\"12\"", pg, StringComparison.Ordinal);
        Assert.Contains("apagado a qualquer momento", pg, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Maior é melhor · melhorou", HistoryPillTone.Ok)]
    [InlineData("Menor é melhor · melhorou", HistoryPillTone.Ok)]
    [InlineData("este PC melhor", HistoryPillTone.Ok)]
    [InlineData("Maior é melhor · piorou", HistoryPillTone.Warn)]
    [InlineData("outro PC melhor", HistoryPillTone.Warn)]
    [InlineData("praticamente igual", HistoryPillTone.Neutral)]
    [InlineData("sem par no relatório", HistoryPillTone.Neutral)]
    [InlineData("", HistoryPillTone.Neutral)]
    [InlineData(null, HistoryPillTone.Neutral)]
    public void DirectionTone_VereditoMandaNoTom(string? direction, HistoryPillTone esperado) =>
        Assert.Equal(esperado, HistoryPillPresentation.DirectionTone(direction));

    [Theory]
    [InlineData("melhorando", HistoryPillTone.Ok)]
    [InlineData("piorando", HistoryPillTone.Warn)]
    [InlineData("estável", HistoryPillTone.Neutral)]
    [InlineData("inconclusivo", HistoryPillTone.Neutral)]
    [InlineData("sem registros", HistoryPillTone.Neutral)]
    [InlineData(null, HistoryPillTone.Neutral)]
    public void TrendTone_SoMelhoraEPioraTemCor(string? direction, HistoryPillTone esperado) =>
        Assert.Equal(esperado, HistoryPillPresentation.TrendTone(direction));

    [Theory]
    [InlineData("URGENTE", HistoryPillTone.Error)]
    [InlineData("IMPORTANTE", HistoryPillTone.Warn)]
    [InlineData("RECOMENDADO", HistoryPillTone.Neutral)]
    [InlineData("OPCIONAL", HistoryPillTone.Neutral)]
    [InlineData(null, HistoryPillTone.Neutral)]
    public void PriorityTone_UrgenteEhErroImportanteEhAviso(string? label, HistoryPillTone esperado) =>
        Assert.Equal(esperado, HistoryPillPresentation.PriorityTone(label));

    [Theory]
    [InlineData("Maior é melhor · melhorou", "melhorou", "Maior é melhor")]
    [InlineData("Menor é melhor · piorou", "piorou", "Menor é melhor")]
    [InlineData("este PC melhor", "este PC melhor", "")]
    [InlineData("sem par no relatório", "sem par no relatório", "")]
    [InlineData("", "", "")]
    [InlineData(null, "", "")]
    public void DirecaoSeparada_VereditDentroDaPilulaReguaFora(
        string? direction, string veredito, string regra)
    {
        Assert.Equal(veredito, HistoryPillPresentation.VerdictText(direction));
        Assert.Equal(regra, HistoryPillPresentation.RuleText(direction));
    }

    [Fact]
    public void Conversor_RetornaNomeDoTomPorParametro()
    {
        var conv = new HistoryPillToneConverter();
        CultureInfo c = CultureInfo.InvariantCulture;
        Assert.Equal("Ok", conv.Convert("Maior é melhor · melhorou", typeof(string), "Direction", c));
        Assert.Equal("Error", conv.Convert("URGENTE", typeof(string), "Priority", c));
        Assert.Equal("Neutral", conv.Convert("", typeof(string), "Direction", c));
        Assert.Throws<NotSupportedException>(() =>
            conv.ConvertBack("Ok", typeof(string), "Direction", c));
    }
}
