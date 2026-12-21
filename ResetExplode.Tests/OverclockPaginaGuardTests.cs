using System.Text.RegularExpressions;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Guardas da frente S3 (Onda Excelência Visual, ficha-overclock.md
/// remedida em especificacao-s3-overclock.md contra a main a6b417b) —
/// página Overclock (PageOc) em MainWindow.xaml, contra a pele Mac
/// congelada e a fundação da Frente 0 (#1259/#1261):
/// respiro 1280 centrado no padrão da casa, gap 24 entre cartões,
/// título de cartão CardTitle 15/600 sob o Label, linha de estado
/// da GPU desenhada como pílula neutra com ponto (só o DESENHO do
/// estado muda; recolher os controles por fabricante é o
/// divergente nomeado #7, NÃO implementado — decisão separada),
/// slider desabilitado com o preenchimento DESENHADO
/// (trilha de 6px; desabilitado esmaece a 0,6, nunca some), botões
/// em caixa-sentença, TESTAR/DURAÇÃO no trilho único SegTrack/
/// SegItem, progresso sem a sobrescrita de 4px, pílula de estado
/// da GPU e pílula do veredito tingida por estado (erro desenhado),
/// veredito em destaque 40 mono, linhas do resultado com hairline
/// e padding 11/0, cartões aninhados virando linhas e selo do guia
/// BIOS 36x36 raio 10.
///
/// Divergências nomeadas (não são PASSA): #2 cabeçalho interno —
/// superado pelo padrão da casa confirmado em S1/S2
/// (eyebrow+H1+Sub ficam); #6 estrutura de conteúdo dos 5 cartões
/// — reestruturação de conteúdo é frente própria, fora da
/// apresentação; #7 recolher os controles da GPU por fabricante —
/// comportamento, decisão separada (veto do Fiscal 1001 à PR
/// #1266: a guarda desta página afirma o NÃO recolhimento);
/// #19 quatro primários, um por cartão — critério declarado no
/// corpo da PR (a guarda PrimarioPorPaginaTests segue sem vigiar
/// esta página, como pendência nomeada dela). #31 PARCIAL: erro
/// desenhado na pílula do veredito e no resultado bloqueado da
/// GPU (OcGpuResult); OcRecentErrors e GuidedDiagnosisSummary
/// carregam estados mistos e o tom por estado exige código —
/// parcial nomeado no corpo da PR. Fundação/residual fora desta
/// página: #4, #5, #11, #12, #27, #32.
/// Efeito visual aguardando captura no PC de Gabriel (rodízio).
/// </summary>
public sealed class OverclockPaginaGuardTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static string Pagina()
    {
        string xaml = File.ReadAllText(Path.Combine(Raiz, "MainWindow.xaml"));
        int ini = xaml.IndexOf("x:Name=\"PageOc\"", StringComparison.Ordinal);
        int fim = xaml.IndexOf("x:Name=\"PageStress\"", StringComparison.Ordinal);
        Assert.True(ini >= 0 && fim > ini, "fatia da página Overclock localizada");
        return xaml[ini..fim];
    }

    private static string Tema() =>
        File.ReadAllText(Path.Combine(Raiz, "Theme.xaml"));

    private static string CodigoOc() =>
        File.ReadAllText(Path.Combine(Raiz, "MainWindow.Oc.cs"));

    private static int Contar(string texto, string trecho) =>
        texto.Split(new[] { trecho }, StringSplitOptions.None).Length - 1;

    [Fact]
    public void Respiro_MaxWidth1280CentradoPadraoDaCasa()
    {
        string pg = Pagina();
        Assert.Contains("Margin=\"32,24,32,40\"", pg, StringComparison.Ordinal);
        Assert.Contains("MaxWidth=\"1280\"", pg, StringComparison.Ordinal);
        Assert.Contains("HorizontalAlignment=\"Center\"", pg, StringComparison.Ordinal);
        Assert.DoesNotContain("Margin=\"36,30,36,30\"", pg, StringComparison.Ordinal);
    }

    [Fact]
    public void Gap_EntreCartoes24_Sem14()
    {
        string pg = Pagina();
        Assert.DoesNotContain("Margin=\"0,0,0,14\"", pg, StringComparison.Ordinal);
        Assert.True(Contar(pg, "Margin=\"0,0,0,24\"") >= 4,
            "cabeçalho e cartões separados por 24");
    }

    [Fact]
    public void TitulosDeCartao_CardTitle15_600_NosCincoCartoes()
    {
        string pg = Pagina();
        Assert.True(Contar(pg, "Style=\"{StaticResource CardTitle}\"") >= 5,
            "um título de cartão 15/600 por cartão");
        foreach (string titulo in new[]
        {
            "Limite de energia e teto de clock",
            "Teste de estabilidade do ajuste",
            "Desligamentos e travamentos",
            "Experimento de energia, um passo por vez",
            "Passo a passo na BIOS",
        })
            Assert.Contains(titulo, pg, StringComparison.Ordinal);
    }

    [Fact]
    public void Gpu_LinhaDeEstadoDesenhada_SemRecolherControles()
    {
        string pg = Pagina();
        // #7 DIVERGENTE NOMEADO (especificação remedida + veto do
        // Fiscal 1001 à PR #1266, rodada 2): ocultar/recolher os
        // controles por fabricante é comportamento, decisão
        // separada — NÃO implementado nesta frente. O que a S3
        // desenha é a linha de estado: pílula neutra com ponto
        // contendo o OcGpuState (o código só troca o texto dela).
        Assert.Contains("x:Name=\"OcGpuPill\"", pg, StringComparison.Ordinal);
        Assert.Contains("Style=\"{StaticResource StatePillNeutral}\"", pg, StringComparison.Ordinal);
        Assert.Contains("Style=\"{StaticResource StatePillDotNeutral}\"", pg, StringComparison.Ordinal);
        Assert.Contains("x:Name=\"OcGpuState\"", pg, StringComparison.Ordinal);
        // O painel de controles existe nomeado, nasce VISÍVEL no
        // XAML (sem Visibility inicial) e nenhum código o recolhe:
        // a guarda afirma o NÃO recolhimento, nos dois ramos.
        Assert.Contains("x:Name=\"OcGpuControls\"", pg, StringComparison.Ordinal);
        int i = pg.IndexOf("x:Name=\"OcGpuControls\"", StringComparison.Ordinal);
        string painel = pg[i..Math.Min(pg.Length, i + 100)];
        Assert.DoesNotContain("Visibility", painel, StringComparison.Ordinal);
        string codigo = CodigoOc();
        Assert.DoesNotContain("OcGpuControls.Visibility", codigo, StringComparison.Ordinal);
        // Valores e handlers do slider intactos: o painel inteiro
        // segue desenhado para qualquer fabricante.
        Assert.Contains("Minimum=\"175\"", pg, StringComparison.Ordinal);
        Assert.Contains("Maximum=\"300\"", pg, StringComparison.Ordinal);
        Assert.Contains("ValueChanged=\"OcPower_Changed\"", pg, StringComparison.Ordinal);
    }

    [Fact]
    public void Slider_DesabilitadoComPreenchimentoDesenhado_Trilha6()
    {
        string tema = Tema();
        int f = tema.IndexOf("<Style x:Key=\"SliderFill\"", StringComparison.Ordinal);
        Assert.True(f >= 0);
        string fill = tema[f..Math.Min(tema.Length, f + 900)];
        Assert.Contains("Height=\"6\"", fill, StringComparison.Ordinal);

        int s = tema.IndexOf("<Style TargetType=\"Slider\">", StringComparison.Ordinal);
        Assert.True(s >= 0);
        string implicito = tema[s..Math.Min(tema.Length, s + 4200)];
        Assert.Contains("x:Name=\"sliderTrack\" Height=\"6\"", implicito, StringComparison.Ordinal);
        // Desabilitado: preenchimento desenhado a 0,6 como trilho e
        // pino — nunca Opacity 0 (era o "só o pino" da ficha #8).
        Assert.Contains("<Setter TargetName=\"sliderFillButton\" Property=\"Opacity\" Value=\"0.6\"/>",
            implicito, StringComparison.Ordinal);
        Assert.DoesNotContain("<Setter TargetName=\"sliderFillButton\" Property=\"Opacity\" Value=\"0\"/>",
            implicito, StringComparison.Ordinal);
    }

    [Fact]
    public void Botoes_CaixaSentenca_NosDoze()
    {
        string pg = Pagina();
        foreach (string alta in new[]
        {
            "Content=\"APLICAR\"", "Content=\"RESTAURAR PADRÃO\"",
            "Content=\"INICIAR VERIFICAÇÃO\"", "Content=\"ANALISAR DESLIGAMENTOS\"",
            "Content=\"AUDITAR ENERGIA (SOMENTE LEITURA)\"",
            "Content=\"EVIDÊNCIA DE TELA AZUL (SOMENTE LEITURA)\"",
            "Content=\"COMEÇAR TESTE\"", "Content=\"CORTOU\"",
            "Content=\"FICOU ESTÁVEL\"", "Content=\"INCONCLUSIVO\"",
            "Content=\"BLOQUEIO DE SEGURANÇA\"",
            "Content=\"EXPORTAR RESUMO DO EPISÓDIO\"",
        })
            Assert.DoesNotContain(alta, pg, StringComparison.Ordinal);
        foreach (string sentenca in new[]
        {
            "Content=\"Aplicar\"", "Content=\"Restaurar padrão\"",
            "Content=\"Iniciar verificação\"", "Content=\"Analisar desligamentos\"",
            "Content=\"Auditar energia (somente leitura)\"",
            "Content=\"Evidência de tela azul (somente leitura)\"",
            "Content=\"Começar teste\"", "Content=\"Cortou\"",
            "Content=\"Ficou estável\"", "Content=\"Inconclusivo\"",
            "Content=\"Bloqueio de segurança\"",
            "Content=\"Exportar resumo do episódio\"",
        })
            Assert.Contains(sentenca, pg, StringComparison.Ordinal);
        // O código que repõe o texto do botão ao fim da verificação
        // usa a mesma caixa-sentença (nada de caixa alta voltando).
        string codigo = CodigoOc();
        Assert.DoesNotContain("\"INICIAR VERIFICAÇÃO\"", codigo, StringComparison.Ordinal);
        Assert.Contains("\"Iniciar verificação\"", codigo, StringComparison.Ordinal);
        Assert.Contains("\"Cancelar\"", codigo, StringComparison.Ordinal);
    }

    [Fact]
    public void Segmentados_TestarDuracaoNoTrilhoUnico()
    {
        string pg = Pagina();
        Assert.Equal(2, Contar(pg, "Style=\"{StaticResource SegTrack}\""));
        Assert.Equal(6, Contar(pg, "Style=\"{StaticResource SegItem}\""));
        Assert.DoesNotContain("Style=\"{StaticResource Chip}\"", pg, StringComparison.Ordinal);
        // Tags e grupos que alimentam a lógica seguem idênticos.
        Assert.Contains("GroupName=\"OcTarget\"", pg, StringComparison.Ordinal);
        Assert.Contains("GroupName=\"OcDur\"", pg, StringComparison.Ordinal);
        Assert.Contains("Tag=\"cpu\"", pg, StringComparison.Ordinal);
        Assert.Contains("Tag=\"15\"", pg, StringComparison.Ordinal);
    }

    [Fact]
    public void Progresso_SemSobrescritaDe4px()
    {
        string pg = Pagina();
        int i = pg.IndexOf("x:Name=\"OcProgress\"", StringComparison.Ordinal);
        Assert.True(i >= 0);
        string elemento = pg[i..Math.Min(pg.Length, i + 400)];
        Assert.DoesNotContain("Height=\"4\"", elemento, StringComparison.Ordinal);
        Assert.Contains("Style=\"{StaticResource ThinProgress}\"", elemento, StringComparison.Ordinal);
    }

    [Fact]
    public void Erro_DesenhoProprio_ResultadoBloqueadoDaGpu()
    {
        string pg = Pagina();
        // #31 PARCIAL (veto do Fiscal 1001, rodada 2): o erro/
        // resultado ganha desenho próprio onde o desenho é
        // puramente apresentacional. OcGpuResult só recebe os
        // avisos de contenção (ApplyBlockedText/ResetBlockedText
        // em MainWindow.Oc.cs): nasce desenhado em âmbar de
        // atenção (Warning), nunca texto Muted puro como uma
        // legenda qualquer.
        int i = pg.IndexOf("x:Name=\"OcGpuResult\"", StringComparison.Ordinal);
        Assert.True(i >= 0);
        string elemento = pg[i..Math.Min(pg.Length, i + 200)];
        Assert.Contains("Foreground=\"{DynamicResource Warning}\"", elemento, StringComparison.Ordinal);
        // OcRecentErrors e GuidedDiagnosisSummary seguem texto
        // por ora: carregam estados mistos (nenhum erro / com
        // erro / progresso / resumo) e o tom por estado exige
        // código — parcial nomeado no corpo da PR, fora desta
        // guarda (não cristalizar o parcial como forma final).
    }

    [Fact]
    public void Veredito_Destaque40Mono_ComPilulaTingidaPorEstado()
    {
        string pg = Pagina();
        int i = pg.IndexOf("x:Name=\"OcVerdict\"", StringComparison.Ordinal);
        Assert.True(i >= 0);
        string elemento = pg[i..Math.Min(pg.Length, i + 300)];
        Assert.Contains("FontSize=\"40\"", elemento, StringComparison.Ordinal);
        Assert.Contains("FontFamily=\"{StaticResource Mono}\"", elemento, StringComparison.Ordinal);
        Assert.Contains("FontWeight=\"SemiBold\"", elemento, StringComparison.Ordinal);
        // Pílula do veredito: nasce neutra e o código a tinge pelo
        // desfecho (ok x erro) — o erro ganha desenho próprio (#31).
        Assert.Contains("x:Name=\"OcVerdictPill\"", pg, StringComparison.Ordinal);
        Assert.Contains("x:Name=\"OcVerdictDot\"", pg, StringComparison.Ordinal);
        Assert.Contains("x:Name=\"OcVerdictPillText\"", pg, StringComparison.Ordinal);
        string codigo = CodigoOc();
        Assert.Contains("StatePillOk", codigo, StringComparison.Ordinal);
        Assert.Contains("StatePillError", codigo, StringComparison.Ordinal);
        Assert.Contains("StatePillDotOk", codigo, StringComparison.Ordinal);
        Assert.Contains("StatePillDotError", codigo, StringComparison.Ordinal);
    }

    [Fact]
    public void Resultado_LinhasComHairlinePadding11_SemOpacidade()
    {
        string pg = Pagina();
        Assert.DoesNotContain("Opacity=\"0.7\"", pg, StringComparison.Ordinal);
        int i = pg.IndexOf("x:Name=\"OcResult\"", StringComparison.Ordinal);
        Assert.True(i >= 0);
        string bloco = pg[i..Math.Min(pg.Length, i + 1600)];
        Assert.Contains("Padding=\"0,11\"", bloco, StringComparison.Ordinal);
        Assert.Contains("BorderBrush=\"{DynamicResource GlassLine}\"", bloco, StringComparison.Ordinal);
        Assert.Contains("FontWeight=\"SemiBold\"", bloco, StringComparison.Ordinal);
    }

    [Fact]
    public void CartoesAninhados_ViraramLinhas_SoCincoGlassCard()
    {
        string pg = Pagina();
        Assert.Equal(5, Contar(pg, "Style=\"{StaticResource GlassCard}\""));
        // O cartão do veredito não é mais um GlassCard aninhado.
        int i = pg.IndexOf("x:Name=\"OcVerdictCard\"", StringComparison.Ordinal);
        Assert.True(i >= 0);
        string elemento = pg[i..Math.Min(pg.Length, i + 300)];
        Assert.DoesNotContain("GlassCard", elemento, StringComparison.Ordinal);
    }

    [Fact]
    public void GuiaBios_Selo36x36Raio10()
    {
        string pg = Pagina();
        int i = pg.IndexOf("x:Name=\"OcGuide\"", StringComparison.Ordinal);
        Assert.True(i >= 0);
        string bloco = pg[i..];
        Assert.Contains("Width=\"36\"", bloco, StringComparison.Ordinal);
        Assert.Contains("Height=\"36\"", bloco, StringComparison.Ordinal);
        Assert.Contains("CornerRadius=\"10\"", bloco, StringComparison.Ordinal);
        Assert.DoesNotContain("Width=\"24\" Height=\"24\"", bloco, StringComparison.Ordinal);
    }

    [Fact]
    public void PisoDeLeitura_NenhumFontSizeAbaixoDe12NaPagina()
    {
        string pg = Pagina();
        foreach (Match m in Regex.Matches(pg, "FontSize=\"(\\d+(?:\\.\\d+)?)\""))
        {
            double tamanho = double.Parse(m.Groups[1].Value,
                System.Globalization.CultureInfo.InvariantCulture);
            Assert.True(tamanho >= 12, $"FontSize {m.Value} abaixo do piso de 12");
        }
    }
}
