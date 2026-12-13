using Xunit;

namespace ResetExplode.Tests;

/// <summary>Apresentação e regras puras do launcher.</summary>
public sealed class LauncherPresentationTests
{
    [Fact]
    public void PresetsEResumoDaVarredura()
    {
        Assert.Equal(6, LauncherPresentation.ExtraPresets.Length);
        Assert.Contains(LauncherPresentation.ExtraPresets,
            p => p.Token == "-allow_third_party_software" && p.Hint != null);
        Assert.Contains("Nenhum jogo encontrado", LauncherPresentation.ScanSummary(null));
        Assert.Equal("3 jogos · Steam 2 · Epic 1",
            LauncherPresentation.ScanSummary(new[] { "Steam", "Steam", "Epic" }));
        Assert.True(LauncherPresentation.IsDuplicateCustom(
            new[] { @"C:\Jogos\A.exe" }, @"c:\jogos\a.EXE"));
        Assert.False(LauncherPresentation.IsDuplicateCustom(
            new[] { @"C:\Jogos\A.exe" }, @"C:\Jogos\B.exe"));
    }

    [Fact]
    public void TextosDoPerfil()
    {
        Assert.Equal("Steam · C:\\Jogos", LauncherPresentation.Subtitle("Steam", "C:\\Jogos"));
        Assert.Equal("Opções atuais na Steam: (nenhuma)", LauncherPresentation.SteamNowText(null));
        Assert.Equal("Opções atuais na Steam: -novid", LauncherPresentation.SteamNowText("-novid"));
        Assert.Contains("APLICAR NAS OPÇÕES DA STEAM", LauncherPresentation.GraphicsNote(true, false));
        Assert.Contains("não aceita argumentos", LauncherPresentation.GraphicsNote(false, true));
        Assert.Contains("direto ao .exe", LauncherPresentation.GraphicsNote(false, false));
        Assert.Equal("Executável: C:\\a.exe", LauncherPresentation.ExeText("C:\\a.exe", false));
        Assert.Contains("detectado, confirme", LauncherPresentation.ExeText("C:\\a.exe", true));
        Assert.Contains("não identificado", LauncherPresentation.ExeText(null, true));
        Assert.Equal("(nenhum argumento)", LauncherPresentation.PreviewText(""));
        Assert.Equal("-novid", LauncherPresentation.PreviewText("-novid"));
    }

    [Fact]
    public void NormalizacaoDoPerfilESteam()
    {
        var profile = new GameProfile();
        LauncherPresentation.ApplyControls(profile, null, true, false, true,
            null, null, "144", null, "  -novid  ");
        Assert.Equal("normal", profile.Priority);
        Assert.True(profile.HighPerfPlan);
        Assert.Equal("default", profile.WinMode);
        Assert.Equal("default", profile.Res);
        Assert.Equal(144, profile.Hz);
        Assert.Equal("source", profile.Style);
        Assert.Equal("-novid", profile.Extra);
        LauncherPresentation.ApplyControls(profile, "high", false, false, false,
            "full", "1920x1080", "abc", "unity", "");
        Assert.Equal(0, profile.Hz);
        Assert.Contains("gravadas na Steam: -novid",
            LauncherPresentation.SteamAppliedText(null, "-novid"));
        Assert.Contains("limpas", LauncherPresentation.SteamAppliedText(null, ""));
        Assert.Equal("erro", LauncherPresentation.SteamAppliedText("erro", "-novid"));
        Assert.True(LauncherPresentation.ExeChanged(null, "C:\\a.exe"));
        Assert.False(LauncherPresentation.ExeChanged("C:\\A.exe", "c:\\a.exe"));
    }
}
