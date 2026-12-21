using System.Xml.Linq;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Frente S10 (fila D4, ficha-relat-rio remedida em
/// especificacao-s10-relatorio.md): a PageReport recebe a pele Mac
/// que a fundacao ja deu as irmas S1-S9 — largura/respiro da casa,
/// eyebrow, os 2 cartoes magros fundidos em 1 cartao agrupado com
/// hairline, botoes em caixa mista sem padding local, estado de
/// exportacao em pilula nomeada (molde S5/S8) com a nota fixa em
/// elemento proprio, e a secao "um por um" dentro de cartao como
/// linhas de tabela agrupada alinhadas ao catalogo (7 itens: o
/// principal no cartao, os 6 individuais como linhas).
/// Guardas ancoradas no elemento nomeado (molde do Fiscal 1001).
/// Adaptacao nomeada: o texto da pilula mantem o nome historico
/// ReportPageStatus (travado por AccessibilityTests e pelo
/// code-behind), em vez de um terceiro nome novo.
/// Fora de escopo nomeado: #24 (estado "ainda nao existe" por item
/// e fatia de comportamento), #4/#8/#9/#11 (globais/fundacao; #9
/// decidido no P8 — migracao CardFrame e frente propria pos-onda).
/// </summary>
public sealed class RelatorioPaginaGuardTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2006/xaml";

    private static XElement Pagina()
    {
        var janela = XDocument.Load(Path.Combine(Raiz, "MainWindow.xaml"));
        return janela.Descendants(Xaml + "ScrollViewer")
            .Single(e => e.Attribute(X + "Name")?.Value == "PageReport");
    }

    private static XElement PorNome(XElement raiz, string nome) =>
        raiz.Descendants().Single(e => e.Attribute(X + "Name")?.Value == nome);

    private static string Estilo(XElement e) => e.Attribute("Style")?.Value ?? "";

    private static string Fonte(string rel) =>
        File.ReadAllText(Path.Combine(Raiz, rel)).Replace("\r\n", "\n");

    [Fact]
    public void Cabecalho_LarguraRespiroDaCasa_Eyebrow()
    {
        var pagina = Pagina();
        var pilha = pagina.Elements(Xaml + "StackPanel").Single();
        Assert.Equal("32,24,32,40", pilha.Attribute("Margin")?.Value);
        Assert.Equal("1280", pilha.Attribute("MaxWidth")?.Value);
        Assert.Equal("Center", pilha.Attribute("HorizontalAlignment")?.Value);
        var eyebrow = pagina.Descendants(Xaml + "TextBlock")
            .Single(t => t.Attribute("Text")?.Value == "EXPORTAR");
        Assert.Equal("{StaticResource Eyebrow}", Estilo(eyebrow));
        var titulo = pagina.Descendants(Xaml + "TextBlock")
            .Single(t => t.Attribute("Text")?.Value == "Relatório");
        Assert.Equal("{StaticResource H1}", Estilo(titulo));
    }

    [Fact]
    public void CartaoFundido_DuasAcoes_Hairline_UmPrimario_PaddingDaCasa()
    {
        var pagina = Pagina();
        // Um cartao agrupado so para as duas acoes de exportar (#5).
        var cartoes = pagina.Descendants(Xaml + "Border")
            .Where(b => Estilo(b) == "{StaticResource GlassCard}").ToList();
        Assert.Equal(2, cartoes.Count); // fundido + o das individuais (#21)
        var fundido = cartoes.Single(c =>
            c.Descendants().Any(e => e.Attribute(X + "Name")?.Value == "BtnReportMain"));
        Assert.True(fundido.Descendants()
            .Any(e => e.Attribute(X + "Name")?.Value == "BtnReportBundle"));
        Assert.Equal("24", fundido.Attribute("Padding")?.Value);
        Assert.Equal("0,24,0,0", fundido.Attribute("Margin")?.Value);
        // Hairline separando as duas linhas de acao.
        Assert.Contains(fundido.Descendants(Xaml + "Border"), b =>
            b.Attribute("BorderBrush")?.Value == "{DynamicResource GlassLine}" &&
            b.Attribute("BorderThickness")?.Value == "0,1,0,0");
        // 1 primario na pagina inteira (#13 vigiado).
        var primarios = pagina.Descendants(Xaml + "Button")
            .Where(b => Estilo(b) == "{StaticResource PrimaryButton}").ToList();
        var unico = Assert.Single(primarios);
        Assert.Equal("BtnReportMain", unico.Attribute(X + "Name")?.Value);
    }

    [Fact]
    public void BotoesDeCartao_CaixaMista_SemPaddingLocal()
    {
        var pagina = Pagina();
        var principal = PorNome(pagina, "BtnReportMain");
        Assert.Equal("Exportar relatório", principal.Attribute("Content")?.Value);
        Assert.Null(principal.Attribute("Padding"));
        var pacote = PorNome(pagina, "BtnReportBundle");
        Assert.Equal("Exportar tudo de uma vez", pacote.Attribute("Content")?.Value);
        Assert.Null(pacote.Attribute("Padding"));
        // Nenhum botao da pagina grita em caixa alta.
        foreach (var botao in pagina.Descendants(Xaml + "Button"))
        {
            string conteudo = botao.Attribute("Content")?.Value ?? "";
            if (conteudo.Length == 0) continue; // linhas: conteudo e filho, nao atributo
            Assert.NotEqual(conteudo.ToUpperInvariant(), conteudo);
        }
    }

    [Fact]
    public void Estado_PilulaNomeada_StatusDentroDaPilula_NotaSeparada()
    {
        var pagina = Pagina();
        var pilula = PorNome(pagina, "ReportStatusPill");
        Assert.Equal("Border", pilula.Name.LocalName);
        Assert.Equal("{StaticResource StatePillNeutral}", Estilo(pilula));
        Assert.Equal("Collapsed", pilula.Attribute("Visibility")?.Value);
        var ponto = PorNome(pilula, "ReportStatusDot");
        Assert.Equal("{StaticResource StatePillDotNeutral}", Estilo(ponto));
        // O texto de estado historico mora dentro da pilula, no
        // estilo de texto dela, e nasce vazio (so estado) — #19/#20.
        var status = PorNome(pilula, "ReportPageStatus");
        Assert.Equal("{StaticResource StatePillText}", Estilo(status));
        Assert.True(string.IsNullOrEmpty(status.Attribute("Text")?.Value));
        // A nota fixa virou elemento proprio, discreto — nao e estado.
        var nota = PorNome(pagina, "ReportFilesNote");
        Assert.Equal("Os arquivos de cada página também continuam nas páginas deles, abaixo.",
            nota.Attribute("Text")?.Value);
        Assert.Equal("12", nota.Attribute("FontSize")?.Value);
        Assert.Equal("{DynamicResource Faint}", nota.Attribute("Foreground")?.Value);
    }

    [Fact]
    public void Individuais_CartaoAgrupado_SeisLinhasDoCatalogo()
    {
        var pagina = Pagina();
        var cartao = PorNome(pagina, "ReportIndividualCard");
        Assert.Equal("{StaticResource GlassCard}", Estilo(cartao));
        Assert.Equal("24", cartao.Attribute("Padding")?.Value);
        Assert.Equal("0,24,0,0", cartao.Attribute("Margin")?.Value);
        Assert.Contains(cartao.Descendants(Xaml + "TextBlock"),
            t => t.Attribute("Text")?.Value == "EXPORTAR UM POR UM");
        // Sem WrapPanel de botoes soltos na pagina (#21/#22).
        Assert.DoesNotContain(pagina.Descendants(), e => e.Name.LocalName == "WrapPanel");

        var linhas = cartao.Descendants(Xaml + "Button")
            .Where(b => b.Attribute("Click")?.Value == "BtnReportGoto_Click").ToList();
        Assert.Equal(6, linhas.Count);
        var esperado = new[]
        {
            ("PageHistory", "Histórico", "O que o programa já registrou: testes, alertas e mudanças."),
            ("PageSensors", "Sessão de sensores", "A gravação de temperaturas e leituras, se você gravou uma."),
            ("PageGames", "Sessão de jogo (gargalo)", "A última análise de jogo concluída, se houver."),
            ("PageOc", "Resumo do episódio", "O pacote de suporte de desligamentos e travamentos."),
            ("PageSettings", "Preferências", "As suas escolhas no programa (sem chave de API)."),
            ("PageSystem", "Resumo do notebook", "O resumo da página Meu notebook, se foi gerado."),
        };
        for (int i = 0; i < esperado.Length; i++)
        {
            var (tag, nome, sub) = esperado[i];
            var linha = linhas[i];
            Assert.Equal(tag, linha.Attribute("Tag")?.Value);
            Assert.Equal("{StaticResource ReportRowButton}", Estilo(linha));
            var textos = linha.Descendants(Xaml + "TextBlock")
                .Select(t => t.Attribute("Text")?.Value).ToList();
            Assert.Contains(nome, textos);
            Assert.Contains(sub, textos);
            Assert.Contains("›", textos);
            // Ladrilho 36x36 raio 10 da gramatica da tabela (#22).
            Assert.Contains(linha.Descendants(Xaml + "Border"), b =>
                b.Attribute("Width")?.Value == "36" &&
                b.Attribute("Height")?.Value == "36" &&
                b.Attribute("CornerRadius")?.Value == "10");
        }
        // Hairlines entre as linhas (5 divisores para 6 linhas).
        var divisores = cartao.Descendants(Xaml + "Border")
            .Count(b => b.Attribute("Height")?.Value == "1" &&
                        b.Attribute("Background")?.Value == "{DynamicResource GlassLine}");
        Assert.Equal(5, divisores);
        // O item trocado da ficha (#23) nao volta.
        Assert.DoesNotContain(pagina.Descendants(Xaml + "TextBlock"),
            t => t.Attribute("Text")?.Value == "RESUMO DA MÁQUINA");
    }

    [Fact]
    public void ConstantesEDesfechos_CaixaMista_PilulaNosTresDesfechos()
    {
        string reportPage = Fonte("ReportPage.cs");
        Assert.Contains("MainButtonText = \"Exportar relatório\"", reportPage);
        Assert.Contains("BundleButtonText = \"Exportar tudo de uma vez\"", reportPage);
        Assert.DoesNotContain("EXPORTAR RELATÓRIO", reportPage);
        Assert.DoesNotContain("EXPORTAR TUDO DE UMA VEZ", reportPage);

        string report = Fonte("MainWindow.Report.cs");
        // Os desfechos passam pelo ajudante que pinta a pilula (#20/#25).
        Assert.Contains("private void SetReportStatus(", report);
        Assert.Contains("\"StatePillOk\", \"StatePillDotOk\"", report);
        Assert.Contains("\"StatePillError\", \"StatePillDotError\"", report);
        Assert.Contains("\"StatePillNeutral\", \"StatePillDotNeutral\"", report);
        // So o ajudante escreve o texto (1 ocorrencia); os
        // desfechos passam por ele.
        Assert.Equal(1, report.Split("ReportPageStatus.Text =").Length - 1);

        // O nucleo compartilhado restaura o texto que o botao ja
        // tinha (a pagina Relatorio nao regride para caixa alta e a
        // pagina Sistema nao muda) — #16 sem efeito colateral.
        string disks = Fonte("MainWindow.Disks.cs");
        Assert.Contains("object conteudoOriginal = button.Content;", disks);
        Assert.Contains("button.Content = conteudoOriginal;", disks);
        Assert.DoesNotContain("button.Content = \"EXPORTAR RELATÓRIO\"", disks);
    }

    private static string CorpoMetodo(string fonte, string assinatura, string proxima)
    {
        int i = fonte.IndexOf(assinatura, StringComparison.Ordinal);
        Assert.True(i >= 0, "assinatura nao encontrada: " + assinatura);
        int j = fonte.IndexOf(proxima, i + assinatura.Length, StringComparison.Ordinal);
        Assert.True(j > i, "fim do metodo nao encontrado: " + proxima);
        return fonte[i..j];
    }

    [Fact]
    public void Pilula_CorpoDoAjudanteEODesfechoDeCancelamentoVigiados()
    {
        // Rodada 2 (veto do Fiscal 1001, D1/D2): nao basta o literal
        // StatePill* existir no arquivo — o CORPO do ajudante e o
        // ramo de cancelamento do pacote sao vigiados por metodo.
        string report = Fonte("MainWindow.Report.cs");
        string ajudante = CorpoMetodo(report,
            "private void SetReportStatus(", "private async void BtnReportMain_Click");
        Assert.Contains("ReportPageStatus.Text = text;", ajudante);
        Assert.Contains("ReportStatusPill.Style = (Style)FindResource(pillStyle);", ajudante);
        Assert.Contains("ReportStatusDot.Style = (Style)FindResource(dotStyle);", ajudante);
        Assert.Contains("ReportStatusPill.Visibility = Visibility.Visible;", ajudante);
        Assert.Contains("AnnounceTerminal(text);", ajudante);

        string pacote = CorpoMetodo(report,
            "private async void BtnReportBundle_Click", "private static byte[] BuildBundleZip");
        // O desfecho novo da frente: cancelar o pacote vira estado
        // neutro desenhado, nao silencio (ficha #25).
        Assert.Contains(
            "SetReportStatus(\"Exportação cancelada — nenhum arquivo foi salvo.\"", pacote);
        Assert.Contains("BtnReportBundle.Content = \"Juntando…\";", pacote);
        Assert.Contains("BtnReportBundle.Content = ReportPage.BundleButtonText;", pacote);
    }

    [Fact]
    public void NucleoDoRelatorio_CapturaTransitorioERestauracaoNoFinally()
    {
        // Rodada 2 (veto do Fiscal 1001, D3): captura, transitorio e
        // restauracao ancorados DENTRO de ExportMainReportAsync, na
        // ordem captura -> transitorio -> finally -> restauracao.
        string disks = Fonte("MainWindow.Disks.cs");
        string metodo = CorpoMetodo(disks,
            "ExportMainReportAsync(Button button)",
            "private async Task<ReportData> BuildReportDataAsync");
        int captura = metodo.IndexOf("object conteudoOriginal = button.Content;", StringComparison.Ordinal);
        int transitorio = metodo.IndexOf("button.Content = \"Gerando…\";", StringComparison.Ordinal);
        int fim = metodo.IndexOf("finally", StringComparison.Ordinal);
        int restauracao = metodo.IndexOf("button.Content = conteudoOriginal;", StringComparison.Ordinal);
        Assert.True(captura >= 0 && transitorio > captura &&
                    fim > transitorio && restauracao > fim,
            "ordem captura/transitorio/finally/restauracao quebrada no nucleo");
    }
}
