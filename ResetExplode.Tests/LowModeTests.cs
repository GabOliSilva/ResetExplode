using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Modo Low: o mapa de páginas é fechado e pequeno (o leigo não se
/// perde), as áreas avançadas ficam fora, os nomes são simples, o
/// veredito de saúde é linguagem comum e o glossário explica o termo
/// inevitável sem inventar explicação para termo desconhecido.
/// </summary>
public sealed class LowModeTests
{
    [Fact]
    public void PaginasDoLow_SaoPoucasESubconjuntoDasReais()
    {
        Assert.Equal(9, LowMode.Pages.Length);
        Assert.Equal(LowMode.Pages.Length, LowMode.Pages.Distinct().Count());
        Assert.All(LowMode.Pages,
            p => Assert.Contains(p, NavigationRules.Pages));
        Assert.All(LowMode.Pages,
            p => Assert.False(string.IsNullOrWhiteSpace(LowMode.SimpleName(p))));
    }

    [Theory]
    [InlineData("PageOc")]
    [InlineData("PageStress")]
    [InlineData("PageBench")]
    [InlineData("PageDriver")]
    [InlineData("PageOptimize")]
    [InlineData("PageBottleneck")]
    [InlineData("PageOverlay")]
    [InlineData("PageLauncher")]
    [InlineData("PageStartup")]
    [InlineData("PageApps")]
    [InlineData("PageInteg")]
    [InlineData("PageMakerPorts")]
    public void AreasAvancadas_FicamForaDoLow(string page)
    {
        Assert.Null(LowMode.SimpleName(page));
        Assert.False(LowMode.IsPageVisible(page));
    }

    [Fact]
    public void NomesSimples_SemTermoTecnicoSolto()
    {
        Assert.Equal("Minha máquina", LowMode.SimpleName("PageDash"));
        Assert.Equal("Temperatura", LowMode.SimpleName("PageSensors"));
        Assert.Equal("Jogos", LowMode.SimpleName("PageGames"));
        Assert.Equal("Componentes", LowMode.SimpleName("PageComponents"));
        Assert.Equal("Ajustes", LowMode.SimpleName("PageSettings"));
        Assert.Equal("Histórico", LowMode.SimpleName("PageHistory"));
        Assert.Null(LowMode.SimpleName("PageInexistente"));
        Assert.Null(LowMode.SimpleName(null));
        Assert.False(LowMode.IsPageVisible(null));
    }

    [Fact]
    public void TituloDaBarra_NoLowSoNomeSimplesSemCategoria()
    {
        // P-20: no Low os grupos ficam recolhidos; a barra de título
        // não pode mostrar a categoria técnica que o Low esconde.
        Assert.Equal("Temperatura", LowMode.TitleText(
            true, "RESET EXPLODE", "Temperatura"));
        Assert.Equal("Jogos", LowMode.TitleText(
            true, "RESET JOGOS", "Jogos"));
        Assert.Equal("", LowMode.TitleText(true, "RESET JOGOS", null));
        // Fora do Low, o título completo com categoria é o de antes.
        Assert.Equal("RESET JOGOS · Jogos", LowMode.TitleText(
            false, "RESET JOGOS", "Jogos"));
        Assert.Equal("Jogos", LowMode.TitleText(false, null, "Jogos"));
        Assert.Equal("", LowMode.TitleText(false, null, null));
    }

    [Fact]
    public void VereditoDeSaude_EmLinguagemComum()
    {
        Assert.Equal("Está tudo bem com o seu PC.",
            LowMode.HealthText(LowHealth.Good));
        Assert.Contains("merece atenção",
            LowMode.HealthText(LowHealth.Attention));
        Assert.Contains("não consegui ler",
            LowMode.HealthText(LowHealth.Unknown).ToLowerInvariant());
    }

    [Fact]
    public void Glossario_ExplicaTermoInevitavelSemAcentoNemCaixa()
    {
        Assert.Contains("cérebro", LowMode.Explain("cpu"));
        Assert.Contains("cérebro", LowMode.Explain(" CPU "));
        Assert.Contains("placa de vídeo", LowMode.Explain("GPU"));
        Assert.Contains("por segundo", LowMode.Explain("fps"));
        Assert.Contains("conversar", LowMode.Explain("Driver"));
        Assert.Null(LowMode.Explain("termo-que-nao-existe"));
        Assert.Null(LowMode.Explain(""));
        Assert.Null(LowMode.Explain(null));
    }

    [Fact]
    public void Configuracao_LowDesligadoPorPadraoEIdaEVolta()
    {
        var padrao = new AppSettings();
        Assert.False(padrao.LowModeEnabled);
        Assert.False(padrao.LowModeChoiceMade);

        var settings = new AppSettings
        {
            LowModeEnabled = true,
            LowModeChoiceMade = true,
        };
        var restored = System.Text.Json.JsonSerializer
            .Deserialize<AppSettings>(
                System.Text.Json.JsonSerializer.Serialize(settings));
        Assert.NotNull(restored);
        Assert.True(restored!.LowModeEnabled);
        Assert.True(restored.LowModeChoiceMade);
    }

    [Fact]
    public void BuscaDoLow_SoPaginasVisiveisComNomeSimples()
    {
        Assert.Equal(LowMode.Pages.Length, LowMode.SearchCatalog.Count);
        Assert.All(LowMode.SearchCatalog,
            e => Assert.True(LowMode.IsPageVisible(e.PageTag)));
        Assert.All(LowMode.SearchCatalog,
            e => Assert.Equal(LowMode.SimpleName(e.PageTag), e.Title));

        var jogos = PageSearch.Filter("jogos", LowMode.SearchCatalog);
        Assert.Contains(jogos, e => e.PageTag == "PageGames");
        Assert.DoesNotContain(PageSearch.Filter("overclock", LowMode.SearchCatalog),
            e => true);
        Assert.Empty(PageSearch.Filter("driver", LowMode.SearchCatalog)
            .Where(e => e.PageTag == "PageDriver"));
        // Busca vazia no Low lista só o essencial, nunca o catálogo todo.
        Assert.Equal(LowMode.SearchCatalog.Count,
            PageSearch.Filter("", LowMode.SearchCatalog, take: 50).Count);
        Assert.True(PageSearch.Filter("", LowMode.SearchCatalog, take: 50).Count
            < PageSearch.Catalog.Count);
    }

    [Fact]
    public void VereditoDoLow_VemDoChecklistDeSaude()
    {
        Assert.Equal(LowHealth.Unknown, LowMode.HealthFromChecks(null));
        Assert.Equal(LowHealth.Unknown,
            LowMode.HealthFromChecks(Array.Empty<DashCheck>()));
        Assert.Equal(LowHealth.Good, LowMode.HealthFromChecks(new[]
        {
            new DashCheck("Sensores", "ok", true),
            new DashCheck("Erros", "ok", true),
        }));
        Assert.Equal(LowHealth.Attention, LowMode.HealthFromChecks(new[]
        {
            new DashCheck("Sensores", "ok", true),
            new DashCheck("Erros", "atenção", false),
        }));
        Assert.Equal("Está tudo bem com o seu PC.",
            LowMode.HealthText(LowMode.HealthFromChecks(new[]
            {
                new DashCheck("Sensores", "ok", true),
            })));
    }

    [Fact]
    public void VereditoDoLow_ChecklistIncompletoNuncaDizTudoBem()
    {
        var ok = new[] { new DashCheck("Sensores", "ok", true) };
        // Checklist mais curto que o esperado: leitura faltando.
        Assert.Equal(LowHealth.Incomplete,
            LowMode.HealthFromChecks(ok, expectedCount: 2));
        Assert.Equal(LowHealth.Good,
            LowMode.HealthFromChecks(ok, expectedCount: 1));
        Assert.Equal(LowHealth.Good,
            LowMode.HealthFromChecks(ok, expectedCount: 0));
        Assert.Equal(LowHealth.Good,
            LowMode.HealthFromChecks(ok, expectedCount: -1));
        // Item ilegível é leitura que faltou, não atenção nem tudo bem.
        var ilegivel = new[]
        {
            new DashCheck("Sensores", "ok", true),
            new DashCheck("Erros", "sem leitura", false,
                DashCheckSeverity.Attention, Unreadable: true),
        };
        Assert.Equal(LowHealth.Incomplete, LowMode.HealthFromChecks(ilegivel));
        Assert.Equal(LowHealth.Incomplete,
            LowMode.HealthFromChecks(ilegivel, expectedCount: 2));
        // Atenção real vence o incompleto.
        var atencao = new[]
        {
            new DashCheck("Sensores", "atenção", false),
            new DashCheck("Erros", "sem leitura", false,
                DashCheckSeverity.Attention, Unreadable: true),
        };
        Assert.Equal(LowHealth.Attention,
            LowMode.HealthFromChecks(atencao, expectedCount: 5));
        // O texto do incompleto nunca afirma que está tudo bem.
        string texto = LowMode.HealthText(LowHealth.Incomplete);
        Assert.Contains("Quase tudo bem", texto);
        Assert.DoesNotContain("Está tudo bem", texto);
    }

    [Fact]
    public void NotaDoLow_OcupaALarguraDaLateralNaoAColunaRestante()
    {
        // Defeito validado no PC de Gabriel (v0.17.93 e de novo na
        // v0.17.165): a nota do Low era o ultimo filho do DockPanel da
        // lateral sem Dock definido, entao ocupava so a faixa que
        // sobrava ao lado da navegacao e o texto quebrava palavra por
        // palavra, partindo palavras no meio. Ancorada embaixo
        // (Dock=Bottom), ela usa a largura inteira da lateral.
        string raiz = GuardasContencaoTests.RaizPublica();
        string xaml = File.ReadAllText(Path.Combine(raiz, "MainWindow.xaml"));
        int nota = xaml.IndexOf("x:Name=\"LowModeNote\"", StringComparison.Ordinal);
        Assert.True(nota >= 0);
        int fim = xaml.IndexOf("/>", nota, StringComparison.Ordinal);
        string bloco = xaml[nota..fim];
        Assert.Contains("DockPanel.Dock=\"Bottom\"", bloco);
    }

    [Fact]
    [Fact]
    public void NotaDoLow_DeclaradaAntesDaNavegacaoNoDockPanel()
    {
        // Regressao do print de Gabriel em 2026-12-19 (v0.17.201,
        // pagina Ajustes com o Low ligado): a nota tinha
        // DockPanel.Dock="Bottom", mas era declarada DEPOIS do
        // ScrollViewer da navegacao. No DockPanel a ancoragem segue a
        // ordem de declaracao e um filho sem Dock ocupa a esquerda
        // (padrao); a nota ancorava entao apenas na faixa que sobrava
        // ao lado da navegacao. No Low, o ApplyLowMode recolhe os
        // grupos e os itens fora do mapa, a navegacao encolhe para os
        // itens curtos visiveis e a faixa restante vira uma coluna de
        // uma letra por linha. A guarda antiga
        // (NotaDoLow_OcupaALarguraDaLateralNaoAColunaRestante) so
        // conferia o Dock=Bottom presente e nao pegava a ordem.
        // Declarada antes da navegacao, a nota ancora na largura
        // inteira da lateral e a navegacao, ultima filha do
        // DockPanel, preenche o espaco restante.
        string raiz = GuardasContencaoTests.RaizPublica();
        string xaml = File.ReadAllText(Path.Combine(raiz, "MainWindow.xaml"));
        int nota = xaml.IndexOf("x:Name=\"LowModeNote\"", StringComparison.Ordinal);
        int navegacao = xaml.IndexOf("x:Name=\"NavScroll\"", StringComparison.Ordinal);
        Assert.True(nota >= 0);
        Assert.True(navegacao >= 0);
        Assert.True(nota < navegacao,
            "LowModeNote precisa ser declarada antes do NavScroll no DockPanel da lateral.");
    }

    public void Low_MantemOCaminhoDeElevacaoDosSensoresDaCpu()
    {
        // Gabriel em 2026-12-18 21:22: no Low nao havia como dar
        // permissao de administrador — o aviso de sensores mostrava
        // so a frase, sem o botao CORRIGIR que no modo completo
        // oferece reabrir elevado (cancelar mantem o programa
        // aberto). O ApplyLowMode nao pode esconder esse botao.
        string raiz = GuardasContencaoTests.RaizPublica();
        string janela = File.ReadAllText(Path.Combine(raiz, "MainWindow.xaml.cs"));
        Assert.DoesNotContain("BtnFixCpuSensors.Visibility", janela);
        string xaml = File.ReadAllText(Path.Combine(raiz, "MainWindow.xaml"));
        Assert.Contains("x:Name=\"BtnFixCpuSensors\"", xaml);
        Assert.Contains("Click=\"BtnFixCpuSensors_Click\"", xaml);
    }

    [Fact]
    public void PerguntaDePerfil_TemAsDuasEscolhas()
    {
        Assert.Contains("prefere", LowMode.ChoiceQuestion);
        Assert.Contains("Low", LowMode.ChoiceSimpleLabel);
        Assert.Contains("completo", LowMode.ChoiceFullLabel);
    }
}


