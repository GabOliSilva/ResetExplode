using System.Text.Json;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Configurações do usuário: padrões seguros, ida e volta em JSON (o mesmo
/// formato do settings.json) e a chave da API nunca gravada em texto puro.
/// Nenhum teste toca a pasta real de configurações.
/// </summary>
public sealed class AppSettingsTests
{
    [Fact]
    public void Padroes_SaoOsEsperados()
    {
        var settings = new AppSettings();
        Assert.Equal("TL", settings.OverlayCorner);
        Assert.Equal(1.0, settings.OverlayScale);
        Assert.Null(settings.OverlayItems); // null = itens padrão do catálogo
        Assert.False(settings.LightTheme);
        Assert.Empty(settings.BenchRuns);
        Assert.Empty(settings.BenchRecords);
        Assert.Empty(settings.TweakBackup);
        Assert.Empty(settings.GameProfiles);
        Assert.Empty(settings.CustomGames);
        Assert.Null(settings.HowManyFpsKey);
        Assert.Null(settings.LoadWarning);
    }

    [Fact]
    public void Json_IdaEVolta_PreservaPreferenciasEPerfis()
    {
        var settings = new AppSettings
        {
            LightTheme = true,
            OverlayCorner = "BR",
            OverlayScale = 1.5,
            OverlayItems = new List<string> { "fps", "gpu_temp" },
        };
        settings.TweakBackup["hags"] = "1";
        settings.TweakBackup["novo"] = null;
        settings.GameProfiles["730"] = new GameProfile
        {
            Priority = "high",
            WinMode = "borderless",
            Hz = 240,
            Helpers = new List<HelperProgram> { new() { Path = @"C:\Ferramentas\monitor.exe", Args = "--min" } },
        };
        settings.CustomGames.Add(new CustomGame { Name = "Meu jogo", Exe = @"D:\Jogos\jogo.exe", Args = "-windowed" });
        settings.BenchRecords.Add(new BenchRecord(new DateTime(2026, 12, 13), "gpu", 123.5, "resumo"));

        var restored = JsonSerializer.Deserialize<AppSettings>(JsonSerializer.Serialize(settings));
        Assert.NotNull(restored);
        Assert.True(restored!.LightTheme);
        Assert.Equal("BR", restored.OverlayCorner);
        Assert.Equal(1.5, restored.OverlayScale);
        Assert.Equal(new[] { "fps", "gpu_temp" }, restored.OverlayItems);
        Assert.Equal("1", restored.TweakBackup["hags"]);
        Assert.Null(restored.TweakBackup["novo"]);
        var profile = restored.GameProfiles["730"];
        Assert.Equal("high", profile.Priority);
        Assert.Equal(240, profile.Hz);
        Assert.Equal(@"C:\Ferramentas\monitor.exe", profile.Helpers[0].Path);
        Assert.Equal("Meu jogo", restored.CustomGames[0].Name);
        Assert.Equal(123.5, restored.BenchRecords[0].Score);
    }

    [Fact]
    public void ChaveDaApi_NuncaVaiEmTextoPuroParaOJson()
    {
        var settings = new AppSettings { HowManyFpsKey = "  chave-secreta-de-teste  " };
        Assert.NotNull(settings.HowManyFpsKeyProtected);
        Assert.Equal("chave-secreta-de-teste", settings.HowManyFpsKey); // espaços aparados, DPAPI ida e volta

        string json = JsonSerializer.Serialize(settings);
        Assert.DoesNotContain("chave-secreta-de-teste", json);
        Assert.Contains("HowManyFpsKeyProtected", json);

        var restored = JsonSerializer.Deserialize<AppSettings>(json);
        Assert.Equal("chave-secreta-de-teste", restored!.HowManyFpsKey);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void ChaveDaApi_VaziaLimpaAProtegida(string? value)
    {
        var settings = new AppSettings { HowManyFpsKey = "abc" };
        settings.HowManyFpsKey = value;
        Assert.Null(settings.HowManyFpsKeyProtected);
        Assert.Null(settings.HowManyFpsKey);
    }

    [Fact]
    public void ChaveProtegidaCorrompida_LeComoAusente()
    {
        var settings = new AppSettings { HowManyFpsKeyProtected = "não-é-base64!!!" };
        Assert.Null(settings.HowManyFpsKey);
    }

    [Fact]
    public void HelperProgram_DisplayMostraArquivoEArgumentos()
    {
        Assert.Equal("monitor.exe", new HelperProgram { Path = @"C:\Ferramentas\monitor.exe" }.Display);
        Assert.Equal("monitor.exe --min", new HelperProgram { Path = @"C:\Ferramentas\monitor.exe", Args = "--min" }.Display);
        Assert.True(new HelperProgram().CloseWithGame);
    }

    [Fact]
    public void GameProfile_PadroesNaoAlteramOJogo()
    {
        var profile = new GameProfile();
        Assert.Equal("normal", profile.Priority);
        Assert.Equal("default", profile.WinMode);
        Assert.Equal("default", profile.Res);
        Assert.Equal(0, profile.Hz);
        Assert.False(profile.HighPerfPlan);
        Assert.False(profile.GpuHigh);
        Assert.False(profile.DisableFso);
        Assert.Empty(profile.Helpers);
    }

    [Fact]
    public void Sanitize_JsonEditadoAMaoNaoEspalhaNuloNemValorAbsurdo()
    {
        var settings = System.Text.Json.JsonSerializer.Deserialize<AppSettings>("""
            {
              "BenchRuns": null,
              "BenchRecords": [null, {"Date":"2026-12-13T00:00:00","Test":null,"Score":10,"Summary":null}],
              "GameProfiles": {"jogo": null, "outro": {"Priority":"turbo","Hz":-5,"Helpers":null,"Extra":null}},
              "CustomGames": [null, {"Name":null,"Exe":null,"Args":null}],
              "StartupRemoved": null,
              "TweakBackup": null,
              "OverlayCorner": "MEIO",
              "OverlayScale": -3,
              "OverlayItems": ["fps", null, "", "fps"]
            }
            """)!.Sanitize();
        Assert.Empty(settings.BenchRuns);
        Assert.Single(settings.BenchRecords);
        Assert.Equal("", settings.BenchRecords[0].Test);
        Assert.Single(settings.GameProfiles);
        Assert.Equal("normal", settings.GameProfiles["outro"].Priority);
        Assert.Equal(0, settings.GameProfiles["outro"].Hz);
        Assert.Empty(settings.GameProfiles["outro"].Helpers);
        Assert.Single(settings.CustomGames);
        Assert.Equal("", settings.CustomGames[0].Exe);
        Assert.Empty(settings.StartupRemoved);
        Assert.Empty(settings.TweakBackup);
        Assert.Equal("TL", settings.OverlayCorner);
        Assert.Equal(0.5, settings.OverlayScale);
        Assert.Equal(new[] { "fps" }, settings.OverlayItems);
    }

    [Fact]
    public void SchemaVersion_LegadoMigraEFuturoAvisa()
    {
        var legado = JsonSerializer.Deserialize<AppSettings>("{}")!.Sanitize();
        Assert.Equal(AppSettings.CurrentSchemaVersion, legado.SchemaVersion);
        Assert.Null(legado.LoadWarning);

        var futuro = JsonSerializer.Deserialize<AppSettings>(
            "{\"SchemaVersion\": 99}")!.Sanitize();
        Assert.Equal(99, futuro.SchemaVersion);
        Assert.Contains("versão mais nova", futuro.LoadWarning);

        var negativo = JsonSerializer.Deserialize<AppSettings>(
            "{\"SchemaVersion\": -5}")!.Sanitize();
        Assert.Equal(AppSettings.CurrentSchemaVersion, negativo.SchemaVersion);
    }

    [Fact]
    public void Sanitize_ChavesQueColidemAposCorteNaoDerrubamAbertura()
    {
        string prefixo = new string('k', 128);
        var settings = new AppSettings();
        settings.TweakBackup[prefixo + "a"] = "1";
        settings.TweakBackup[prefixo + "b"] = "2";
        settings.GameProfiles[new string('g', 1024) + "a"] = new GameProfile();
        settings.GameProfiles[new string('g', 1024) + "b"] = new GameProfile();
        settings.Sanitize();
        Assert.Single(settings.TweakBackup);
        Assert.Single(settings.GameProfiles);
    }

    [Fact]
    public void Sanitize_BackupDeAjusteInvalidoEDescartado()
    {
        var settings = new AppSettings();
        settings.TweakBackup["power"] = "x /hibernate off";
        settings.TweakBackup["hags"] = "abc";
        settings.TweakBackup["gamemode"] = "<ausente>";
        settings.TweakBackup["gamedvr.a"] = "0";
        settings.TweakBackup["mouse.MouseSpeed"] = "999999999999";
        settings.TweakBackup["mouse.MouseThreshold1"] = "6";
        settings.TweakBackup["futuro"] = "qualquer";
        settings.Sanitize();
        Assert.False(settings.TweakBackup.ContainsKey("power"));
        Assert.False(settings.TweakBackup.ContainsKey("hags"));
        Assert.False(settings.TweakBackup.ContainsKey("mouse.MouseSpeed"));
        Assert.Equal("<ausente>", settings.TweakBackup["gamemode"]);
        Assert.Equal("0", settings.TweakBackup["gamedvr.a"]);
        Assert.Equal("6", settings.TweakBackup["mouse.MouseThreshold1"]);
        Assert.Equal("qualquer", settings.TweakBackup["futuro"]);
        settings.TweakBackup["power"] = "381b4222-f694-41f0-9685-ff5bb260df2e";
        settings.Sanitize();
        Assert.True(settings.TweakBackup.ContainsKey("power"));
    }

    [Fact]
    public void Sanitize_BenchFuturoForaEOrdemRecentePrimeiro()
    {
        // Âncora fixa em 2020: o item de +30 dias está no passado para
        // o relógio real, então ele só sai se o corte usar ESTA âncora
        // injetada — se a produção voltar a ler DateTime.Now, o teste
        // fica vermelho. Determinístico em qualquer data e fuso.
        var agora = new DateTime(2020, 6, 1, 12, 0, 0);
        var settings = new AppSettings();
        settings.BenchRuns.Add(new BenchRun(agora.AddDays(-2), 100, 50, false, "cpu"));
        settings.BenchRuns.Add(new BenchRun(agora.AddDays(30), 999, 999, false, "cpu"));
        settings.BenchRuns.Add(new BenchRun(agora.AddHours(-1), 110, 55, false, "cpu"));
        settings.BenchRecords.Add(new BenchRecord(new DateTime(1990, 1, 1), "gpu", 10, ""));
        settings.BenchRecords.Add(new BenchRecord(agora.AddDays(-1), "gpu", 20, ""));
        settings.Sanitize(agora);
        Assert.Equal(2, settings.BenchRuns.Count);
        Assert.Equal(110, settings.BenchRuns[0].Multi);
        Assert.Single(settings.BenchRecords);
        Assert.Equal(20, settings.BenchRecords[0].Score);
    }

    [Fact]
    public void Sanitize_CarimboAtualizacaoUsaAncoraInjetada()
    {
        // Âncora fixa em 2020: +3 dias está dentro da faixa para o
        // relógio real (2026), então o carimbo só some se o corte usar
        // ESTA âncora — se voltar a ler DateTime.UtcNow, fica vermelho.
        var agora = new DateTime(2020, 6, 1, 12, 0, 0);
        var settings = new AppSettings
        {
            LastUpdateCheckUtc = new DateTime(2020, 6, 4, 12, 0, 0, DateTimeKind.Utc),
        };
        settings.Sanitize(agora);
        Assert.Null(settings.LastUpdateCheckUtc);
        // Controle: +1 dia em relação à âncora segue dentro da faixa.
        var dentro = new AppSettings
        {
            LastUpdateCheckUtc = new DateTime(2020, 6, 2, 12, 0, 0, DateTimeKind.Utc),
        };
        dentro.Sanitize(agora);
        Assert.NotNull(dentro.LastUpdateCheckUtc);
    }

    [Fact]
    public void Sanitize_ExperimentosUsamAncoraInjetada()
    {
        // Experimento de 2019: mantido pela âncora de 2020 (janela de
        // 5 anos do PowerExperiment.Sanitize), descartado pelo relógio
        // real — só fica se o Sanitize usar a âncora injetada.
        var agora = new DateTime(2020, 6, 1, 12, 0, 0);
        var settings = new AppSettings();
        settings.PowerExperiments.Add(new PowerExperimentRun(
            "backup", new DateTimeOffset(2019, 6, 1, 12, 0, 0, TimeSpan.Zero),
            null, ExperimentOutcome.Estavel, "", 0));
        settings.Sanitize(agora);
        Assert.Single(settings.PowerExperiments);
    }

    [Fact]
    public void IsLink_PastaComumNaoEAusenteNaoE()
    {
        string dir = Path.Combine(Path.GetTempPath(),
            "re-test-" + Guid.NewGuid().ToString("N"));
        Assert.False(AppSettings.IsLink(dir)); // ausente
        Directory.CreateDirectory(dir);
        try { Assert.False(AppSettings.IsLink(dir)); }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void EnsureSubfolder_CriaNiveisERecusaSegmentoInvalido()
    {
        string raiz = Path.Combine(Path.GetTempPath(),
            "re-test-" + Guid.NewGuid().ToString("N"));
        try
        {
            string criada = AppSettings.EnsureSubfolderIn(
                raiz, "atualizacao", "0.17.39");
            Assert.Equal(Path.Combine(raiz, "atualizacao", "0.17.39"), criada);
            Assert.True(Directory.Exists(criada));
            // Idempotente: pasta comum já existente não é recusada.
            Assert.Equal(criada, AppSettings.EnsureSubfolderIn(
                raiz, "atualizacao", "0.17.39"));
            foreach (string[] invalido in new[]
            {
                Array.Empty<string>(), new[] { "" }, new[] { " " },
                new[] { "." }, new[] { ".." }, new[] { "a/b" },
                new[] { "a\\b" }, new[] { "fim." }, new[] { "fim " },
            })
                Assert.Throws<ArgumentException>(() =>
                    AppSettings.EnsureSubfolderIn(raiz, invalido));
        }
        finally
        {
            if (Directory.Exists(raiz)) Directory.Delete(raiz, true);
        }
    }

    [Fact]
    public void EnsureSubfolder_SubpastaLinkRecusadaSemGravarNoAlvo()
    {
        string raiz = Path.Combine(Path.GetTempPath(),
            "re-test-" + Guid.NewGuid().ToString("N"));
        string alvo = Path.Combine(Path.GetTempPath(),
            "re-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(raiz);
        Directory.CreateDirectory(alvo);
        string link = Path.Combine(raiz, "Startup");
        bool criado = false;
        try
        {
            try { Directory.CreateSymbolicLink(link, alvo); criado = true; }
            catch (Exception ex) when (ex is UnauthorizedAccessException
                or IOException or PlatformNotSupportedException)
            {
                return; // sem privilégio de link aqui; guarda cobre
            }
            Assert.Throws<IOException>(() =>
                AppSettings.EnsureSubfolderIn(raiz, "Startup"));
            Assert.Throws<IOException>(() =>
                AppSettings.EnsureSubfolderIn(raiz, "Startup", "dentro"));
            Assert.Empty(Directory.EnumerateFileSystemEntries(alvo));
        }
        finally
        {
            if (criado) Directory.Delete(link, false);
            if (Directory.Exists(raiz)) Directory.Delete(raiz, true);
            if (Directory.Exists(alvo)) Directory.Delete(alvo, true);
        }
    }

    [Fact]
    public void EnsureNotLinkFile_ArquivoComumEAusentePassam()
    {
        string dir = Path.Combine(Path.GetTempPath(),
            "re-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            AppSettings.EnsureNotLinkFile(Path.Combine(dir, "ausente.json"));
            string comum = Path.Combine(dir, "settings.json");
            File.WriteAllText(comum, "{}");
            AppSettings.EnsureNotLinkFile(comum);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void IsLink_LinkDePastaEReconhecido()
    {
        string alvo = Path.Combine(Path.GetTempPath(),
            "re-test-" + Guid.NewGuid().ToString("N"));
        string link = Path.Combine(Path.GetTempPath(),
            "re-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(alvo);
        bool criado = false;
        try
        {
            try { Directory.CreateSymbolicLink(link, alvo); criado = true; }
            catch (Exception ex) when (ex is UnauthorizedAccessException
                or IOException or PlatformNotSupportedException)
            {
                return; // sem privilégio de link aqui; guarda cobre
            }
            Assert.True(AppSettings.IsLink(link));
        }
        finally
        {
            if (criado) Directory.Delete(link, false);
            if (Directory.Exists(alvo)) Directory.Delete(alvo, true);
        }
    }

    [Fact]
    public void TweakBackup_MutacaoEmFundoNaoDerrubaSerializacao()
    {
        // Aplicar/restaurar ajuste muta o backup em thread de fundo
        // enquanto Save serializa na UI: sem trava, a serialização
        // enumerava o dicionário em mutação e lançava
        // InvalidOperationException ("Collection was modified").
        var settings = new AppSettings();
        Parallel.For(0, 200, i =>
        {
            settings.SetTweakBackup("chave" + i, i.ToString(
                System.Globalization.CultureInfo.InvariantCulture));
            string json = settings.SerializeForSave();
            Assert.Contains("TweakBackup", json, StringComparison.Ordinal);
            Assert.True(settings.HasTweakBackup("chave" + i));
        });
        Assert.Equal(200, settings.TweakBackupCount);
        settings.ClearTweakBackup();
        Assert.Equal(0, settings.TweakBackupCount);
        Assert.Null(settings.GetTweakBackup("chave0"));
    }
}

public sealed class AppSettingsCorruptedPruneGuardTests
{
    [Fact]
    public void Corrompido_PodaETetoDeCopia()
    {
        string source = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "AppSettings.cs"));
        Assert.Contains("HistoryStore.PruneCorruptedCopies(FilePath)", source);
        Assert.Contains("4_000_000", source);
    }
}
