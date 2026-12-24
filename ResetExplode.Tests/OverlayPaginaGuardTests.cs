using System.Globalization;
using System.Xml.Linq;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Guardas da frente S1 (Onda Excelência Visual, ficha-overlay.md) —
/// página de configuração do Overlay em MainWindow.xaml, medida contra
/// a pele Mac congelada e a fundação da Frente 0 (PR #1259/#1261):
/// respiro 1280 centrado, eyebrow JOGOS, cartão-mestre em linha de
/// ajuste com SettingsSwitch à direita (sem a margem mágica de 46px),
/// atalho como chip kbd, segmentados Posição/Tamanho no trilho único
/// SegTrack/SegItem, presets em caixa-sentença herdando o secundário,
/// grade "O que mostrar" com hairline entre os 6 grupos e resumo
/// "N de 26 ligados", status da detecção na pílula única com ponto/cor.
///
/// Divergências nomeadas (não são PASSA e não entram nestas guardas):
/// P7/P8 (borda 8% e filete inset do cartão) — a página segue em
/// GlassCard porque a guarda pré-existente
/// AccessibilityTests.PaginasInternas_CartoesDeVidroSemCartaoFosco
/// exige GlassCard por página; adotar o CardFrame da Frente 0 pede
/// decisão da coordenação sobre aquela guarda, fora desta frente.
/// P17 (letter-spacing dos rótulos) — limite de plataforma, débito de
/// precisão. P22 (sombra do item selecionado do segmentado) — o
/// SegItem da Frente 0 não traz a sombra da referência. P29 (prévia
/// do overlay) — bloqueio de mockup do CEO, fora da frente.
/// P15: o chip kbd usa Mono 14 (o rodapé do Ctrl+K da casa), não os
/// 11px da ficha — piso de leitura da casa (nenhum FontSize &lt; 12);
/// divergência nomeada, NÃO é PASSA na régua binária da ficha.
/// P26: a grade segue em cartão único (a referência pede 1 assunto
/// por cartão) — divergência nomeada, NÃO fechada; esta frente fecha
/// o agrupamento/respiro (P27) dentro do cartão único.
/// Correção pós-veto do Fiscal 1001 na #1262 (F2): a filiação direta
/// dos RadioButton aos painéis nomeados é amarrada estruturalmente
/// (XDocument), não só por Contains/Split.
/// </summary>
public sealed class OverlayPaginaGuardTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static string Pagina()
    {
        string xaml = File.ReadAllText(Path.Combine(Raiz, "MainWindow.xaml"));
        int ini = xaml.IndexOf("x:Name=\"PageOverlay\"", StringComparison.Ordinal);
        int fim = xaml.IndexOf("x:Name=\"PageBench\"", StringComparison.Ordinal);
        Assert.True(ini >= 0 && fim > ini, "fatia da página Overlay localizada");
        return xaml[ini..fim];
    }

    private static string OverlayCs() =>
        File.ReadAllText(Path.Combine(Raiz, "MainWindow.Overlay.cs"));

    private static string Bloco(string texto, string marcador, int tamanho = 600)
    {
        int i = texto.IndexOf(marcador, StringComparison.Ordinal);
        Assert.True(i >= 0, marcador);
        return texto[i..Math.Min(texto.Length, i + tamanho)];
    }

    [Fact]
    public void Respiro_MaxWidth1280Centrado_NoPadraoDaGramatica()
    {
        string pg = Pagina();
        Assert.Contains("MaxWidth=\"1280\"", pg, StringComparison.Ordinal);
        Assert.Contains("Margin=\"32,24,32,40\"", pg, StringComparison.Ordinal);
        Assert.Contains("HorizontalAlignment=\"Center\"", pg, StringComparison.Ordinal);
        Assert.DoesNotContain("Margin=\"36,30,36,30\"", pg, StringComparison.Ordinal);
    }

    [Fact]
    public void Eyebrow_Jogos_AbreaPaginaAntesDoTitulo()
    {
        string pg = Pagina();
        int eyebrow = pg.IndexOf("Text=\"JOGOS\" Style=\"{StaticResource Eyebrow}\"",
            StringComparison.Ordinal);
        int titulo = pg.IndexOf("Text=\"Overlay\" Style=\"{StaticResource H1}\"",
            StringComparison.Ordinal);
        Assert.True(eyebrow >= 0 && titulo > eyebrow,
            "eyebrow JOGOS (padrão das páginas-irmãs de Jogos) antes do H1");
    }

    [Fact]
    public void Cartoes_EspacoEntreEles24()
    {
        string pg = Pagina();
        Assert.DoesNotContain("Margin=\"0,0,0,14\"", pg, StringComparison.Ordinal);
        int espacos = pg.Split(new[] { "Margin=\"0,0,0,24\"" },
            StringSplitOptions.None).Length - 1;
        Assert.True(espacos >= 3, "os três primeiros cartões respiram 24");
    }

    [Fact]
    public void CartaoMestre_LinhaDeAjuste_SwitchADireitaSemMargemMagica()
    {
        string pg = Pagina();
        string chk = Bloco(pg, "x:Name=\"ChkOverlay\"");
        Assert.Contains("Style=\"{StaticResource SettingsSwitch}\"", chk, StringComparison.Ordinal);
        Assert.Contains("Grid.Column=\"1\"", chk, StringComparison.Ordinal);
        Assert.Contains("AutomationProperties.Name=\"Mostrar overlay\"", chk, StringComparison.Ordinal);
        // Content presente (sem ContentPresenter no SettingsSwitch, nada
        // aparece): é o padrão das linhas de Ajustes e o que a guarda de
        // acessibilidade ControlesDeLinha usa para distinguir o
        // interruptor nomeado do controle de linha ligado por Binding.
        Assert.Contains("Content=\"Mostrar overlay\"", chk, StringComparison.Ordinal);
        Assert.Contains("Checked=\"ChkOverlay_Changed\"", chk, StringComparison.Ordinal);
        Assert.DoesNotContain("FontSize=\"15\"", pg, StringComparison.Ordinal);
        Assert.DoesNotContain("46,6,0,0", pg, StringComparison.Ordinal);
        Assert.Contains("Text=\"Mostrar overlay\" Style=\"{StaticResource CardTitle}\"",
            pg, StringComparison.Ordinal);
    }

    [Fact]
    public void AtalhoGlobal_ChipKbd()
    {
        string pg = Pagina();
        Assert.Contains("CornerRadius=\"{StaticResource RadiusPeca6}\"", pg, StringComparison.Ordinal); // MF-PELE-CONSUMO-TOKENS: mesmo raio 6, pelo recurso RadiusPeca6
        string chip = Bloco(pg, "Text=\"Ctrl + Shift + O\"");
        Assert.Contains("FontFamily=\"{StaticResource Mono}\"", chip, StringComparison.Ordinal);
        Assert.Contains("liga e desliga, inclusive dentro do jogo.", pg, StringComparison.Ordinal);
    }

    [Fact]
    public void Segmentados_TrilhoUnicoSegTrackSegItem()
    {
        string pg = Pagina();
        int trilhos = pg.Split(new[] { "{StaticResource SegTrack}" },
            StringSplitOptions.None).Length - 1;
        int itens = pg.Split(new[] { "{StaticResource SegItem}" },
            StringSplitOptions.None).Length - 1;
        Assert.Equal(2, trilhos);
        Assert.Equal(7, itens);
        Assert.DoesNotContain("{StaticResource Chip}", pg, StringComparison.Ordinal);
        // Os RadioButton seguem filhos diretos dos painéis nomeados:
        // CheckedTag e a reaplicação de preferências leem
        // OvCornerPanel/OvScalePanel.Children.OfType<RadioButton>().
        Assert.Contains("x:Name=\"OvCornerPanel\"", pg, StringComparison.Ordinal);
        Assert.Contains("x:Name=\"OvScalePanel\"", pg, StringComparison.Ordinal);
        Assert.Equal(4, pg.Split(new[] { "GroupName=\"OvCorner\"" },
            StringSplitOptions.None).Length - 1);
        Assert.Equal(3, pg.Split(new[] { "GroupName=\"OvScale\"" },
            StringSplitOptions.None).Length - 1);
        Assert.Contains("Tag=\"TL\"", pg, StringComparison.Ordinal);
        Assert.Contains("Tag=\"1.3\"", pg, StringComparison.Ordinal);
        Assert.Contains("Checked=\"OvOption_Changed\"", pg, StringComparison.Ordinal);
    }

    [Fact]
    public void Segmentados_RadioButtonsFilhosDiretosDosPaineisNoTrilho()
    {
        // Amarra estrutural (correção F2 do Fiscal 1001 na #1262): não
        // basta o texto existir — o painel nomeado precisa ser o pai
        // direto dos RadioButton (Children.OfType<RadioButton>() no
        // code-behind depende disso) e o pai do painel precisa ser o
        // Border do trilho SegTrack.
        XNamespace wpf = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
        XNamespace x = "http://schemas.microsoft.com/winfx/2006/xaml";
        var doc = XDocument.Load(Path.Combine(Raiz, "MainWindow.xaml"));
        foreach (var (painel, grupo, esperado) in new[]
        {
            ("OvCornerPanel", "OvCorner", 4),
            ("OvScalePanel", "OvScale", 3),
        })
        {
            var panel = doc.Descendants(wpf + "WrapPanel") // Rodízio 2026-12-23 (defeito 1): hospedeiro quebrável
                .Single(e => e.Attribute(x + "Name")?.Value == painel);
            var radios = panel.Elements(wpf + "RadioButton").ToList();
            Assert.Equal(esperado, radios.Count);
            Assert.All(radios, r =>
                Assert.Equal(grupo, r.Attribute("GroupName")?.Value));
            var trilho = panel.Parent;
            Assert.NotNull(trilho);
            Assert.Equal(wpf + "Border", trilho!.Name);
            Assert.Equal("{StaticResource SegTrack}",
                trilho.Attribute("Style")?.Value);
        }
    }

    [Fact]
    public void Presets_CaixaSentenca_HerdandoOSecundario()
    {
        string pg = Pagina();
        Assert.Contains("Content=\"Só fps\"", pg, StringComparison.Ordinal);
        Assert.Contains("Content=\"Padrão\"", pg, StringComparison.Ordinal);
        Assert.Contains("Content=\"Tudo\"", pg, StringComparison.Ordinal);
        Assert.DoesNotContain("SÓ FPS", pg, StringComparison.Ordinal);
        Assert.DoesNotContain("PADRÃO", pg, StringComparison.Ordinal);
        Assert.DoesNotContain("Content=\"TUDO\"", pg, StringComparison.Ordinal);
        Assert.DoesNotContain("Padding=\"10,4\"", pg, StringComparison.Ordinal);
        Assert.Equal(3, pg.Split(new[] { "Click=\"OvPreset_Click\"" },
            StringSplitOptions.None).Length - 1);
    }

    [Fact]
    public void Grade_ResumoNaPagina_EFuncaoPuraContada()
    {
        string pg = Pagina();
        Assert.Contains("x:Name=\"OvSummary\"", pg, StringComparison.Ordinal);
        string codigo = OverlayCs();
        Assert.Contains("OvSummary.Text = OverlayLines.SelectionSummary(OvShow)",
            codigo, StringComparison.Ordinal);
        Assert.Equal("0 de 26 ligados",
            OverlayLines.SelectionSummary(new HashSet<string>()));
        Assert.Equal("26 de 26 ligados",
            OverlayLines.SelectionSummary(
                OverlayMetrics.All.Select(m => m.Key).ToHashSet()));
        Assert.Equal("15 de 26 ligados",
            OverlayLines.SelectionSummary(OverlayMetrics.Defaults()));
        Assert.Equal("1 de 26 ligado",
            OverlayLines.SelectionSummary(new HashSet<string> { "fps" }));
        // Chave fora do catálogo não infla a contagem.
        Assert.Equal("1 de 26 ligado",
            OverlayLines.SelectionSummary(
                new HashSet<string> { "fps", "chave-inexistente" }));
    }

    [Fact]
    public void Grade_GruposSeparadosPorHairline()
    {
        string codigo = OverlayCs();
        Assert.Contains("Height = 1", codigo, StringComparison.Ordinal);
        Assert.Contains("FindResource(\"Line\")", codigo, StringComparison.Ordinal);
        // Nomes acessíveis dos 26 interruptores seguem os da casa.
        Assert.Contains("OverlayMetrics.AccessibleName(m)", codigo, StringComparison.Ordinal);
        Assert.Contains("x:Name=\"OvItemsPanel\"", Pagina(), StringComparison.Ordinal);
    }

    [Fact]
    public void ParagrafoDaGrade_13MutedNomeado()
    {
        string pg = Pagina();
        string intro = Bloco(pg, "x:Name=\"OvItemsIntro\"");
        Assert.Contains("FontSize=\"13\"", intro, StringComparison.Ordinal);
        Assert.Contains("Foreground=\"{DynamicResource Muted}\"", intro, StringComparison.Ordinal);
        Assert.DoesNotContain("Foreground=\"{DynamicResource Faint}\"", pg, StringComparison.Ordinal);
    }

    [Fact]
    public void StatusDaDeteccao_PilulaUnicaComPontoECor()
    {
        string pg = Pagina();
        Assert.Contains("x:Name=\"OvStatusPill\"", pg, StringComparison.Ordinal);
        Assert.Contains("Style=\"{StaticResource StatePillNeutral}\"", pg, StringComparison.Ordinal);
        Assert.Contains("x:Name=\"OvStatusDot\"", pg, StringComparison.Ordinal);
        Assert.Contains("Style=\"{StaticResource StatePillDotNeutral}\"", pg, StringComparison.Ordinal);
        string status = Bloco(pg, "x:Name=\"OvStatus\"");
        Assert.Contains("Style=\"{StaticResource StatePillText}\"", status, StringComparison.Ordinal);
    }

    [Fact]
    public void StatusDaDeteccao_ClassificacaoPuraTresEstados()
    {
        Assert.Equal(ShellPresentation.OverlayStatusKind.Error,
            ShellPresentation.OverlayStatusKindFor("falha ETW", null, null, null));
        Assert.Equal(ShellPresentation.OverlayStatusKind.Active,
            ShellPresentation.OverlayStatusKindFor(null, "jogo.exe", 120, 8.3));
        Assert.Equal(ShellPresentation.OverlayStatusKind.Waiting,
            ShellPresentation.OverlayStatusKindFor(null, null, null, null));
        // FPS zero/sem leitura não é "ativa": mesma régua do texto.
        Assert.Equal(ShellPresentation.OverlayStatusKind.Waiting,
            ShellPresentation.OverlayStatusKindFor(null, "jogo.exe", 0, 8.3));
        // Erro tem precedência sobre leitura, como no texto atual.
        Assert.Equal(ShellPresentation.OverlayStatusKind.Error,
            ShellPresentation.OverlayStatusKindFor("falha ETW", "jogo.exe", 120, 8.3));
    }

    [Fact]
    public void StatusDaDeteccao_JanelaAtribuiPilulaPeloTipo()
    {
        string janela = File.ReadAllText(Path.Combine(Raiz, "MainWindow.xaml.cs"));
        int i = janela.IndexOf("private void UpdateOverlayStatus", StringComparison.Ordinal);
        Assert.True(i >= 0);
        string metodo = janela[i..(i + 1200)];
        Assert.Contains("OverlayStatusKindFor", metodo, StringComparison.Ordinal);
        Assert.Contains("OvStatusPill.Style", metodo, StringComparison.Ordinal);
        Assert.Contains("OvStatusDot.Style", metodo, StringComparison.Ordinal);
        // O texto segue vindo da função de texto de sempre (P32 PASSA).
        Assert.Contains("ShellPresentation.OverlayStatus(", metodo, StringComparison.Ordinal);
    }

    [Fact]
    public void PisoDeFonte_NenhumLiteralAbaixoDe12NaPagina()
    {
        string pg = Pagina();
        int idx = 0;
        while ((idx = pg.IndexOf("FontSize=\"", idx, StringComparison.Ordinal)) >= 0)
        {
            int ini = idx + "FontSize=\"".Length;
            int fim = pg.IndexOf('"', ini);
            double valor = double.Parse(pg[ini..fim], CultureInfo.InvariantCulture);
            Assert.True(valor >= 12, $"FontSize {valor} na página Overlay");
            idx = fim;
        }
    }
}
