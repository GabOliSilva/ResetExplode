using Xunit;

namespace ResetExplode.Tests;

public class ReportPageTests
{
    [Fact]
    public void Catalogo_tem_titulos_unicos_e_nomes_de_pacote_unicos()
    {
        Assert.Equal(ReportPage.Catalog.Length,
            ReportPage.Catalog.Select(i => i.Kind).Distinct().Count());
        Assert.Equal(ReportPage.Catalog.Length,
            ReportPage.Catalog.Select(i => i.BundleFileName).Distinct().Count());
        Assert.All(ReportPage.Catalog, i =>
        {
            Assert.False(string.IsNullOrWhiteSpace(i.Title));
            Assert.False(string.IsNullOrWhiteSpace(i.Description));
            Assert.False(i.BundleFileName.Contains(' '));
        });
    }

    [Fact]
    public void Nome_do_pacote_tem_data_invariante()
    {
        Assert.Equal("reset-explode-relatorios-2026-12-17-2204.zip",
            ReportPage.BundleFileName(new DateTime(2026, 12, 17, 22, 4, 0)));
    }

    [Fact]
    public void Plano_so_inclui_disponiveis_na_ordem_do_catalogo()
    {
        var available = new Dictionary<ReportExportKind, bool>
        {
            [ReportExportKind.Preferences] = true,
            [ReportExportKind.MainReport] = true,
            [ReportExportKind.HistoryJson] = false,
        };
        var plan = ReportPage.BundlePlan(available);
        Assert.Equal(
            new[] { ReportExportKind.MainReport, ReportExportKind.Preferences },
            plan.Select(i => i.Kind).ToArray());
        Assert.Contains(ReportPage.BundleSkipped(available),
            i => i.Kind == ReportExportKind.HistoryJson);
    }

    [Fact]
    public void Plano_sem_mapa_e_vazio_e_tudo_fica_de_fora()
    {
        Assert.Empty(ReportPage.BundlePlan(null));
        Assert.Equal(ReportPage.Catalog.Length,
            ReportPage.BundleSkipped(null).Count);
    }

    [Fact]
    public void Resumo_diz_quantos_entraram_e_quem_ficou_de_fora()
    {
        var included = ReportPage.BundlePlan(
            new Dictionary<ReportExportKind, bool>
            {
                [ReportExportKind.MainReport] = true,
            });
        string text = ReportPage.BundleSummary(
            included, ReportPage.BundleSkipped(
                new Dictionary<ReportExportKind, bool>
                {
                    [ReportExportKind.MainReport] = true,
                }));
        Assert.Contains("1 arquivo", text);
        Assert.Contains("Histórico", text);
    }

    [Fact]
    public void Resumo_sem_nada_nao_promete_pacote()
    {
        string text = ReportPage.BundleSummary(
            Array.Empty<ReportExportItem>(), ReportPage.Catalog);
        Assert.Contains("Nada para juntar", text);
    }

    [Fact]
    public void Pagina_relatorio_aparece_no_low_com_nome_simples()
    {
        Assert.Contains("PageReport", LowMode.Pages);
        Assert.Equal("Relatório", LowMode.SimpleName("PageReport"));
        Assert.Contains(NavigationRules.Pages, p => p == "PageReport");
        Assert.Contains(PageSearch.Catalog,
            e => e.PageTag == "PageReport" && e.NavName == "NavReport");
        Assert.Contains(LowMode.SearchCatalog,
            e => e.PageTag == "PageReport" && e.Title == "Relatório");
    }

    [Theory]
    [InlineData("BottleneckCsv", false)]
    [InlineData("EpisodeSummary", false)]
    [InlineData("MainReport", true)]
    [InlineData("HistoryJson", true)]
    [InlineData("SessionSensorsCsv", true)]
    [InlineData("Preferences", true)]
    [InlineData("NotebookSummary", true)]
    public void Export_do_low_nao_aponta_para_pagina_fora_do_mapa(
        string kindName, bool expected) =>
        Assert.Equal(expected, ReportPage.ExportVisibleInLow(
            Enum.Parse<ReportExportKind>(kindName)));

    [Theory]
    // Modo completo: sessao de jogo e resumo do episodio entram
    // quando ha conteudo (regressao da correcao do C-19: antes a
    // disponibilidade era condicionada a visibilidade no Low e os
    // dois nunca entravam no pacote, nem fora do Low).
    [InlineData("BottleneckCsv", false, true, true)]
    [InlineData("EpisodeSummary", false, true, true)]
    [InlineData("BottleneckCsv", false, false, false)] // sem sessao, fora
    // Modo Low: os dois ficam fora mesmo com conteudo.
    [InlineData("BottleneckCsv", true, true, false)]
    [InlineData("EpisodeSummary", true, true, false)]
    // Export comum: entra nos dois modos quando ha conteudo.
    [InlineData("MainReport", true, true, true)]
    [InlineData("MainReport", false, true, true)]
    [InlineData("MainReport", false, false, false)]
    public void Pacote_inclui_conforme_modo_e_conteudo(
        string kindName, bool low, bool available, bool expected) =>
        Assert.Equal(expected, ReportPage.ExportIncludedInBundle(
            Enum.Parse<ReportExportKind>(kindName), low, available));

    [Fact]
    public void Low_nao_navega_para_fora_nem_mostra_convite_tecnico()
    {
        // C-18/C-19/C-20: guardas de fonte do recorte do Low na
        // pagina Relatorio e na home. Excecao registrada: o CORRIGIR
        // dos sensores da CPU NAO entra mais no recorte — Gabriel
        // reclamou em 2026-12-18 21:22 que no Low nao havia como dar
        // permissao de administrador, entao o botao fica visivel nos
        // dois modos (guarda propria em LowModeTests).
        string raiz = GuardasContencaoTests.RaizPublica();
        string relatorio = File.ReadAllText(
            Path.Combine(raiz, "MainWindow.Report.cs"));
        Assert.Contains(
            "_settings.LowModeEnabled && !LowMode.IsPageVisible(page)",
            relatorio);
        string janela = File.ReadAllText(
            Path.Combine(raiz, "MainWindow.xaml.cs"));
        Assert.Contains("BtnDashOptimize.Visibility = low", janela);
        Assert.DoesNotContain("BtnFixCpuSensors.Visibility = low", janela);
    }

    [Fact]
    public void Pacote_captura_qualquer_falha_da_montagem()
    {
        // F08-1: o handler do pacote e async void e so capturava
        // IOException/UnauthorizedAccessException; falha de montagem
        // (relatorio/episodio/notebook/zip/memoria) escapava e podia
        // encerrar o app. A guarda exige a captura ampla, como no
        // export principal.
        string fonte = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "MainWindow.Report.cs"));
        Assert.Contains("catch (Exception ex)", fonte);
        Assert.DoesNotContain(
            "catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)",
            fonte);
        Assert.Contains("Não foi possível juntar o pacote: ", fonte);
    }
}

