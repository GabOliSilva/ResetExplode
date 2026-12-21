using System.Globalization;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Guardas da frente S2 (Onda Excelência Visual, ficha-fps-e-gargalo.md) —
/// página FPS e gargalo (PageGames) em MainWindow.xaml, medida contra a
/// pele Mac congelada e a fundação da Frente 0 (PR #1259):
/// respiro 1280 centrado, segmentados no trilho único SegTrack/SegItem,
/// busca no SearchBox da casa, pílula de veredito tingida por estado com
/// ponto de 6px (EXCELENTE e INJOGÁVEL nunca com a mesma cara), pílula
/// que some sem veredito e selo "Sem leitura" no lugar, barra de FPS e
/// barras dos medidores de 6px em Accent, metadados 12–13px, títulos do
/// veredito fora da Sora, raios únicos de cartão, botões em
/// caixa-sentença, estado vazio da busca desenhado em cartão e erro da
/// API com cor própria (nunca metadado truncado).
///
/// Divergências nomeadas (não são PASSA e não entram nestas guardas):
/// item 4 (vidro da lateral sem blur) — casca compartilhada, técnica de
/// vidro da pesquisa premium, fora desta frente. Item 31 (campo de
/// senha da chave de API dividindo o cartão Fonte) — a gramática não
/// tem campo de credencial em cartão de conteúdo; registrado na ficha
/// para decisão separada, fora da correção mecânica desta fila.
/// Item 25 (filete de luz inset no topo dos cartões) — NÃO PASSA
/// VISÍVEL não corrigido nesta frente: a página segue em GlassCard
/// porque a guarda pré-existente
/// AccessibilityTests.PaginasInternas_CartoesDeVidroSemCartaoFosco
/// exige GlassCard por página; adotar o CardFrame da Frente 0 pede
/// decisão da coordenação sobre aquela guarda, como na S1.
/// Itens 8/9 (padding do cartão de jogo 16,14 e gap da grade 12) e
/// 12/15/16/24/29/34 (tracking, subtítulo 13, line-height, borda .05,
/// relevo do chip, sombra do primário) — débito de precisão sem
/// diferença visível isolada, fora da régua desta frente; seguem
/// NÃO PASSA de precisão. Itens 13/14 (H1/H2): a fundação da Frente 0
/// já trocou família/tamanho do H1 e o tamanho do H2; o H2 segue na
/// família Display no Theme.xaml (fundação compartilhada), fora do
/// escopo de página desta frente — os títulos de cartão da página
/// usam o degrau medido onde a ficha cobrava (veredito, item 21).
/// Item 40 entregue PARCIAL: o estado vazio virou cartão com o texto,
/// sem o título/ação do desenho completo da ficha.
/// Efeito visual aguardando captura no PC de Gabriel (rodízio final).
/// </summary>
public sealed class FpsGargaloPaginaGuardTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static string Pagina()
    {
        string xaml = File.ReadAllText(Path.Combine(Raiz, "MainWindow.xaml"));
        int ini = xaml.IndexOf("x:Name=\"PageGames\"", StringComparison.Ordinal);
        int fim = xaml.IndexOf("x:Name=\"PageOverlay\"", StringComparison.Ordinal);
        Assert.True(ini >= 0 && fim > ini, "fatia da página FPS e gargalo localizada");
        return xaml[ini..fim];
    }

    private static string Recursos()
    {
        string xaml = File.ReadAllText(Path.Combine(Raiz, "MainWindow.xaml"));
        int ini = xaml.IndexOf("<Window.Resources>", StringComparison.Ordinal);
        int fim = xaml.IndexOf("</Window.Resources>", StringComparison.Ordinal);
        Assert.True(ini >= 0 && fim > ini, "recursos da janela localizados");
        return xaml[ini..fim];
    }

    [Fact]
    public void Respiro_MaxWidth1280Centrado()
    {
        string pg = Pagina();
        Assert.Contains("MaxWidth=\"1280\"", pg, StringComparison.Ordinal);
        Assert.Contains("Margin=\"32,24,32,40\"", pg, StringComparison.Ordinal);
        Assert.Contains("HorizontalAlignment=\"Center\"", pg, StringComparison.Ordinal);
        Assert.DoesNotContain("Margin=\"36,30,36,30\"", pg, StringComparison.Ordinal);
    }

    [Fact]
    public void Cartoes_RaioUnico_SemRadiusModalNaPagina()
    {
        string pg = Pagina();
        Assert.DoesNotContain("RadiusModal", pg, StringComparison.Ordinal);
        Assert.DoesNotContain("Padding=\"26\"", pg, StringComparison.Ordinal);
    }

    [Fact]
    public void Segmentados_QuatroGruposNoTrilhoUnico()
    {
        string pg = Pagina();
        int trilhos = pg.Split(new[] { "Style=\"{StaticResource SegTrack}\"" },
            StringSplitOptions.None).Length - 1;
        Assert.True(trilhos >= 4,
            $"Resolução, Gráficos, Upscaling e Duração no trilho único (achados {trilhos})");
        Assert.DoesNotContain("Style=\"{StaticResource Chip}\"", pg, StringComparison.Ordinal);
        Assert.DoesNotContain("Margin=\"0,0,6,0\"", pg, StringComparison.Ordinal);
    }

    [Fact]
    public void Busca_DaPaginaUsaSearchBoxDaCasa()
    {
        string pg = Pagina();
        int i = pg.IndexOf("x:Name=\"GameSearch\"", StringComparison.Ordinal);
        Assert.True(i >= 0);
        string bloco = pg[i..Math.Min(pg.Length, i + 400)];
        Assert.Contains("Style=\"{StaticResource SearchBox}\"", bloco, StringComparison.Ordinal);
    }

    [Fact]
    public void Botoes_CaixaSentenca_SemCaixaAlta()
    {
        string pg = Pagina();
        Assert.DoesNotContain("SALVAR CHAVE", pg, StringComparison.Ordinal);
        Assert.DoesNotContain("INICIAR ANÁLISE", pg, StringComparison.Ordinal);
        Assert.DoesNotContain("EXPORTAR SESSÃO", pg, StringComparison.Ordinal);
        Assert.Contains("Content=\"Iniciar análise\"", pg, StringComparison.Ordinal);
        Assert.Contains("Content=\"Exportar sessão (CSV)\"", pg, StringComparison.Ordinal);
    }

    [Fact]
    public void Fonte_BotoesDaChaveEmCaixaSentenca()
    {
        Assert.Equal("Salvar chave", GamePresentation.SourceFor(false).Button);
        Assert.Equal("Atualizar chave", GamePresentation.SourceFor(true).Button);
    }

    [Fact]
    public void PilulaDeVeredito_TingidaPorEstadoComPonto()
    {
        string pg = Pagina();
        Assert.Contains("PillOkSoft", pg, StringComparison.Ordinal);
        Assert.Contains("PillWarnSoft", pg, StringComparison.Ordinal);
        Assert.Contains("PillErrorSoft", pg, StringComparison.Ordinal);
        Assert.Contains("StatePillDot", pg, StringComparison.Ordinal);
        Assert.Contains("StatePillText", pg, StringComparison.Ordinal);
        // Sem veredito, a pílula some (nada de pílula fantasma vazia) e o
        // selo "Sem leitura" aparece no lugar.
        Assert.Contains("Value=\"\"", pg, StringComparison.Ordinal);
        Assert.Contains("Sem leitura", pg, StringComparison.Ordinal);
        // O mapa veredito -> tinta é amarrado par a par: cada gatilho de
        // Rating precisa carregar a tinta do seu estado na mesma janela.
        foreach (var (rating, tinta) in new[]
        {
            ("EXCELENTE", "PillOkSoft"), ("ÓTIMO", "PillOkSoft"),
            ("FRACO", "PillWarnSoft"), ("INJOGÁVEL", "PillErrorSoft"),
        })
        {
            int i = pg.IndexOf($"Value=\"{rating}\"", StringComparison.Ordinal);
            Assert.True(i >= 0, rating);
            string janela = pg[i..Math.Min(pg.Length, i + 300)];
            Assert.Contains(tinta, janela, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void BarraDeFps_SeisPxEmAccentComRaio()
    {
        string pg = Pagina();
        int i = pg.IndexOf("escala até 240 FPS", StringComparison.Ordinal);
        Assert.True(i >= 0);
        string bloco = pg[i..Math.Min(pg.Length, i + 700)];
        Assert.Contains("Height=\"6\"", bloco, StringComparison.Ordinal);
        Assert.Contains("Background=\"{DynamicResource Accent}\"", bloco, StringComparison.Ordinal);
        Assert.Contains("CornerRadius=\"999\"", bloco, StringComparison.Ordinal);
        Assert.DoesNotContain("Height=\"3\"", bloco, StringComparison.Ordinal);
    }

    [Fact]
    public void Medidores_BarraSeisPxEmAccent_RotuloValor13()
    {
        string rec = Recursos();
        int i = rec.IndexOf("x:Key=\"Meter\"", StringComparison.Ordinal);
        Assert.True(i >= 0);
        string bloco = rec[i..Math.Min(rec.Length, i + 1400)];
        Assert.Contains("Height=\"6\"", bloco, StringComparison.Ordinal);
        Assert.Contains("Background=\"{DynamicResource Accent}\"", bloco, StringComparison.Ordinal);
        Assert.DoesNotContain("Background=\"{DynamicResource Fg}\"", bloco, StringComparison.Ordinal);
        Assert.Contains("Text=\"{Binding Label}\" Foreground=\"{DynamicResource Muted}\" FontSize=\"13\"",
            bloco, StringComparison.Ordinal);
        Assert.Contains("Text=\"{Binding Value}\" FontFamily=\"{StaticResource Mono}\" FontSize=\"13\"",
            bloco, StringComparison.Ordinal);
    }

    [Fact]
    public void Metadados_DoCartaoEm12a13_Nunca14()
    {
        string pg = Pagina();
        int i = pg.IndexOf("x:Name=\"GameList\"", StringComparison.Ordinal);
        Assert.True(i >= 0);
        string grade = pg[i..];
        Assert.Contains("Text=\"{Binding Genre}\" Foreground=\"{DynamicResource Faint}\" FontSize=\"13\"",
            grade, StringComparison.Ordinal);
        Assert.Contains("Text=\"{Binding Source}\" Foreground=\"{DynamicResource Faint}\" FontSize=\"12\"",
            grade, StringComparison.Ordinal);
        Assert.Contains("Text=\"{Binding Detail}\" FontSize=\"13\"",
            grade, StringComparison.Ordinal);
    }

    [Fact]
    public void TitulosDoVeredito_ForaDaSora()
    {
        string pg = Pagina();
        int a = pg.IndexOf("x:Name=\"BnLiveTitle\"", StringComparison.Ordinal);
        Assert.True(a >= 0);
        string aoVivo = pg[a..Math.Min(pg.Length, a + 200)];
        Assert.Contains("FontFamily=\"{StaticResource Text}\" FontSize=\"15\"",
            aoVivo, StringComparison.Ordinal);
        int b = pg.IndexOf("x:Name=\"BnResultTitle\"", StringComparison.Ordinal);
        Assert.True(b >= 0);
        string resultado = pg[b..Math.Min(pg.Length, b + 200)];
        Assert.Contains("FontFamily=\"{StaticResource Text}\" FontSize=\"15\"",
            resultado, StringComparison.Ordinal);
        Assert.DoesNotContain("FontFamily=\"{StaticResource Display}\"",
            pg, StringComparison.Ordinal);
    }

    [Fact]
    public void EstadoVazioDaBusca_DesenhadoEmCartao()
    {
        string pg = Pagina();
        int i = pg.IndexOf("x:Name=\"GameSearchEmptyCard\"", StringComparison.Ordinal);
        Assert.True(i >= 0);
        string cartao = pg[i..Math.Min(pg.Length, i + 300)];
        Assert.Contains("Style=\"{StaticResource GlassCard}\"", cartao, StringComparison.Ordinal);
        Assert.Contains("x:Name=\"GameSearchEmpty\"", cartao, StringComparison.Ordinal);
        string cs = File.ReadAllText(Path.Combine(Raiz, "MainWindow.xaml.cs"));
        Assert.Contains("GameSearchEmptyCard.Visibility", cs, StringComparison.Ordinal);
    }

    [Fact]
    public void ErroDaApi_MarcadoComoErro_NaoMetadado()
    {
        var row = new GameRow(new GameInfo("Jogo X", "FPS", 100, 100));
        Assert.False(row.IsErrorDetail);
        row.Set(60, 0, "ESTIMATIVA", "API: chave recusada");
        Assert.True(row.IsErrorDetail);
        row.Set(60, 0, "ESTIMATIVA", "gargalo: GPU");
        Assert.False(row.IsErrorDetail);
        string pg = Pagina();
        Assert.Contains("IsErrorDetail", pg, StringComparison.Ordinal);
        Assert.Contains("DangerText", pg, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(1.0, "Equilibrado")]
    [InlineData(0.4, "Desbalanceado")]
    [InlineData(2.5, "Desbalanceado")]
    public void TomDoEquilibrio_CentroEquilibrado_ExtremosDesbalanceados(double ratio, string esperado)
    {
        Assert.Equal(esperado,
            BottleneckPresentation.BalanceTone(ratio));
    }

    [Fact]
    public void TomDoEquilibrio_SemIndiceEhSemLeitura()
    {
        Assert.Equal("SemLeitura", BottleneckPresentation.BalanceTone(0));
        Assert.Equal("SemLeitura", BottleneckPresentation.BalanceTone(double.NaN));
        Assert.Equal("SemLeitura", BottleneckPresentation.BalanceTone(-1));
    }

    [Fact]
    public void PontoDoEquilibrio_ComCorSemanticaNoCodigo()
    {
        string cs = File.ReadAllText(Path.Combine(Raiz, "MainWindow.xaml.cs"));
        Assert.Contains("BalanceTone", cs, StringComparison.Ordinal);
        Assert.Contains("BnBalanceDot.Fill", cs, StringComparison.Ordinal);
        Assert.Contains("\"Equilibrado\" => \"Success\"", cs, StringComparison.Ordinal);
        Assert.Contains("\"Desbalanceado\" => \"Warning\"", cs, StringComparison.Ordinal);
    }
}
