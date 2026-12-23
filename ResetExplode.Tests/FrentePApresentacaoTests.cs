using System.Globalization;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Guardas da Frente P (Onda Excelência Visual, fila D4): apresentação
/// em código sem chave crua e sem nome de processo cru onde o produtor
/// é .cs — Histórico (MetricsText), comparação entre PCs
/// (ReportComparison.Rows), checagens da Otimização (ordem e nomes do
/// mockup aprovado) e listas de programas/processos (nomes amigáveis).
/// Padrão P-H1a: chave sem rótulo fechado NÃO gera trecho nem linha —
/// some, em vez de aparecer crua. Nascem vermelhas na main 44cfa44.
/// </summary>
public sealed class FrentePApresentacaoTests
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    // ---- P1: HistoryPresentation.MetricsText ----

    [Fact]
    public void MetricsText_ChavesConhecidas_ViramRotuloHumanoComUnidade()
    {
        var metrics = new Dictionary<string, double>
        {
            ["single"] = 678,
            ["multi"] = 12345,
        };
        Assert.Equal(
            "Benchmark de CPU — vários núcleos: 12,345\u00A0pontos · " +
            "Benchmark de CPU — um núcleo: 678\u00A0pontos",
            HistoryPresentation.MetricsText(metrics, Inv));
    }

    [Fact]
    public void MetricsText_ChaveSemRotulo_NaoGeraTrecho()
    {
        var metrics = new Dictionary<string, double>
        {
            ["pressao:desconhecida"] = 42,
            ["multi"] = 10,
        };
        string text = HistoryPresentation.MetricsText(metrics, Inv);
        Assert.Equal("Benchmark de CPU — vários núcleos: 10\u00A0pontos", text);
        Assert.DoesNotContain("pressao", text);
        Assert.Equal("", HistoryPresentation.MetricsText(
            new Dictionary<string, double> { ["pressao:desconhecida"] = 42 }, Inv));
    }

    [Fact]
    public void RowsDoHistorico_MetricasComRotuloSemChaveCrua()
    {
        var e = new HistoryEvent(Guid.NewGuid().ToString("N"),
            new DateTimeOffset(2026, 12, 13, 12, 30, 0, TimeSpan.Zero),
            "benchmark", "Render de GPU", "resumo", "sucesso",
            new Dictionary<string, double> { ["score:gpu"] = 900 });
        HistoryRow row = Assert.Single(HistoryPresentation.Rows(new[] { e }, Inv));
        Assert.Equal("Benchmark — Cena de jogo (GPU): 900\u00A0pontos", row.Metrics);
        Assert.DoesNotContain("score:", row.Metrics);
    }

    // ---- P2: ReportComparison.Rows ----

    [Fact]
    public void ReportRows_ChaveConhecida_TituloEhORotuloEDetalheSemChave()
    {
        var rows = ReportComparison.Rows(new[]
        {
            new ReportCompareRow("multi", "multi", 12345, 13000, 5.3, "outro PC melhor"),
        }, Inv);
        var row = Assert.Single(rows);
        Assert.Equal("Benchmark de CPU — vários núcleos", row.Title);
        Assert.Equal(
            "este PC 12,345.0 pontos · outro PC 13,000.0 pontos · +5.3% no outro PC",
            row.Detail);
        Assert.DoesNotContain("multi", row.Title);
        Assert.DoesNotContain("multi", row.Detail);
    }

    [Fact]
    public void ReportRows_SemRotuloETituloIgualAChave_SemLinha()
    {
        var rows = ReportComparison.Rows(new[]
        {
            new ReportCompareRow("bench:cpu", "bench:cpu", 100, 120, 20, "outro PC melhor"),
            new ReportCompareRow("bench:gpu", "  ", 100, 120, 20, "outro PC melhor"),
        }, Inv);
        Assert.Empty(rows);
    }

    [Fact]
    public void ReportRows_TituloEmFormatoDeChaveDiferenteDaChave_SemLinha()
    {
        // Fiscal 1001 (PR #1263): titulo importado em formato de chave
        // DIFERENTE da Key da linha tambem nao e titulo humano — a
        // chave crua nunca e texto de tela, venha de qual campo vier.
        // Vale para chave conhecida ("multi") e para o formato
        // prefixo:resto ("rede:ping"), mesmo sem rotulo fechado.
        var rows = ReportComparison.Rows(new[]
        {
            new ReportCompareRow("bench:cpu", "rede:ping", 100, 120, 20, "outro PC melhor"),
            new ReportCompareRow("bench:gpu", "multi", 100, 120, 20, "outro PC melhor"),
            new ReportCompareRow("bench:disco", "score:gpu", 100, 120, 20, "outro PC melhor"),
        }, Inv);
        Assert.Empty(rows);
    }

    [Fact]
    public void ReportRows_TituloHumanoSemRotulo_MantemTituloEDetalheSemChave()
    {
        var rows = ReportComparison.Rows(new[]
        {
            new ReportCompareRow("bench:cpu", "CPU", 1000, 1200, 20, "outro PC melhor"),
        }, Inv);
        var row = Assert.Single(rows);
        Assert.Equal("CPU", row.Title);
        Assert.Equal("este PC 1,000.0 · outro PC 1,200.0 · +20.0% no outro PC", row.Detail);
        Assert.DoesNotContain("bench:cpu", row.Detail);
    }

    // ---- P3: ReadOnlyChecks — ordem e nomes do mockup aprovado ----

    private static ReadOnlyChecks.Data DataPadrao() => new(
        144, 144, 2, 2, 3200, 3200,
        100L * 1073741824, 200L * 1073741824);

    [Fact]
    public void Evaluate_OrdemDoMockupAprovado()
    {
        var checks = ReadOnlyChecks.Evaluate(DataPadrao());
        Assert.Equal(
            new[] { "disco-sistema", "ram-perfil", "monitor", "ram-canais" },
            checks.Select(c => c.Id).ToArray());
    }

    [Fact]
    public void CheckRows_TitulosDistintosDoMockup()
    {
        var rows = ReadOnlyChecks.CheckRows(ReadOnlyChecks.Evaluate(DataPadrao()));
        Assert.Equal(
            new[] { "Disco do sistema", "Memória no perfil dela", "Taxa do monitor", "Canais da memória" },
            rows.Select(r => r.Title).ToArray());
        Assert.Equal(4, rows.Select(r => r.Title).Distinct().Count());
    }

    // ---- P3: nomes amigáveis nas listas (produtor .cs) ----

    [Fact]
    public void HeavyRows_ProcessoConhecido_ViraNomeAmigavel()
    {
        var rows = HeavyUse.Rows(new[]
        {
            new HeavyUse.Row("chrome", 400, 0, 800L * 1048576),
            new HeavyUse.Row("ShellExperienceHost", 200, 0, 100L * 1048576),
            new HeavyUse.Row("meujogo", 100, 0, 50L * 1048576),
        }, cores: 8, Inv);
        Assert.Contains(rows, r => r.Name == "Google Chrome");
        Assert.Contains(rows, r => r.Name == "Interface do Windows");
        Assert.Contains(rows, r => r.Name == "meujogo"); // desconhecido: nome como está
        Assert.DoesNotContain(rows, r => r.Name == "chrome");
        Assert.DoesNotContain(rows, r => r.Name == "ShellExperienceHost");
    }

    [Fact]
    public void HeavyTexto_ProcessoDoSistema_ViraNomeAmigavel()
    {
        string text = HeavyUse.Text(new[]
        {
            new HeavyUse.Row("WmiPrvSE", 400, 3L * 1048576, null),
            new HeavyUse.Row("dwm", 200, 0, null),
        }, cores: 4, Inv);
        Assert.Contains("Instrumentação do Windows", text);
        Assert.Contains("Janelas da área de trabalho", text);
        Assert.DoesNotContain("WmiPrvSE", text);
        Assert.DoesNotContain("dwm", text);
    }

    [Fact]
    public void ProgramasParaFechar_NomesConhecidos_ViramAmigaveisNoProdutor()
    {
        // Fiscal 1001 (PR #1263): guarda COMPORTAMENTAL do #33 — chama
        // Optimizer.FriendlyNameFor de verdade (internal static, visivel
        // aos testes pelo InternalsVisibleTo ja existente, como os
        // demais produtores) e afirma o resultado, nao o texto-fonte.
        // Mutacao do mapa (chave trocada, valor trocado, retorno nulo)
        // fica vermelha aqui; grep de fonte nao ficava.
        Assert.Equal("Vincular ao Celular", Optimizer.FriendlyNameFor("PhoneExperienceHost"));
        Assert.Equal("Vincular ao Celular", Optimizer.FriendlyNameFor("YourPhone"));
        Assert.Equal("Componente de navegação do Edge", Optimizer.FriendlyNameFor("msedgewebview2"));
        Assert.Equal("Widgets do Windows", Optimizer.FriendlyNameFor("Widgets"));
        Assert.Equal("Microsoft Teams", Optimizer.FriendlyNameFor("ms-teams"));
    }

    [Fact]
    public void ProgramasParaFechar_ForaDoMapa_RetornaNulo()
    {
        // Fora do mapa fechado, o produtor devolve nulo: quem chama
        // (ListApps) decide o fallback documentado — FileDescription
        // quando existe, senao o nome do processo, como sempre.
        Assert.Null(Optimizer.FriendlyNameFor("processo-fora-do-mapa"));
        Assert.Null(Optimizer.FriendlyNameFor(null));
        Assert.Null(Optimizer.FriendlyNameFor(""));
    }
}

