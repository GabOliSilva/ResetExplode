using System.Globalization;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>Benchmarks do relatório e textos da inicialização.</summary>
public sealed class ReportBenchPresentationTests
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    private static readonly DateTime Day = new(2026, 12, 13, 14, 5, 0);

    [Theory]
    [InlineData("gpu", "Cena de jogo (GPU)")]
    [InlineData("oc", "RESET OC (estabilidade)")]
    [InlineData("rt:alta:1440", "rt:alta:1440")]
    [InlineData(null, "")]
    public void TestName_NomesDoRelatorio(string? test, string expected) =>
        Assert.Equal(expected, ReportBenchPresentation.TestName(test));

    [Fact]
    public void RunSummary_Partes()
    {
        Assert.Equal("vários núcleos 20,000 pts · um núcleo só 2,000 pts · sustentado · Ryzen 7",
                     ReportBenchPresentation.RunSummary(
                         new BenchRun(Day, 20000, 2000, true, "Ryzen 7"), Inv));
        Assert.Equal("um núcleo só 2,000 pts",
                     ReportBenchPresentation.RunSummary(
                         new BenchRun(Day, null, 2000, false, ""), Inv));
        // Sem nota, só a CPU: sem separador sobrando no início.
        Assert.Equal("Ryzen 7",
                     ReportBenchPresentation.RunSummary(
                         new BenchRun(Day, null, null, false, "Ryzen 7"), Inv));
        Assert.Equal("",
                     ReportBenchPresentation.RunSummary(
                         new BenchRun(Day, null, null, false, ""), Inv));
    }

    [Fact]
    public void Build_OrdenaPorDataDesc()
    {
        var records = new List<BenchRecord> { new(Day.AddDays(-1), "gpu", 500, "500 pts") };
        var runs = new List<BenchRun> { new(Day, 20000, null, false, "CPU") };
        var list = ReportBenchPresentation.Build(records, runs, Inv);
        Assert.Equal(new[] { "Render (CPU)", "Cena de jogo (GPU)" },
                     list.Select(b => b.Test));
    }

    [Fact]
    public void Startup_Textos()
    {
        Assert.Equal("NENHUM PROGRAMA NA INICIALIZAÇÃO", StartupPresentation.Summary(0, 0));
        Assert.Equal("10 PROGRAMAS · 3 ATIVADOS · 7 DESATIVADOS",
                     StartupPresentation.Summary(10, 3));
        Assert.Equal("RESTAURAR REMOVIDOS", StartupPresentation.RestoreLabel(0));
        Assert.Equal("RESTAURAR REMOVIDOS (2)", StartupPresentation.RestoreLabel(2));
        Assert.Equal("Spotify: ativado. Vale na próxima inicialização do Windows.",
                     StartupPresentation.ToggleResult("Spotify", true));
        Assert.Equal("Spotify: desativado. Vale na próxima inicialização do Windows.",
                     StartupPresentation.ToggleResult("Spotify", false));
    }

    [Fact]
    public void Startup_ResumoComFalhaESemEstadoLido()
    {
        // C-13: parcial não parece completo; não lido não conta
        // nem como ativado nem como desativado.
        Assert.Equal(
            "10 PROGRAMAS · 3 ATIVADOS · 5 DESATIVADOS · 2 SEM ESTADO LIDO · FALHA AO LER: Registro · usuário",
            StartupPresentation.Summary(10, 3, 2,
                new[] { "Registro · usuário" }));
        Assert.Equal("4 PROGRAMAS · 4 ATIVADOS · 0 DESATIVADOS",
            StartupPresentation.Summary(4, 4, 0, null));
        Assert.Equal(
            "NENHUM PROGRAMA LIDO · FALHA AO LER: Pasta Inicializar · usuário",
            StartupPresentation.Summary(0, 0, 0,
                new[] { "Pasta Inicializar · usuário" }));
        Assert.Equal("NENHUM PROGRAMA NA INICIALIZAÇÃO",
            StartupPresentation.Summary(0, 0, 0, null));
    }

    [Fact]
    public void Startup_ResumoHonestoLigadoNaTela()
    {
        string ui = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "MainWindow.Startup.cs"));
        // P0c: a listagem roda fora da UI (Task.Run) e o resultado
        // alimenta as mesmas variáveis que o resumo consome — a
        // ligação é afirmada EM ORDEM dentro da varredura (rodada 2,
        // veto 1001 D3): chamada, atribuições e consumo pelo resumo.
        int scan0 = ui.IndexOf("private async Task ScanStartupAsync(", StringComparison.Ordinal);
        int scan1 = ui.IndexOf("private void FocusStartupCheckBox", StringComparison.Ordinal);
        Assert.True(scan0 >= 0 && scan1 > scan0, "corpo da varredura não delimitado");
        string scan = ui[scan0..scan1];
        int iList = scan.IndexOf("StartupManager.List(out var f)", StringComparison.Ordinal);
        int iListAssign = scan.IndexOf("list = scan.List;", StringComparison.Ordinal);
        int iFailedAssign = scan.IndexOf("failedSources = scan.Failed;", StringComparison.Ordinal);
        int iSummary = scan.IndexOf(
            "StartupPresentation.Summary(list.Count, on, stateUnread, failedSources)",
            StringComparison.Ordinal);
        Assert.True(iList >= 0 && iListAssign > iList && iFailedAssign > iListAssign
            && iSummary > iFailedAssign,
            "listagem, atribuições e resumo ligados em ordem na varredura");
        string manager = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "StartupManager.cs"));
        Assert.DoesNotContain("assumido ativado", manager);
        Assert.Contains("ApprovalUnreadable", manager);
    }

    [Fact]
    public void Startup_AdminConfirmacoesEResultados()
    {
        Assert.True(StartupPresentation.NeedsAdmin(true));
        Assert.False(StartupPresentation.NeedsAdmin(false));
        Assert.True(StartupPresentation.RestoreNeedsAdmin(new[] { false, true }));
        Assert.False(StartupPresentation.RestoreNeedsAdmin(new[] { false, false }));
        string confirm = StartupPresentation.RemoveConfirm("App", "app.exe");
        Assert.Contains("Remover \"App\"", confirm);
        Assert.Contains("app.exe", confirm);
        Assert.Equal("App removido da inicialização.", StartupPresentation.RemoveResult("App"));
        Assert.Contains("não foi possível remover", StartupPresentation.RemoveFailed("App", "x"));
        Assert.Equal("App: falhou (x).", StartupPresentation.ToggleFailed("App", "x"));
        var names = Enumerable.Range(1, 15)
            .Select(i => new StartupBackup
            {
                Kind = "Run", Name = $"App{i}", Command = $"C:\\Apps\\App{i}.exe",
            }).ToList();
        string restore = StartupPresentation.RestoreConfirm(names);
        Assert.Contains("App1 [seu usuário] — C:\\Apps\\App1.exe", restore);
        Assert.Contains("Devolver estes 12 programas", restore);
        Assert.Contains("outros 3 ficam para uma próxima restauração", restore);
        Assert.DoesNotContain("App13", restore);
        names[0].Machine = true;
        Assert.Contains("[todos os usuários]",
            StartupPresentation.RestoreConfirm(names));
        Assert.Equal("Programas restaurados.",
                     StartupPresentation.RestoreResult(new List<string>()));
        Assert.Equal("Não restaurados: A; B",
                     StartupPresentation.RestoreResult(new List<string> { "A", "B" }));
        string um = StartupPresentation.RestoreConfirm(new List<StartupBackup>
        {
            new() { Kind = "Run", Name = "Solo", Command = @"C:\Apps\Solo.exe" },
        });
        Assert.Contains("Devolver este programa", um);
        Assert.DoesNotContain("estes 1 programas", um);
    }

    [Fact]
    public void Inicializacao_FocoVoltaParaMesmaEntradaOuPosicao()
    {
        var keys = new[] { "a", "b", "c" };
        Assert.Equal(1, StartupPresentation.FocusIndex(keys, "b", -1));
        // Removida: quem deslizou para a posição recebe o foco.
        Assert.Equal(1, StartupPresentation.FocusIndex(keys, "sumiu", 1));
        // Última removida: foco na nova última, sem sair da lista.
        Assert.Equal(2, StartupPresentation.FocusIndex(keys, null, 9));
        Assert.Equal(-1, StartupPresentation.FocusIndex(keys, null, -1));
        Assert.Equal(-1, StartupPresentation.FocusIndex(
            Array.Empty<string>(), "a", 0));
        Assert.Equal(-1, StartupPresentation.FocusIndex(null, "a", 0));
        // Chave distingue mesma nome em fontes/comandos diferentes.
        Assert.NotEqual(
            StartupPresentation.EntryKey("App", "Registro", "a.exe"),
            StartupPresentation.EntryKey("App", "Pasta", "a.exe"));
    }

    [Fact]
    public void Startup_HistoricoResumosSemComando()
    {
        Assert.Equal("App foi ativado na inicialização do Windows.",
            StartupPresentation.HistoryToggle("App", true));
        Assert.Equal("App foi desativado na inicialização do Windows.",
            StartupPresentation.HistoryToggle("App", false));
        Assert.Equal("App foi removido da inicialização do Windows.",
            StartupPresentation.HistoryRemove("App"));
        Assert.Equal("1 programa restaurado na inicialização do Windows.",
            StartupPresentation.HistoryRestore(1, 0));
        Assert.Equal("3 programas restaurados na inicialização do Windows.",
            StartupPresentation.HistoryRestore(3, 0));
        Assert.Equal("2 programas restaurados na inicialização do Windows; " +
                     "1 não pôde ser restaurado.",
            StartupPresentation.HistoryRestore(2, 1));
        Assert.Equal("0 programas restaurados na inicialização do Windows; " +
                     "2 não puderam ser restaurados.",
            StartupPresentation.HistoryRestore(0, 2));
    }

    [Fact]
    public void Startup_HistoricoRegistradoNosTresHandlers()
    {
        string ui = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "MainWindow.Startup.cs"));
        int registros = ui.Split(
            "History.RecordSafe(\"sistema\", \"Inicialização\"").Length - 1;
        Assert.Equal(3, registros);
        // Nenhum registro da aba carrega o comando do programa.
        foreach (string linha in ui.Split('\n'))
            if (linha.Contains("RecordSafe", StringComparison.Ordinal))
                Assert.DoesNotContain("Command", linha);
        Assert.Contains("StartupPresentation.HistoryToggle(item.Name, turnOn)", ui);
        Assert.Contains("StartupPresentation.HistoryRemove(item.Name)", ui);
        Assert.Contains("StartupPresentation.HistoryRestore(restoredCount, failed.Count)", ui);
    }
}

