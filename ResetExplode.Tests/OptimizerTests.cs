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
            Assert.Equal("0 MB", new BackgroundApp { MemoryBytes = 0 }.MemoryText);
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

        var close = new CloseResult(new List<string> { "A" }, new List<string> { "B" });
        Assert.Equal(new[] { "A" }, close.Closed);
        Assert.Equal(new[] { "B" }, close.NotClosed);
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
}
