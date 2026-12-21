using System.Globalization;
using System.Xml.Linq;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Frente S11 da Onda Excelência Visual (ficha-inicializa-o remedida
/// contra a main 9cb9664 em especificacao-s11-inicializacao.md):
/// a página Inicialização fecha 17 itens — respiro/teto da casa,
/// eyebrow, caixa-sentença nos três botões gritados (ATUALIZAR,
/// RESTAURAR REMOVIDOS — par cruzado com Portas — e REMOVER),
/// hierarquia 14/12/12 na linha, hairline inferior + respiro 16 +
/// hover, pílula de estado com tom puro, estado vazio e estado de
/// erro desenhados, resultado em degrau 13 e nota de rodapé.
/// Guardas ancoradas por elemento nomeado e por fatia PageStartup:
/// compilam contra a main e falham por asserção sem a frente.
/// Fora da frente, nomeado: tile de ícone da entrada (#31, exige
/// extração de ícone = comportamento) e os débitos globais de tema
/// (#05/#12/#13/#15).
/// </summary>
public sealed class InicializacaoPaginaGuardTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2006/xaml";

    private static XDocument Janela() =>
        XDocument.Load(Path.Combine(Raiz, "MainWindow.xaml"));

    private static XElement Pagina() =>
        Janela().Descendants(Xaml + "ScrollViewer")
            .Single(e => e.Attribute(X + "Name")?.Value == "PageStartup");

    private static XElement PorNome(XContainer raiz, string nome) =>
        raiz.Descendants()
            .Single(e => e.Attribute(X + "Name")?.Value == nome);

    private static string Fonte(string rel) =>
        File.ReadAllText(Path.Combine(Raiz, rel)).Replace("\r\n", "\n");

    private static string CorpoVarredura()
    {
        string fonte = Fonte("MainWindow.Startup.cs");
        int inicio = fonte.IndexOf("private async Task ScanStartupAsync(", StringComparison.Ordinal);
        int fim = fonte.IndexOf("private void FocusStartupCheckBox", StringComparison.Ordinal);
        Assert.True(inicio >= 0 && fim > inicio, "corpo da varredura localizado");
        return fonte[inicio..fim];
    }

    // ---------- respiro, teto e eyebrow (#01/#02/#03) ----------

    [Fact]
    public void Pagina_RespiroETetoDaCasa()
    {
        var pilha = Pagina().Elements(Xaml + "StackPanel").Single();
        Assert.Equal("32,24,32,40", (string?)pilha.Attribute("Margin"));
        Assert.Equal("1280", (string?)pilha.Attribute("MaxWidth"));
        Assert.Equal("Center", (string?)pilha.Attribute("HorizontalAlignment"));
    }

    [Fact]
    public void Cabecalho_EyebrowAcimaDoH1()
    {
        var blocos = Pagina().Descendants(Xaml + "TextBlock").ToList();
        int eyebrow = blocos.FindIndex(b =>
            (string?)b.Attribute("Text") == "INICIALIZAÇÃO" &&
            ((string?)b.Attribute("Style") ?? "").Contains("Eyebrow", StringComparison.Ordinal));
        int h1 = blocos.FindIndex(b => (string?)b.Attribute("Text") == "Inicialização");
        Assert.True(eyebrow >= 0 && h1 > eyebrow,
            "o eyebrow INICIALIZAÇÃO precede o H1 da página");
    }

    // ---------- caixa-sentença (#09/#17/#29) ----------

    [Fact]
    public void BotaoAtualizar_CaixaSentencaSemPaddingLocal()
    {
        var botao = PorNome(Pagina(), "BtnStartupScan");
        Assert.Equal("Atualizar", (string?)botao.Attribute("Content"));
        Assert.Equal("Atualizar programas de inicialização",
            (string?)botao.Attribute("AutomationProperties.Name"));
        Assert.Null(botao.Attribute("Padding"));
    }

    [Fact]
    public void ParRestaurarRemovidos_CaixaSentencaNosDoisBotoes()
    {
        // Par cruzado Inicialização x Portas: a caixa dos dois botões
        // muda junta nesta frente (dívida registrada em
        // PortasVisualGuardTests e InicializacaoRefacaoGuardTests).
        var janela = Janela();
        var daInicializacao = PorNome(janela, "BtnStartupRestore");
        Assert.Equal("Restaurar removidos", (string?)daInicializacao.Attribute("Content"));
        Assert.Equal("Restaurar removidos da inicialização",
            (string?)daInicializacao.Attribute("AutomationProperties.Name"));
        Assert.Null(daInicializacao.Attribute("Padding"));
        var dasPortas = PorNome(janela, "BtnMakerRestore");
        Assert.Equal("Restaurar removidos", (string?)dasPortas.Attribute("Content"));
        Assert.Equal("Restaurar removidos do RESET MAKER",
            (string?)dasPortas.Attribute("AutomationProperties.Name"));
        Assert.Null(dasPortas.Attribute("Padding"));
    }

    [Fact]
    public void BotaoRemoverDaLinha_CaixaSentencaSemPaddingLocal()
    {
        var botao = Pagina().Descendants(Xaml + "Button")
            .Single(b => (string?)b.Attribute("Tag") == "{Binding}");
        Assert.Equal("Remover", (string?)botao.Attribute("Content"));
        Assert.Null(botao.Attribute("Padding"));
        string? nome = (string?)botao.Attribute("AutomationProperties.Name");
        Assert.Contains("Remover {0} da inicialização", nome, StringComparison.Ordinal);
    }

    // ---------- parágrafo, hierarquia e resultado (#18/#24/#25/#34) ----------

    [Fact]
    public void ParagrafoExplicativo_Degrau13ECitaRemoverEmCaixaSentenca()
    {
        var paragrafo = PorNome(Pagina(), "StartupIntroNote");
        Assert.Equal("13", (string?)paragrafo.Attribute("FontSize"));
        Assert.Contains("Remover apaga a entrada", paragrafo.Value, StringComparison.Ordinal);
        Assert.DoesNotContain("REMOVER apaga", paragrafo.Value, StringComparison.Ordinal);
    }

    [Fact]
    public void Linha_HierarquiaSecundariaEm12()
    {
        var detalhe = PorNome(Pagina(), "StartupDetailText");
        Assert.Equal("{Binding Detail}", (string?)detalhe.Attribute("Text"));
        Assert.Equal("12", (string?)detalhe.Attribute("FontSize"));
        var nomeCru = PorNome(Pagina(), "StartupSecondaryText");
        Assert.Equal("{Binding SecondaryName}", (string?)nomeCru.Attribute("Text"));
        Assert.Equal("12", (string?)nomeCru.Attribute("FontSize"));
    }

    [Fact]
    public void Resultado_Degrau13NaCorDeApoio()
    {
        var resultado = PorNome(Pagina(), "StartupResult");
        Assert.Equal("13", (string?)resultado.Attribute("FontSize"));
        Assert.Contains("Faint", (string?)resultado.Attribute("Foreground"), StringComparison.Ordinal);
    }

    // ---------- linha: hairline, respiro, hover (#19/#20/#30) ----------

    [Fact]
    public void Linha_HairlineInferiorRespiro16EHover()
    {
        var pagina = Pagina();
        var caixa = pagina.Descendants(Xaml + "CheckBox").Single();
        var borda = caixa.Ancestors(Xaml + "Border").First();
        Assert.Equal("0,0,0,1", (string?)borda.Attribute("BorderThickness"));
        Assert.Equal("0,16", (string?)borda.Attribute("Padding"));
        string estilo = borda.Element(Xaml + "Border.Style")?.ToString() ?? "";
        Assert.Contains("IsMouseOver", estilo, StringComparison.Ordinal);
        Assert.Contains("GlassSurface1", estilo, StringComparison.Ordinal);
    }

    // ---------- pílula de estado (#28) ----------

    [Fact]
    public void Linha_PilulaDeEstadoNoLugarDoTextoSolto()
    {
        string texto = Pagina().ToString();
        Assert.Contains("Converter={StaticResource StartupStateTone}", texto, StringComparison.Ordinal);
        Assert.Contains("StatePillText", texto, StringComparison.Ordinal);
        Assert.Contains("{Binding State}", texto, StringComparison.Ordinal);
        // O texto de estado solto em negrito e a reserva fixa de 150
        // do título somem: a pílula tem largura variável e o título
        // ganha a coluna estrela do Grid.
        Assert.DoesNotContain("Text=\"{Binding State}\" FontSize=\"14\"", texto, StringComparison.Ordinal);
        Assert.DoesNotContain("0,0,150,0", texto, StringComparison.Ordinal);
        var titulo = Pagina().Descendants(Xaml + "TextBlock")
            .Single(b => (string?)b.Attribute("Text") == "{Binding FriendlyName}");
        var grade = titulo.Parent;
        Assert.NotNull(grade);
        // Colunas NA ORDEM da especificação (rodada 2, veto 1001 D1):
        // título na estrela, pílula na Auto — invertidas, a pílula
        // longa espreme o título e a guarda precisa nascer vermelha.
        var colunas = grade!.Elements(Xaml + "Grid.ColumnDefinitions")
            .Single().Elements(Xaml + "ColumnDefinition").ToList();
        Assert.Equal(2, colunas.Count);
        Assert.Equal("*", (string?)colunas[0].Attribute("Width"));
        Assert.Equal("Auto", (string?)colunas[1].Attribute("Width"));
        // A pílula mora na coluna Auto, sobre o estilo StatePill da
        // casa, com ponto StatePillDot e os três gatilhos de tom —
        // presença solta do conversor não basta (veto 1001 D1).
        var pilula = grade.Elements(Xaml + "Border")
            .Single(e => (string?)e.Attribute("Grid.Column") == "1");
        string pilulaTexto = pilula.ToString();
        Assert.Contains("BasedOn=\"{StaticResource StatePill}\"", pilulaTexto, StringComparison.Ordinal);
        Assert.Contains("BasedOn=\"{StaticResource StatePillDot}\"", pilulaTexto, StringComparison.Ordinal);
        Assert.Contains("StatePillText", pilulaTexto, StringComparison.Ordinal);
        foreach (string tom in new[] { "Error", "Warn", "Ok" })
            Assert.Contains($"Value=\"{tom}\"", pilulaTexto, StringComparison.Ordinal);
        foreach (string tinta in new[] { "PillErrorSoft", "PillWarnSoft", "PillOkSoft" })
            Assert.Contains(tinta, pilulaTexto, StringComparison.Ordinal);
    }

    [Fact]
    public void ConversorDaPilula_RegistradoNosRecursosDaJanela()
    {
        // Ancorado em Window.Resources (rodada 2, veto 1001 D4):
        // presença solta na janela inteira não prova o registro.
        var janela = Janela();
        var recursos = janela.Root!.Descendants(Xaml + "Window.Resources").Single();
        var conversor = recursos.Descendants()
            .Single(e => e.Name.LocalName == "StartupStateToneConverter");
        Assert.Equal("StartupStateTone", (string?)conversor.Attribute(X + "Key"));
    }

    [Theory]
    [InlineData("ATIVADO", StartupStateTone.Ok)]
    [InlineData("DESATIVADO", StartupStateTone.Neutral)]
    [InlineData("NÃO LIDO", StartupStateTone.Warn)]
    [InlineData("ILEGÍVEL", StartupStateTone.Warn)]
    [InlineData("ARQUIVO NÃO EXISTE", StartupStateTone.Error)]
    [InlineData("qualquer outro", StartupStateTone.Neutral)]
    [InlineData(null, StartupStateTone.Neutral)]
    [InlineData("", StartupStateTone.Neutral)]
    public void StateTone_MapaFechadoDosCincoEstados(string? state, StartupStateTone expected) =>
        Assert.Equal(expected, StartupPresentation.StateTone(state));

    [Fact]
    public void StateTone_NomeEConversor()
    {
        Assert.Equal("Warn", StartupPresentation.ToneName(StartupStateTone.Warn));
        var conversor = new StartupStateToneConverter();
        Assert.Equal("Ok", conversor.Convert(
            "ATIVADO", typeof(string), null!, CultureInfo.InvariantCulture));
        Assert.Equal("Neutral", conversor.Convert(
            null!, typeof(string), null!, CultureInfo.InvariantCulture));
    }

    // ---------- estados desenhados e rodapé (#32/#33/#35) ----------

    [Fact]
    public void EstadoVazio_DesenhadoNasceRecolhido()
    {
        var vazio = PorNome(Pagina(), "StartupEmptyState");
        Assert.Equal("Collapsed", (string?)vazio.Attribute("Visibility"));
        Assert.Contains("PillNeutralSoft", (string?)vazio.Attribute("Background"), StringComparison.Ordinal);
        Assert.Contains(vazio.Descendants(Xaml + "TextBlock"),
            b => (string?)b.Attribute("Text") == "Nenhum programa na inicialização");
    }

    [Fact]
    public void EstadoErro_DesenhadoNasceRecolhido()
    {
        var erro = PorNome(Pagina(), "StartupErrorState");
        Assert.Equal("Collapsed", (string?)erro.Attribute("Visibility"));
        Assert.Contains("PillErrorSoft", (string?)erro.Attribute("Background"), StringComparison.Ordinal);
        // Texto da caixa com a tinta de erro da casa (observação D1
        // do Auditor 13): sem ela, a caixa lê neutra e a guarda
        // precisa nascer vermelha.
        var textoErro = PorNome(erro, "StartupErrorText");
        Assert.Contains("DangerText", (string?)textoErro.Attribute("Foreground"), StringComparison.Ordinal);
        Assert.Equal("13", (string?)textoErro.Attribute("FontSize"));
    }

    [Fact]
    public void NotaDeRodape_Degrau12FechandoAPagina()
    {
        var nota = PorNome(Pagina(), "StartupFootNote");
        Assert.Equal("12", (string?)nota.Attribute("FontSize"));
        Assert.Equal(
            "Desativar não desinstala: o programa continua no PC, só não abre junto com o Windows.",
            (string?)nota.Attribute("Text"));
    }

    [Fact]
    public void Ligacao_VazioEErroNaVarreduraNosPontosAncorados()
    {
        string corpo = CorpoVarredura();
        // Vazio: ligado no MESMO ponto do resumo honesto, depois dele
        // (a ordem List -> atribuições -> Summary é da guarda da P0c
        // e não muda); só lista vazia SEM falha de fonte é vazio.
        int resumo = corpo.IndexOf(
            "StartupPresentation.Summary(list.Count, on, stateUnread, failedSources)",
            StringComparison.Ordinal);
        int vazio = corpo.IndexOf(
            "StartupEmptyState.Visibility = list.Count == 0 && failedSources.Count == 0",
            StringComparison.Ordinal);
        Assert.True(resumo >= 0 && vazio > resumo,
            "o bloco de vazio liga depois do resumo, na varredura de sucesso");
        // O ramo do ternário também é vigiado (rodada 2, veto 1001
        // D2): condição certa com Visible/Collapsed trocados — ou o
        // bloco sempre visível — precisa nascer vermelho.
        int ramo = corpo.IndexOf(
            "? Visibility.Visible : Visibility.Collapsed;", StringComparison.Ordinal);
        Assert.True(ramo > vazio, "o ternário do vazio mostra e recolhe nos ramos certos");
        // Sucesso recolhe a caixa de erro; o catch a mostra DEPOIS do
        // log da falha (a guarda de geração do catch segue antes).
        int recolhe = corpo.IndexOf(
            "StartupErrorState.Visibility = Visibility.Collapsed", StringComparison.Ordinal);
        Assert.True(recolhe > resumo, "o sucesso recolhe a caixa de erro");
        int logFalha = corpo.IndexOf(
            "Falha ao listar programas de inicialização.", StringComparison.Ordinal);
        int mostra = corpo.IndexOf(
            "StartupErrorState.Visibility = Visibility.Visible", StringComparison.Ordinal);
        Assert.True(logFalha >= 0 && mostra > logFalha,
            "a caixa de erro aparece no catch, depois do log da falha");
        // A caixa mostra A MENSAGEM da falha, copiada do resultado
        // depois do log, e o vazio é recolhido no catch (veto 1001
        // D2 + observação D3 do Auditor 13): caixa visível e vazia,
        // ou vazio falando junto da falha, nasce vermelho.
        int copia = corpo.IndexOf(
            "StartupErrorText.Text = StartupResult.Text", StringComparison.Ordinal);
        Assert.True(copia > logFalha && mostra > copia,
            "a mensagem da falha é copiada para a caixa depois do log");
        int recolheVazio = corpo.IndexOf(
            "StartupEmptyState.Visibility = Visibility.Collapsed", StringComparison.Ordinal);
        Assert.True(recolheVazio > logFalha,
            "o catch recolhe o bloco de vazio");
    }
}
