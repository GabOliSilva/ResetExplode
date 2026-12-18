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
    public void SelectionLocked_TravaCheckboxSemApagarSelecao()
    {
        var app = new InstallableApp { Name = "X", Selected = true };
        Assert.True(app.CanSelect);
        var notified = new List<string?>();
        app.PropertyChanged += (_, e) => notified.Add(e.PropertyName);

        app.SelectionLocked = true;
        Assert.False(app.CanSelect);
        Assert.True(app.Selected); // travar não desmarca a fila
        Assert.Contains(nameof(InstallableApp.CanSelect), notified);

        app.SelectionLocked = false;
        Assert.True(app.CanSelect);

        app.Installed = true;
        Assert.False(app.CanSelect);
        app.SelectionLocked = true;
        app.SelectionLocked = false;
        Assert.False(app.CanSelect); // instalado continua travado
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
        Assert.Equal("Não foi possível instalar. Confira a internet e tente de novo.", unknown.Message);
        Assert.DoesNotContain("0x", unknown.Message);
        Assert.DoesNotContain("linha útil do erro", unknown.Message);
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
        Assert.Equal(512, AppInstaller.StoredInstalledName(new string('a', 100_000))!.Length);
        Assert.Equal("Steam", AppInstaller.StoredInstalledName(" Steam "));
        Assert.Null(AppInstaller.StoredInstalledName("  "));
        Assert.False(AppInstaller.IsInstalled(new[] { "Steam" }, null));
        // Outro programa com o mesmo começo não marca instalado.
        Assert.False(AppInstaller.IsInstalled(new[] { "SteamTools" }, "Steam"));
        Assert.False(AppInstaller.IsInstalled(new[] { "Discordia" }, "Discord"));
        // Versão/variante depois do nome continua contando.
        Assert.True(AppInstaller.IsInstalled(new[] { "7-Zip 24.09 (x64)" }, "7-Zip"));
        Assert.True(AppInstaller.IsInstalled(new[] { "Google Chrome Beta" }, "Google Chrome"));
    }

    [Fact]
    public void TakeCapped_TetoBordasESemEnumerarAlem()
    {
        Assert.Equal(new[] { "a", "b" },
            AppInstaller.TakeCapped(new[] { "a", "b" }, 2, out bool exato));
        Assert.False(exato);
        Assert.Equal(new[] { "a", "b" },
            AppInstaller.TakeCapped(new[] { "a", "b", "c" }, 2, out bool acima));
        Assert.True(acima);
        Assert.Empty(AppInstaller.TakeCapped(new[] { "a" }, 0, out bool zero));
        Assert.True(zero);
        Assert.Empty(AppInstaller.TakeCapped(new[] { "a" }, -1, out bool negativo));
        Assert.True(negativo);
        Assert.Empty(AppInstaller.TakeCapped(
            Array.Empty<string>(), 5, out bool vazio));
        Assert.False(vazio);

        static IEnumerable<string> ExplodeAlem()
        {
            yield return "a";
            yield return "b";
            yield return "c"; // excedente: detectado sem enumerar além
            throw new InvalidOperationException("enumerou além do teto");
        }
        Assert.Equal(new[] { "a", "b" },
            AppInstaller.TakeCapped(ExplodeAlem(), 2, out bool truncado));
        Assert.True(truncado);
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(5000, false)]
    [InlineData(50000, false)]
    [InlineData(50001, true)]
    [InlineData(int.MaxValue, true)]
    [InlineData(-1, true)]
    public void RefuseRegistryScan_ContagemAbsurdaNaoMaterializa(int count, bool expected) =>
        Assert.Equal(expected, AppInstaller.RefuseRegistryScan(count));
}

public sealed class AppInstallerLastLineTests
{
    [Fact]
    public void UltimaLinhaDoWinget_NaoVaiParaATelaSoParaOLog()
    {
        var r = AppInstaller.InterpretExitCode(1,
            "erro em C:\\Users\\João Silva\\AppData\\Temp\\x.log");
        Assert.DoesNotContain("João Silva", r.Message);
        Assert.DoesNotContain("x.log", r.Message);
        // A última linha continua disponível, saneada, para o log local.
        string line = AppInstaller.LastLine(
            "erro em C:\\Users\\João Silva\\AppData\\Temp\\x.log");
        Assert.DoesNotContain("João Silva", line);
    }
}

