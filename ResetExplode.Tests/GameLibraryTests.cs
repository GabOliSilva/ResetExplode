using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Biblioteca de jogos: regras puras de filtro/URI/ordenação das lojas.
/// Não lê registro nem disco.
/// </summary>
public sealed class GameLibraryTests
{
    [Theory]
    [InlineData("4", true)]
    [InlineData("6", true)]
    [InlineData("1028", true)]
    [InlineData("2", false)]
    [InlineData("0", false)]
    [InlineData(null, true)]
    [InlineData("", true)]
    [InlineData("abc", true)]
    public void IsFullyInstalled_BitQuatroDaSteam(string? flags, bool expected) =>
        Assert.Equal(expected, GameLibrary.IsFullyInstalled(flags));

    [Theory]
    [InlineData("228980", "Qualquer", true)]
    [InlineData("123", "Steamworks Common Redistributables", true)]
    [InlineData("123", "proton 9.0", true)]
    [InlineData("123", "Steam Linux Runtime 3.0", true)]
    [InlineData("123", "Hades II", false)]
    [InlineData("123", "Protonaut", false)]
    [InlineData("123", "Protons", false)]
    [InlineData("123", "Proton", true)]
    [InlineData("123", "Proton Experimental", true)]
    [InlineData("123", "Steam Linux Runtime", true)]
    [InlineData("123", "Steamworks Commons", false)]
    [InlineData(null, null, false)]
    [InlineData("123", null, false)]
    public void IsSteamTool_FiltraRuntimes(string? id, string? name, bool expected) =>
        Assert.Equal(expected, GameLibrary.IsSteamTool(id, name));

    [Theory]
    [InlineData("730", true)]
    [InlineData("228980", true)]
    [InlineData("", false)]
    [InlineData(null, false)]
    [InlineData("730/extra", false)]
    [InlineData("730?parametro=1", false)]
    [InlineData(" 730", false)]
    [InlineData("12345678901", false)]
    public void IsSteamAppId_SoDigitos(string? id, bool expected) =>
        Assert.Equal(expected, GameLibrary.IsSteamAppId(id));

    [Fact]
    public void SteamLaunchUri_MontaOuNulo()
    {
        Assert.Equal("steam://rungameid/730", GameLibrary.SteamLaunchUri("730"));
        Assert.Null(GameLibrary.SteamLaunchUri("730/../../algo"));
    }

    [Fact]
    public void EpicLaunchUri_MontaOuNulo()
    {
        Assert.Equal(
            "com.epicgames.launcher://apps/ns%3Acat%3Aapp?action=launch&silent=true",
            GameLibrary.EpicLaunchUri("ns", "cat", "app"));
        Assert.Null(GameLibrary.EpicLaunchUri(null, "cat", "app"));
        Assert.Null(GameLibrary.EpicLaunchUri("ns", "", "app"));
        Assert.Null(GameLibrary.EpicLaunchUri("ns", "cat", null));
    }

    [Fact]
    public void UbisoftENormalizacao()
    {
        Assert.Equal("uplay://launch/1234/0", GameLibrary.UbisoftLaunchUri("1234"));
        Assert.Equal(@"C:\Jogos\Far Cry", GameLibrary.NormalizeInstallDir("C:/Jogos/Far Cry/"));
        Assert.Equal(@"C:\Jogos", GameLibrary.NormalizeInstallDir(@"C:\Jogos\\"));
        Assert.Null(GameLibrary.NormalizeInstallDir(null));
    }

    [Fact]
    public void LibGame_ChaveSubtituloEOrdenacao()
    {
        var steam = new LibGame { Store = "Steam", Id = "10", Name = "beta" };
        var epic = new LibGame { Store = "Epic Games", Id = "x", Name = "Alpha" };
        Assert.Equal("Steam:10", steam.Key);
        Assert.Equal("Steam", steam.Subtitle);
        Assert.True(steam.IsSteam);
        Assert.False(epic.IsSteam);
        var sorted = GameLibrary.SortByName(new[] { steam, epic });
        Assert.Equal(new[] { "Alpha", "beta" }, sorted.Select(g => g.Name));
    }

    [Fact]
    public void Deduplicate_MesmaChaveApareceUmaVez()
    {
        var a = new LibGame { Store = "Steam", Id = "10", Name = "Jogo" };
        var b = new LibGame { Store = "steam", Id = "10", Name = "Jogo (cópia)" };
        var c = new LibGame { Store = "Steam", Id = "11", Name = "Outro" };
        var result = GameLibrary.Deduplicate(new[] { a, b, c });
        Assert.Equal(2, result.Count);
        Assert.Equal("Jogo", result[0].Name);
    }

    [Fact]
    public void Uri_EscapaComponentesENormalizaRaiz()
    {
        Assert.Contains("ns%20x", GameLibrary.EpicLaunchUri("ns x", "cat", "app"));
        Assert.Equal("uplay://launch/a%2Fb/0", GameLibrary.UbisoftLaunchUri("a/b"));
        Assert.Equal(@"C:\", GameLibrary.NormalizeInstallDir(@"C:\"));
        Assert.Null(GameLibrary.NormalizeInstallDir("  "));
    }

    [Fact]
    public void IsUnderDirectory_NaoEscapaNemConfundePrefixo()
    {
        Assert.True(GameLibrary.IsUnderDirectory(@"C:\Jogos", @"C:\Jogos\Far Cry\jogo.exe"));
        Assert.False(GameLibrary.IsUnderDirectory(@"C:\Jogos", @"C:\Jogos\..\Windows\jogo.exe"));
        Assert.False(GameLibrary.IsUnderDirectory(@"C:\Jogos", @"C:\Jogos2\jogo.exe"));
    }

    [Fact]
    public void TakeCapped_TetoBordasESemEnumerarAlem()
    {
        var exact = GameLibrary.TakeCapped(new[] { "a", "b" }, 2, out bool t1);
        Assert.Equal(new[] { "a", "b" }, exact);
        Assert.False(t1);
        var over = GameLibrary.TakeCapped(new[] { "a", "b", "c" }, 2, out bool t2);
        Assert.Equal(new[] { "a", "b" }, over);
        Assert.True(t2);
        Assert.Empty(GameLibrary.TakeCapped(new[] { "a" }, 0, out bool t3));
        Assert.True(t3);
        Assert.Empty(GameLibrary.TakeCapped(new[] { "a" }, -1, out bool t4));
        Assert.True(t4);
        Assert.Empty(GameLibrary.TakeCapped(Array.Empty<string>(), 5, out bool t5));
        Assert.False(t5);
        // Para de enumerar ao detectar o excedente: o item seguinte ao
        // excedente nunca é pedido à fonte.
        static IEnumerable<string> ExplodeAfter()
        {
            yield return "a"; yield return "b"; yield return "c";
            throw new InvalidOperationException("enumerou além do teto");
        }
        Assert.Equal(new[] { "a", "b" },
            GameLibrary.TakeCapped(ExplodeAfter(), 2, out bool t6));
        Assert.True(t6);
    }

    [Fact]
    public async Task SteamShutdown_CanceladoAntes_NaoPedeFechamento()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => SteamInfo.ShutdownAsync(cts.Token));
    }

    [Theory]
    [InlineData(@"C:\Program Files (x86)\Steam", @"C:\Program Files (x86)\Steam")]
    [InlineData("C:/Program Files (x86)/Steam", @"C:\Program Files (x86)\Steam")]
    [InlineData(@"\\atacante\share\Steam", null)]
    [InlineData("//atacante/share/Steam", null)]
    [InlineData(@"Steam", null)]
    [InlineData(@"\Steam", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void ConfinedSteamPath_SoPastaLocalAbsoluta(
        string? raw, string? expected) =>
        Assert.Equal(expected, SteamInfo.ConfinedSteamPath(raw));
}
