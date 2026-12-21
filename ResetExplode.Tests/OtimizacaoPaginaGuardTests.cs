using System.Xml.Linq;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Frente S6 (fila D4, ficha-otimiza-o remedida em
/// especificacao-s6-otimizacao.md): a PageOptimize recebe a fundação
/// que as irmãs S1–S5 já ganharam — teto de largura da casa, herói
/// sem cabeçalho duplicado nem título interno extra, barra de 6px,
/// primário na régua, pílulas de estado de verdade (StatePill com
/// ponto e tom), aviso "só leitura" uma única vez, estado vazio
/// desenhado do resultado, marcação quadrada nos programas,
/// interruptor SettingsSwitch à direita nos ajustes e selos
/// separados sem pílula fantasma. Guardas ancoradas no elemento
/// nomeado (molde do Fiscal 1001 nas S4/S5): asserção solta na fatia
/// inteira não basta. Os itens de ordem/nomes das checagens e de
/// nomes amigáveis são da Frente P (#1263) e ficam fora daqui.
/// </summary>
public sealed class OtimizacaoPaginaGuardTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2006/xaml";

    private static XElement Pagina()
    {
        var janela = XDocument.Load(Path.Combine(Raiz, "MainWindow.xaml"));
        return janela.Descendants(Xaml + "ScrollViewer")
            .Single(e => e.Attribute(X + "Name")?.Value == "PageOptimize");
    }

    private static XElement PorNome(XElement raiz, string nome) =>
        raiz.Descendants().Single(e => e.Attribute(X + "Name")?.Value == nome);

    private static string Estilo(XElement e) => e.Attribute("Style")?.Value ?? "";

    [Fact]
    public void Pagina_TetoDeLarguraRespiroEPaddingDaCasa()
    {
        var conteudo = Pagina().Element(Xaml + "StackPanel")!;
        Assert.Equal("32,24,32,40", conteudo.Attribute("Margin")?.Value);
        Assert.Equal("1280", conteudo.Attribute("MaxWidth")?.Value);
        Assert.Equal("Center", conteudo.Attribute("HorizontalAlignment")?.Value);
        // Sem cabeçalho de página duplicado acima do herói (item 4):
        // nenhum H1 vive dentro da PageOptimize.
        Assert.DoesNotContain(Pagina().Descendants(),
            e => Estilo(e).Contains("H1"));
    }

    [Fact]
    public void Heroi_FundoHeroPadding32SemTituloInternoExtra()
    {
        var heroi = PorNome(Pagina(), "OptHeroCard");
        Assert.Equal("32", heroi.Attribute("Padding")?.Value);
        Assert.Contains("CardHero", heroi.Attribute("Background")?.Value ?? "");
        // O título interno "Limpeza de memória" (H2) competia com a
        // headline de estado: nenhum H2 dentro do herói (item 8).
        Assert.DoesNotContain(heroi.Descendants(),
            e => Estilo(e).Contains("H2"));
    }

    [Fact]
    public void Heroi_HeadlineEm700BarraDe6pxRaio999SemLinhaDe28()
    {
        var pagina = Pagina();
        var headline = PorNome(pagina, "OptRamHeadline");
        Assert.Equal("Bold", headline.Attribute("FontWeight")?.Value);
        // A linha extra de números em 28px sobre a barra some (item 10):
        // nenhum FontSize 28 na página e o OptRamText é texto de 15px.
        Assert.DoesNotContain(pagina.Descendants(),
            e => e.Attribute("FontSize")?.Value == "28");
        var ram = PorNome(pagina, "OptRamText");
        Assert.Equal("15", ram.Attribute("FontSize")?.Value);
        // Barra do herói: 6px e raio 999 no Border nomeado (item 11).
        var barra = PorNome(pagina, "OptRamBarBorder");
        Assert.Equal("6", barra.Attribute("Height")?.Value);
        Assert.Equal("999", barra.Attribute("CornerRadius")?.Value);
    }

    [Fact]
    public void Primario_NaReguaDaCasaSemTamanhoLocal()
    {
        var primario = PorNome(Pagina(), "BtnOptimize");
        Assert.Null(primario.Attribute("FontSize"));
        Assert.Null(primario.Attribute("Padding"));
        Assert.Contains("PrimaryButton", Estilo(primario));
    }

    [Fact]
    public void Pilulas_HeroiEPerfil_SaoStatePillComPontoETextoDe12()
    {
        var pagina = Pagina();
        var pilulaHeroi = PorNome(pagina, "OptHeroPill");
        Assert.Contains("StatePill", Estilo(pilulaHeroi));
        Assert.Contains(pilulaHeroi.Descendants(),
            e => Estilo(e).Contains("StatePillDot"));
        var textoHeroi = PorNome(pagina, "OptHeroPillText");
        Assert.Contains("StatePillText", Estilo(textoHeroi));
        Assert.Equal("Pronto para otimizar", textoHeroi.Attribute("Text")?.Value);

        var pilulaPerfil = PorNome(pagina, "OptProfilePillBorder");
        Assert.Contains("StatePill", Estilo(pilulaPerfil));
        Assert.Contains(pilulaPerfil.Descendants(),
            e => Estilo(e).Contains("StatePillDot"));
        var textoPerfil = PorNome(pagina, "OptProfilePill");
        Assert.Contains("StatePillText", Estilo(textoPerfil));
    }

    [Fact]
    public void Checagens_AvisoSoLeituraUmaUnicaVez()
    {
        string fatia = Pagina().ToString();
        int vezes = fatia.Split("SÓ LEITURA").Length - 1;
        Assert.Equal(1, vezes);
        // A caixa repetida "(SÓ LEITURA) — nada é alterado…" some:
        // nenhum texto da página carrega esse começo de frase.
        Assert.DoesNotContain(Pagina().Descendants(Xaml + "TextBlock"),
            e => (e.Attribute("Text")?.Value ?? "").StartsWith("(SÓ LEITURA)", StringComparison.Ordinal));
    }

    // Um DataTrigger ancorado: Binding no StateText, Value = estado,
    // e o Setter filho com a propriedade e o valor esperados. Trocar
    // os tons entre OK e Atenção derruba estas asserções (D1/1001).
    private static void AssertTrigger(XElement estilo, string estado,
        string propriedade, string valor)
    {
        var gatilhos = estilo.Descendants()
            .Where(e => e.Name.LocalName == "DataTrigger" &&
                        (e.Attribute("Binding")?.Value.Contains("StateText") ?? false) &&
                        e.Attribute("Value")?.Value == estado)
            .ToList();
        Assert.NotEmpty(gatilhos);
        Assert.Contains(gatilhos.SelectMany(g => g.Elements()), setter =>
            setter.Name.LocalName == "Setter" &&
            setter.Attribute("Property")?.Value == propriedade &&
            (setter.Attribute("Value")?.Value.Contains(valor) ?? false));
    }

    private static XElement EstiloLocal(XElement elemento) =>
        elemento.Elements().Single(e => e.Name.LocalName == elemento.Name.LocalName + ".Style")
            .Elements().Single(e => e.Name.LocalName == "Style");

    [Fact]
    public void Checagens_PilulaDaLinha_TemTomPorEstadoComPonto()
    {
        var lista = PorNome(Pagina(), "OptChecksList");
        // A pílula da linha: Border com CornerRadius RadiusPill dentro
        // do template; fundo, ponto e texto têm estilo local com
        // DataTrigger pareado por estado (OK verde, Atenção âmbar,
        // padrão neutro) — mutação que troca os tons fica vermelha.
        var pilula = lista.Descendants(Xaml + "Border")
            .Single(b => (b.Attribute("CornerRadius")?.Value.Contains("RadiusPill") ?? false) &&
                         b.Descendants().Any(e => e.Name.LocalName == "Border.Style"));
        var estiloFundo = EstiloLocal(pilula);
        Assert.Equal("{DynamicResource PillNeutralSoft}",
            estiloFundo.Elements().Single(e => e.Name.LocalName == "Setter" &&
                e.Attribute("Property")?.Value == "Background").Attribute("Value")?.Value);
        AssertTrigger(estiloFundo, "OK", "Background", "PillOkSoft");
        AssertTrigger(estiloFundo, "Atenção", "Background", "PillWarnSoft");

        var ponto = pilula.Descendants(Xaml + "Border")
            .Single(b => b.Elements().Any(e => e.Name.LocalName == "Border.Style"));
        var estiloPonto = EstiloLocal(ponto);
        AssertTrigger(estiloPonto, "OK", "Background", "Success");
        AssertTrigger(estiloPonto, "Atenção", "Background", "Warning");

        var texto = pilula.Descendants(Xaml + "TextBlock")
            .Single(t => (t.Attribute("Text")?.Value.Contains("StateText") ?? false));
        var estiloTexto = EstiloLocal(texto);
        AssertTrigger(estiloTexto, "OK", "Foreground", "SuccessText");
        AssertTrigger(estiloTexto, "Atenção", "Foreground", "Warning");
    }

    [Fact]
    public void Resultado_EstadoVazioDesenhadoAntesDaLimpeza()
    {
        var pagina = Pagina();
        var vazio = PorNome(pagina, "OptResultEmpty");
        // Nasce visível (sem Visibility Collapsed): é o estado inicial
        // desenhado no lugar dos ±90px de vazio do item 14.
        Assert.Null(vazio.Attribute("Visibility"));
        Assert.Contains("três blocos", vazio.ToString());
    }

    [Fact]
    public void Heroi_MetaDaMaquinaTemElementoProprio()
    {
        var meta = PorNome(Pagina(), "OptHeroMeta");
        Assert.Equal("TextBlock", meta.Name.LocalName);
    }

    [Fact]
    public void Programas_MarcacaoEhQuadradaNaoInterruptor()
    {
        var lista = PorNome(Pagina(), "OptApps");
        var caixa = lista.Descendants(Xaml + "CheckBox").Single();
        Assert.Contains("SquareCheckBox", Estilo(caixa));
    }

    [Fact]
    public void Ajustes_InterruptorSettingsSwitchNaColunaDaDireita()
    {
        var lista = PorNome(Pagina(), "OptTweaks");
        var caixa = lista.Descendants(Xaml + "CheckBox").Single();
        Assert.Contains("SettingsSwitch", Estilo(caixa));
        Assert.Equal("1", caixa.Attribute("Grid.Column")?.Value);
    }

    [Fact]
    public void Ajustes_SelosSeparadosComVisibilidadePorCondicao_SemBadgeFundido()
    {
        var template = PorNome(Pagina(), "OptTweaks");
        // Pareamento ancorado (D2/1001): a pílula que mostra o texto
        // BadgeAdmin é a MESMA cuja Visibility liga em NeedsAdmin;
        // idem BadgeRestart/NeedsRestart. Trocar as visibilidades
        // entre as pílulas fica vermelho.
        foreach ((string textoSelo, string condicao) in new[]
                 { ("BadgeAdmin", "NeedsAdmin"), ("BadgeRestart", "NeedsRestart") })
        {
            var pilulaSelo = template.Descendants(Xaml + "Border").Single(b =>
                b.Descendants(Xaml + "TextBlock").Any(t =>
                    (t.Attribute("Text")?.Value.Contains(textoSelo) ?? false)));
            string vis = pilulaSelo.Attribute("Visibility")?.Value ?? "";
            Assert.Contains(condicao, vis);
            Assert.Contains("BoolVis", vis);
        }
        // O texto fundido antigo ("{Binding Badge}") não é mais o que
        // a linha desenha: sem ele, linha sem selo não desenha pílula.
        Assert.DoesNotContain("{Binding Badge}", template.ToString());
    }

    [Fact]
    public void Programas_StatusEhCaixaDesenhadaNomeada()
    {
        var caixa = PorNome(Pagina(), "OptAppsStatusBox");
        Assert.Equal("Border", caixa.Name.LocalName);
        Assert.Contains(caixa.Descendants(),
            e => e.Attribute(X + "Name")?.Value == "OptAppsStatus");
    }

    // ---------- fiação em MainWindow.xaml.cs (D3/1001) ----------
    // As guardas de XAML não veem a fiação: cada asserção abaixo lê o
    // trecho do método nomeado e afirma a atribuição dentro dele —
    // apagar ou inverter a fiação fora do método não é o alvo; dentro
    // dele, fica vermelho.

    private static string Metodo(string nome, string proximo)
    {
        string codigo = File.ReadAllText(Path.Combine(Raiz, "MainWindow.xaml.cs"));
        int ini = codigo.IndexOf(nome, StringComparison.Ordinal);
        Assert.True(ini >= 0, $"método {nome} não encontrado");
        int fim = codigo.IndexOf(proximo, ini, StringComparison.Ordinal);
        Assert.True(fim > ini, $"fim do método {nome} não encontrado");
        return codigo[ini..fim];
    }

    [Fact]
    public void Fiacao_PilulaDoPerfil_TrocaTomPorIsActive()
    {
        string m = Metodo("private void UpdatePlayProfileStatus()",
                          "private void BtnOptSeeApps_Click");
        Assert.Contains("PlayProfile.IsActive(_settings.PlayProfileSnapshot)", m);
        Assert.Contains("OptProfilePillBorder.Style", m);
        Assert.Contains("\"StatePillOk\"", m);
        Assert.Contains("\"StatePillNeutral\"", m);
        Assert.Contains("OptProfilePillDot.Style", m);
        Assert.Contains("\"StatePillDotOk\"", m);
        Assert.Contains("\"StatePillDotNeutral\"", m);
        // Pareamento ancorado (R1/1001, rodada 2): os ternários exatos
        // ligam ativo -> Ok e inativo -> Neutral; trocar os ramos de
        // qualquer um dos dois ternários fica vermelho.
        Assert.Contains("perfilAtivo ? \"StatePillOk\" : \"StatePillNeutral\"", m);
        Assert.Contains("perfilAtivo ? \"StatePillDotOk\" : \"StatePillDotNeutral\"", m);
    }

    [Fact]
    public void Fiacao_MetaDoHeroi_CpuCurtaGpuCurtaEUsoDeRam()
    {
        string m = Metodo("private void UpdateRamStatus()",
                          "private async Task RefreshAppsAsync()");
        int meta = m.IndexOf("OptHeroMeta.Text = OptimizePresentation.HeroMeta(", StringComparison.Ordinal);
        Assert.True(meta >= 0, "atribuição da meta do herói não encontrada");
        string chamada = m[meta..];
        int cpu = chamada.IndexOf("GameCatalog.ShortCpuName(_cpuName)", StringComparison.Ordinal);
        int gpu = chamada.IndexOf("GameCatalog.ShortGpuName(_gpuName)", StringComparison.Ordinal);
        Assert.True(cpu >= 0 && gpu > cpu,
            "HeroMeta deve receber ShortCpuName(_cpuName) antes de ShortGpuName(_gpuName)");
        Assert.Contains("ram.Text", chamada);
    }

    [Fact]
    public void Fiacao_VazioDoResultado_SomeQuandoOsBlocosChegam()
    {
        string m = Metodo("private async void BtnOptimize_Click",
                          "private bool _tweakBusy;");
        Assert.Contains("OptResultBlocks.ItemsSource = null;", m);
        Assert.Contains("OptResultEmpty.Visibility = Visibility.Visible;", m);
        int blocos = m.IndexOf("OptResultBlocks.ItemsSource = OptimizePresentation.ResultBlocks(", StringComparison.Ordinal);
        int some = m.IndexOf("OptResultEmpty.Visibility = Visibility.Collapsed;", StringComparison.Ordinal);
        Assert.True(blocos >= 0 && some > blocos,
            "o vazio deve sumir depois que os blocos do resultado são atribuídos");
    }

    [Fact]
    public void Fiacao_CaixaDeStatusDeProgramas_VisivelSoComAlgoADizer()
    {
        string m = Metodo("private async Task RefreshAppsAsync()",
                          "private async void BtnRefreshApps_Click");
        Assert.Contains("OptAppsStatusBox.Visibility = Visibility.Visible;", m);
        Assert.Contains("_apps.Count == 0", m);
        Assert.Contains("Visibility.Collapsed", m);
    }

    // ---------- itens sem guarda na rodada 1 (D4/1001) ----------

    [Fact]
    public void Cartoes_RespiroDe24EntreBlocos()
    {
        var pagina = Pagina();
        foreach (string cartao in new[] { "OptHeroCard", "OptProfileCard",
                     "OptChecksCard", "OptAppsCard" })
        {
            string margem = PorNome(pagina, cartao).Attribute("Margin")?.Value ?? "";
            Assert.EndsWith(",24", margem);
        }
        var grade = pagina.Descendants(Xaml + "Grid")
            .Single(g => g.Descendants().Any(e =>
                e.Attribute(X + "Name")?.Value == "OptHeavyCard"));
        Assert.Equal("0,0,0,24", grade.Attribute("Margin")?.Value);
    }

    [Fact]
    public void Heroi_ParagrafoEm15pxSobAHeadline()
    {
        var heroi = PorNome(Pagina(), "OptHeroCard");
        var paragrafo = heroi.Descendants(Xaml + "TextBlock").Single(t =>
            (t.Attribute("Text")?.Value.StartsWith("Um clique limpa a memória em espera") ?? false));
        Assert.Equal("15", paragrafo.Attribute("FontSize")?.Value);
    }

    [Fact]
    public void Checagens_PilulaDoCabecalho_EhStatePillComPonto()
    {
        var pilula = PorNome(Pagina(), "OptChecksPill");
        Assert.Contains("StatePill", Estilo(pilula));
        Assert.Contains(pilula.Descendants(),
            e => Estilo(e).Contains("StatePillDot"));
        Assert.Contains(pilula.Descendants(Xaml + "TextBlock"),
            t => (t.Attribute("Text")?.Value.Contains("Não muda configuração") ?? false) &&
                 Estilo(t).Contains("StatePillText"));
    }

    [Fact]
    public void Diagnostico_NotaEmCaixaDesenhada()
    {
        var nota = PorNome(Pagina(), "OptHeavyText");
        var caixa = nota.Parent!;
        Assert.Equal("Border", caixa.Name.LocalName);
        Assert.Contains("PillNeutralSoft", caixa.Attribute("Background")?.Value ?? "");
    }

    // ---------- comportamento puro (molde do veto da Frente P) ----------

    [Theory]
    [InlineData(true, false, "REQUER ADMINISTRADOR", "")]
    [InlineData(false, true, "", "REQUER REINICIAR")]
    [InlineData(true, true, "REQUER ADMINISTRADOR", "REQUER REINICIAR")]
    [InlineData(false, false, "", "")]
    public void Selos_SeparadosPorCondicao(bool admin, bool restart,
        string esperadoAdmin, string esperadoRestart)
    {
        var ajuste = new Tweak { NeedsAdmin = admin, NeedsRestart = restart };
        Assert.Equal(esperadoAdmin, ajuste.BadgeAdmin);
        Assert.Equal(esperadoRestart, ajuste.BadgeRestart);
    }

    [Theory]
    [InlineData("AMD Ryzen 5 3600", "Radeon RX 570 Series", "5,6 de 16 GB · 35 %",
        "AMD Ryzen 5 3600 · Radeon RX 570 Series · 5,6 de 16 GB · 35 %")]
    [InlineData("", "", "5,6 de 16 GB · 35 %", "5,6 de 16 GB · 35 %")]
    [InlineData("  ", null, "", "")]
    [InlineData(null, null, null, "")]
    public void HeroMeta_JuntaSoPartesPresentes(string? cpu, string? gpu,
        string? ram, string esperado)
    {
        Assert.Equal(esperado, OptimizePresentation.HeroMeta(cpu, gpu, ram));
    }
}
