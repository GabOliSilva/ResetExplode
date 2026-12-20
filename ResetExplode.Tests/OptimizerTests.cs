using System.Globalization;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Otimizador: quem nunca pode ser fechado (sistema/segurança/o próprio app),
/// quem é sugerido fechar durante o jogo e a formatação da memória.
/// Não lista nem fecha processo algum.
/// </summary>
public sealed class OptimizerTests
{
    [Theory]
    [InlineData("svchost")]
    [InlineData("SVCHOST")]
    [InlineData("explorer")]
    [InlineData("MsMpEng")]
    [InlineData("ResetExplode")]
    [InlineData("dwm")]
    [InlineData("lsass")]
    public void IsProtected_ProcessosDoSistema(string name) =>
        Assert.True(Optimizer.IsProtected(name));

    [Theory]
    [InlineData("chrome")]
    [InlineData("Discord")]
    [InlineData("")]
    [InlineData(null)]
    public void IsProtected_ProgramasComunsNao(string? name) =>
        Assert.False(Optimizer.IsProtected(name));

    [Theory]
    [InlineData("OneDrive")]
    [InlineData("onedrive")]
    [InlineData("Dropbox")]
    [InlineData("Widgets")]
    public void SuggestedDetail_SegurosDeFecharTemDescricao(string name)
    {
        var detail = Optimizer.SuggestedDetail(name);
        Assert.False(string.IsNullOrWhiteSpace(detail));
        // Nenhum sugerido pode ser protegido ao mesmo tempo.
        Assert.False(Optimizer.IsProtected(name));
    }

    [Theory]
    [InlineData("chrome")]
    [InlineData("svchost")]
    [InlineData("")]
    [InlineData(null)]
    public void SuggestedDetail_DemaisRetornamNulo(string? name) =>
        Assert.Null(Optimizer.SuggestedDetail(name));

    [Fact]
    public void BackgroundApp_MemoryTextEmMegabytes()
    {
        var previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("pt-BR");
            Assert.Equal("0 MB", new BackgroundApp { MemoryBytes = 0L }.MemoryText);
            Assert.Equal("—", new BackgroundApp { MemoryBytes = null }.MemoryText);
            Assert.Equal("512 MB", new BackgroundApp { MemoryBytes = 512L * 1048576 }.MemoryText);
            Assert.Equal("1.024 MB", new BackgroundApp { MemoryBytes = 1024L * 1048576 }.MemoryText);
        }
        finally { CultureInfo.CurrentCulture = previous; }
    }

    [Fact]
    public void BackgroundApp_SelectedNotificaMudanca()
    {
        var app = new BackgroundApp();
        var notified = new List<string?>();
        app.PropertyChanged += (_, e) => notified.Add(e.PropertyName);
        app.Selected = true;
        Assert.True(app.Selected);
        Assert.Equal(new string?[] { nameof(BackgroundApp.Selected) }, notified);
    }

    [Fact]
    public void Resultados_PreservamCampos()
    {
        var cleanup = new CleanupResult(1024, 3, true, null);
        Assert.Equal(1024, cleanup.FreedBytes);
        Assert.Equal(3, cleanup.Trimmed);
        Assert.True(cleanup.StandbyPurged);
        Assert.Equal(0, cleanup.Skipped);
        Assert.Equal(5, new CleanupResult(1024, 3, true, null, 5).Skipped);

        var close = new CloseResult(new List<string> { "A" }, new List<string> { "B" });
        Assert.Equal(new[] { "A" }, close.Closed);
        Assert.Equal(new[] { "B" }, close.NotClosed);
    }

    [Fact]
    public void MatchesIdentity_SoOProcessoListado()
    {
        Assert.True(Optimizer.MatchesIdentity(100, 500, 100, 500, 1, 1, "App", "app"));
        // PID reusado: mesmo PID, início diferente.
        Assert.False(Optimizer.MatchesIdentity(100, 500, 100, 900, 1, 1, "App", "App"));
        // Outra sessão ou outro nome nunca casa.
        Assert.False(Optimizer.MatchesIdentity(100, 500, 100, 500, 2, 1, "App", "App"));
        Assert.False(Optimizer.MatchesIdentity(100, 500, 100, 500, 1, 1, "Outro", "App"));
        Assert.False(Optimizer.MatchesIdentity(0, 0, 0, 0, 1, 1, "App", "App"));
        // Início ilegível de um lado: PID+nome+sessão decidem.
        Assert.True(Optimizer.MatchesIdentity(100, 0, 100, 500, 1, 1, "App", "App"));
    }

    [Fact]
    public void CloseApps_NaoReconsultaPorNome()
    {
        string raiz = GuardasContencaoTests.RaizPublica();
        string optimizer = File.ReadAllText(Path.Combine(raiz, "Optimizer.cs"));
        Assert.DoesNotContain("GetProcessesByName", optimizer);
        Assert.Contains("MatchesIdentity", optimizer);
    }

    [Fact]
    public void CloseApps_MataArvoreInteiraDosSugeridos()
    {
        // Guarda estrutural (padrão da casa, como CloseApps_NaoReconsultaPorNome):
        // o único Kill de CloseApps precisa encerrar a ARVORE do processo
        // sugerido — filho de lançador/cmd sobreviveria a um Kill() simples
        // e o app ainda seria contado como fechado. Teste de comportamento
        // com pai/filho real não entra: dependeria de processos reais no CI
        // (Windows, timing de encerramento) e guarda frágil é pior que esta.
        string raiz = GuardasContencaoTests.RaizPublica();
        string optimizer = File.ReadAllText(Path.Combine(raiz, "Optimizer.cs"));
        int inicio = optimizer.IndexOf(
            "public static CloseResult CloseApps", StringComparison.Ordinal);
        int fim = optimizer.IndexOf(
            "public static CleanupResult CleanMemory", StringComparison.Ordinal);
        Assert.True(inicio >= 0 && fim > inicio);
        string metodo = optimizer[inicio..fim];
        Assert.Contains("Kill(entireProcessTree: true)", metodo);
        Assert.DoesNotContain(".Kill()", metodo);
    }

    [Fact]
    public void CloseApps_Cancelado_DevolveParcialSemFecharNada()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var apps = new[]
        {
            new BackgroundApp { ProcessName = "inexistente-reset-explode", Title = "X" },
        };
        var r = Optimizer.CloseApps(apps, cts.Token);
        Assert.Empty(r.Closed);
        Assert.Empty(r.NotClosed);
        Assert.ThrowsAny<OperationCanceledException>(
            () => Optimizer.CleanMemory(cts.Token));
    }

    [Fact]
    public void SumReadings_SemLeituraNaoViraZero()
    {
        Assert.Null(Optimizer.SumReadings(new long?[] { null, null }));
        Assert.Null(Optimizer.SumReadings(Array.Empty<long?>()));
        Assert.Null(Optimizer.SumReadings(null));
        Assert.Equal(300L, Optimizer.SumReadings(
            new long?[] { null, 100, 200 }));
        Assert.Equal(0L, Optimizer.SumReadings(new long?[] { 0 }));
        Assert.Equal(long.MaxValue, Optimizer.SumReadings(
            new long?[] { long.MaxValue - 1, 10 }));
    }

    [Theory]
    [InlineData("chrome", false, true)]
    [InlineData("Discord", false, true)]
    [InlineData("explorer", false, false)]
    [InlineData("MsMpEng", false, false)]
    [InlineData("ResetExplode", false, false)]
    [InlineData("chrome", true, false)]
    [InlineData("jogo", true, false)]
    [InlineData("", false, false)]
    [InlineData(null, false, false)]
    public void ShouldTrim_SoSegundoPlanoComum(string? name, bool foreground, bool expected) =>
        Assert.Equal(expected, Optimizer.ShouldTrim(name, foreground));

    [Fact]
    public void CleanMemory_PulaProtegidosEPrimeiroPlano()
    {
        string raiz = GuardasContencaoTests.RaizPublica();
        string optimizer = File.ReadAllText(Path.Combine(raiz, "Optimizer.cs"));
        Assert.Contains("ShouldTrim(p.ProcessName, p.Id == foreground)", optimizer);
        Assert.Contains("GetForegroundWindow", optimizer);
    }
}
