using Xunit;

namespace ResetExplode.Tests;

/// <summary>Mapa de navegação da janela.</summary>
public sealed class NavigationRulesTests
{
    [Fact]
    public void PaginasUnicasEVisibilidade()
    {
        Assert.Equal(21, NavigationRules.Pages.Length);
        Assert.Equal(NavigationRules.Pages.Length,
            NavigationRules.Pages.Distinct().Count());
        Assert.True(NavigationRules.IsVisible("PageDash", "PageDash"));
        Assert.False(NavigationRules.IsVisible("PageDash", "PageOc"));
        Assert.False(NavigationRules.IsVisible("PageDash", null));
    }

    [Fact]
    public void AcoesDeAbertura()
    {
        Assert.Equal(new[] { PageOpenAction.Dashboard },
            NavigationRules.OnOpen("PageDash"));
        Assert.Equal(new[] { PageOpenAction.Settings },
            NavigationRules.OnOpen("PageSettings"));
        Assert.Equal(
            new[] { PageOpenAction.OcGpuState, PageOpenAction.RecentErrors },
            NavigationRules.OnOpen("PageOc"));
        Assert.Equal(new[] { PageOpenAction.StressHardware },
            NavigationRules.OnOpen("PageStress"));
        Assert.Equal(new[] { PageOpenAction.Notebook },
            NavigationRules.OnOpen("PageSystem"));
        // Pelo nome: a prova guarda-primeiro precisa FALHAR por
        // assercao sobre a main sem a ligacao, nao por compilacao.
        Assert.Equal("MyHome",
            Assert.Single(NavigationRules.OnOpen("PageMyHome")).ToString());
        Assert.Equal(new[] { PageOpenAction.GamesFps },
            NavigationRules.OnOpen("PageGames"));
        Assert.Equal(new[] { PageOpenAction.UsbScan, PageOpenAction.MakerDrivers },
            NavigationRules.OnOpen("PageMakerPorts"));
        Assert.Empty(NavigationRules.OnOpen("PageMakerDrv"));
        Assert.Empty(NavigationRules.OnOpen("PageBottleneck"));
        Assert.Empty(NavigationRules.OnOpen("PageNotebook"));
        Assert.Equal(new[] { PageOpenAction.DiskHealth },
            NavigationRules.OnOpen("PageComponents"));
        Assert.Empty(NavigationRules.OnOpen("PageGpu"));
        Assert.Empty(NavigationRules.OnOpen("PageDisks"));
        Assert.Empty(NavigationRules.OnOpen("PageNet"));
        Assert.Empty(NavigationRules.OnOpen("desconhecida"));
        Assert.Empty(NavigationRules.OnOpen(null));
    }

    [Fact]
    public void TodaAcaoPertenceAAlgumaPagina()
    {
        var used = NavigationRules.Pages
            .SelectMany(p => NavigationRules.OnOpen(p)).ToHashSet();
        foreach (var action in Enum.GetValues<PageOpenAction>())
            if (action != PageOpenAction.None)
                Assert.Contains(action, used);
    }
}

