using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Instalador de apps via winget: catálogo, argumentos, códigos de saída e
/// detecção de já instalado. Não executa o winget.
/// </summary>
public sealed class AppInstallerTests
{
    [Fact]
    public void Catalog_Integridade()
    {
        var catalog = AppInstaller.Catalog();
        Assert.NotEmpty(catalog);
        Assert.All(catalog, a =>
        {
            Assert.False(string.IsNullOrWhiteSpace(a.Name));
            Assert.False(string.IsNullOrWhiteSpace(a.Description));
            Assert.Contains(".", a.WingetId);
            Assert.False(string.IsNullOrWhiteSpace(a.DisplayPrefix));
        });
        Assert.Equal(catalog.Count, catalog.Select(a => a.WingetId).Distinct().Count());
        Assert.Equal(catalog.Count, catalog.Select(a => a.Name).Distinct().Count());
    }

    [Fact]
    public void WingetArgs_InstalarEAtualizar()
    {
        Assert.Equal(
            "install --id Valve.Steam -e --source winget --silent --accept-package-agreements --accept-source-agreements --disable-interactivity",
            AppInstaller.WingetArgs("Valve.Steam", upgrade: false));
        Assert.StartsWith("upgrade --id Valve.Steam ", AppInstaller.WingetArgs("Valve.Steam", upgrade: true));
    }

    [Fact]
    public void InterpretExitCode_CodigosConhecidos()
    {
        Assert.Equal((true, "Instalado."), AppInstaller.InterpretExitCode(0, ""));
        Assert.True(AppInstaller.InterpretExitCode(unchecked((int)0x8A15002B), "").Ok);
        Assert.True(AppInstaller.InterpretExitCode(unchecked((int)0x8A150061), "").Ok);
        Assert.Contains("não encontrado", AppInstaller.InterpretExitCode(unchecked((int)0x8A150014), "").Message);
        Assert.Contains("download", AppInstaller.InterpretExitCode(unchecked((int)0x8A150008), "").Message);
        var unknown = AppInstaller.InterpretExitCode(1, "linha útil do erro");
        Assert.False(unknown.Ok);
        Assert.Contains("0x00000001", unknown.Message);
        Assert.Contains("linha útil do erro", unknown.Message);
        Assert.False(AppInstaller.InterpretExitCode(-1, null).Ok);
    }

    [Fact]
    public void LastLine_IgnoraProgresso()
    {
        Assert.Equal("Erro final", AppInstaller.LastLine("baixando\n 10 MB / 20 MB\n----\nErro final\n"));
        Assert.Equal("", AppInstaller.LastLine(""));
        Assert.Equal("", AppInstaller.LastLine("█▒▒▒\n|/-\\"));
    }

    [Fact]
    public void ApplyInstalled_MarcaEDesmarca()
    {
        var steam = new InstallableApp { Name = "Steam", DisplayPrefix = "Steam", Selected = true };
        var chrome = new InstallableApp { Name = "Chrome", DisplayPrefix = "Google Chrome", Selected = true };
        AppInstaller.ApplyInstalled(new[] { steam, chrome }, new[] { "steam", "Outro app" });
        Assert.True(steam.Installed);
        Assert.False(steam.Selected);
        Assert.False(steam.CanSelect);
        Assert.False(chrome.Installed);
        Assert.True(chrome.Selected);
        Assert.False(AppInstaller.IsInstalled(new[] { "Steam" }, ""));
        Assert.False(AppInstaller.IsInstalled(new[] { "Steam" }, null));
    }
}
