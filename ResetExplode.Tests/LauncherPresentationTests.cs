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
    public void NomeContextualDoBotaoJogar()
    {
        Assert.Equal("JOGAR Hades", LauncherPresentation.PlayName("Hades", tracking: false));
        Assert.Equal("PARAR ACOMPANHAMENTO de Hades",
            LauncherPresentation.PlayName(" Hades ", tracking: true));
        Assert.Equal("JOGAR", LauncherPresentation.PlayName(null, tracking: false));
        Assert.Equal("PARAR ACOMPANHAMENTO", LauncherPresentation.PlayName("  ", tracking: true));
        Assert.Contains("Iniciando Hades", LauncherPresentation.PlayStartAnnounce("Hades"));
        Assert.Contains("para o acompanhamento", LauncherPresentation.PlayStartAnnounce(null));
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

    [Fact]
    public void FiltroPreservaSelecao()
    {
        var games = new List<(string, string)>
        {
            ("Steam:1", "Counter-Strike"), ("Steam:2", "Dota"), ("Manual:x", "Meu Jogo"),
        };
        var all = LauncherPresentation.FilterGames(games, "  ", "Steam:2");
        Assert.Equal(new[] { 0, 1, 2 }, all.Indices);
        Assert.Equal(1, all.SelectedIndex);
        var filtered = LauncherPresentation.FilterGames(games, "counter", "Steam:2");
        Assert.Equal(new[] { 0 }, filtered.Indices);
        Assert.Equal(-1, filtered.SelectedIndex);
        var kept = LauncherPresentation.FilterGames(games, "jogo", "Manual:x");
        Assert.Equal(new[] { 2 }, kept.Indices);
        Assert.Equal(0, kept.SelectedIndex);
        Assert.Equal(-1, LauncherPresentation.FilterGames(games, null, null).SelectedIndex);
    }

    [Fact]
    public void ElevatedPlayConfirmText_ListaJogoEAuxiliares()
    {
        string text = LauncherPresentation.ElevatedPlayConfirmText(
            @"C:\Jogos\MeuJogo.exe",
            new[] { @"C:\Ferramentas\monitor.exe --minimizado", "  " });
        Assert.Contains(@"Jogo: C:\Jogos\MeuJogo.exe", text);
        Assert.Contains(@"Auxiliar: C:\Ferramentas\monitor.exe --minimizado", text);
        Assert.Contains("sem administrador", text);

        string semAuxiliar = LauncherPresentation.ElevatedPlayConfirmText(
            "steam://rungameid/730", null);
        Assert.Contains("Jogo: steam://rungameid/730", semAuxiliar);
        Assert.DoesNotContain("Auxiliar:", semAuxiliar);

        var muitos = Enumerable.Range(0, 25)
            .Select(i => $@"C:\Ferramentas\aux{i}.exe").ToList();
        string teto = LauncherPresentation.ElevatedPlayConfirmText(
            @"C:\Jogos\MeuJogo.exe", muitos);
        Assert.Contains("mais 5 auxiliares", teto);
        Assert.DoesNotContain("aux24.exe", teto);

        string longa = LauncherPresentation.ElevatedPlayConfirmText(
            @"C:\Jogos\" + new string('a', 400) + ".exe", null);
        Assert.Contains("...", longa);
        Assert.DoesNotContain(new string('a', 400), longa);
    }

    [Fact]
    public void ChipEManual()
    {
        var tags = new List<string?> { "normal", "high", null };
        Assert.Equal(1, LauncherPresentation.ChipIndex(tags, "high"));
        Assert.Equal(0, LauncherPresentation.ChipIndex(tags, "ausente"));
        Assert.Equal(2, LauncherPresentation.ChipIndex(tags, null));
        Assert.Equal(-1, LauncherPresentation.ChipIndex(new List<string?>(), "high"));
        var games = new List<(string, string)>
        {
            ("Steam", @"C:\jogo.exe"), ("Manual", @"C:\jogo.exe"),
        };
        Assert.Equal(1, LauncherPresentation.ManualGameIndex(games, @"C:\jogo.exe"));
        Assert.Equal(-1, LauncherPresentation.ManualGameIndex(games, @"C:\outro.exe"));
    }

    [Fact]
    public void EmptyListText_BuscaSemResultadoExplica()
    {
        Assert.Equal("Escolha um jogo na lista.",
            LauncherPresentation.EmptyListText("", 10, 10));
        Assert.Equal("Escolha um jogo na lista.",
            LauncherPresentation.EmptyListText("counter", 10, 1));
        Assert.Contains("Nenhum jogo encontrado para \"xyz\"",
            LauncherPresentation.EmptyListText(" xyz ", 10, 0));
        Assert.Contains("Apague a busca",
            LauncherPresentation.EmptyListText("xyz", 10, 0));
        Assert.Contains("ADICIONAR .EXE",
            LauncherPresentation.EmptyListText("xyz", 0, 0));
    }
}
