using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Transferência de preferências por allowlist: o arquivo nunca carrega
/// chave, backup de restauração, caminho local nem comando; a importação
/// valida esquema/tamanho/tipos e preserva os campos locais de execução.
/// </summary>
public sealed class SettingsTransferTests
{
    private static AppSettings Sample()
    {
        var settings = new AppSettings
        {
            HowManyFpsKeyProtected = "segredo-protegido",
            LightTheme = true,
            ThermalAlertsEnabled = false,
            BatteryAlertsEnabled = true,
            ResourceAlertsEnabled = false,
            SentinelEnabled = true,
            AutoUpdateEnabled = false,
            OverlayCorner = "BR",
            OverlayScale = 1.5,
            OverlayItems = new List<string> { "gpu_temp", "fps", "desconhecido" },
        };
        settings.TweakBackup["hags"] = "1";
        settings.ComDbBackup = new byte[] { 1, 2, 3 };
        settings.StartupRemoved.Add(new StartupBackup
        {
            Kind = "run",
            Name = "Programa",
        });
        settings.CustomGames.Add(new CustomGame
        {
            Name = "Manual",
            Exe = @"C:\Jogos\manual.exe",
            Args = "--segredo",
        });
        settings.GameProfiles["Steam:730"] = new GameProfile
        {
            Priority = "high",
            HighPerfPlan = true,
            GpuHigh = true,
            DisableFso = true,
            ExePath = @"C:\Jogos\cs2.exe",
            WinMode = "borderless",
            Res = "1920x1080",
            Hz = 240,
            Style = "source",
            Extra = "-token pessoal",
            Helpers = new List<HelperProgram>
            {
                new() { Path = @"C:\Ferramentas\ajuda.exe", Args = "--oculto" },
            },
        };
        settings.GameProfiles[@"Manual:C:\Jogos\manual.exe"] = new GameProfile
        {
            Priority = "above",
        };
        return settings;
    }

    [Fact]
    public void Exportar_SoLevaAllowlistSemSegredoCaminhoOuComando()
    {
        string json = SettingsTransfer.Export(Sample());

        Assert.Contains("\"esquema\": 1", json);
        Assert.Contains("\"Steam:730\"", json);
        Assert.Contains("\"temaClaro\": true", json);
        Assert.Contains("\"alertasRecurso\": false", json);
        Assert.Contains("\"sentinela\": true", json);
        Assert.Contains("\"atualizacaoAutomatica\": false", json);
        Assert.Contains("\"overlayItens\"", json);
        foreach (string forbidden in new[]
                 {
                     "HowManyFpsKeyProtected", "segredo-protegido",
                     "TweakBackup", "ComDbBackup", "StartupRemoved",
                     "CustomGames", "ExePath", "Helpers", "Extra",
                     @"C:\Jogos", @"C:\Ferramentas", "-token pessoal",
                     "--oculto", "Manual:",
                 })
            Assert.DoesNotContain(forbidden, json);
    }

    [Fact]
    public void Importar_IdaEVoltaPreservaCamposLocaisDeExecucao()
    {
        string json = SettingsTransfer.Export(Sample());
        Assert.True(SettingsTransfer.TryParse(json, out var parsed, out string error), error);
        Assert.NotNull(parsed);
        Assert.Equal(1, parsed!.ProfileCount);

        var target = new AppSettings
        {
            HowManyFpsKeyProtected = "chave-local",
            OverlayItems = new List<string> { "clock" },
        };
        target.TweakBackup["local"] = "0";
        target.GameProfiles["Steam:730"] = new GameProfile
        {
            ExePath = @"D:\Steam\cs2.exe",
            Extra = "-local",
            Helpers = new List<HelperProgram> { new() { Path = @"D:\ajuda.exe" } },
        };
        target.GameProfiles[@"Manual:D:\manual.exe"] = new GameProfile { Priority = "above" };

        parsed.ApplyTo(target, replaceProfiles: false);

        Assert.True(target.LightTheme);
        Assert.False(target.ThermalAlertsEnabled);
        Assert.False(target.ResourceAlertsEnabled);
        Assert.True(target.SentinelEnabled);
        Assert.False(target.AutoUpdateEnabled);
        Assert.Equal("BR", target.OverlayCorner);
        Assert.Equal(1.5, target.OverlayScale);
        Assert.Equal(new[] { "fps", "gpu_temp" }, target.OverlayItems);
        Assert.Equal("chave-local", target.HowManyFpsKeyProtected);
        Assert.Equal("0", target.TweakBackup["local"]);
        GameProfile profile = target.GameProfiles["Steam:730"];
        Assert.Equal("high", profile.Priority);
        Assert.Equal(240, profile.Hz);
        Assert.Equal(@"D:\Steam\cs2.exe", profile.ExePath);
        Assert.Equal("-local", profile.Extra);
        Assert.Single(profile.Helpers);
        Assert.True(target.GameProfiles.ContainsKey(@"Manual:D:\manual.exe"));
    }

    [Fact]
    public void Importar_ArquivoAntigoSemAlertasRecursoUsaPadraoLigado()
    {
        string json = SettingsTransfer.Export(Sample())
            .Replace("\"alertasRecurso\": false,", "", StringComparison.Ordinal);
        Assert.True(SettingsTransfer.TryParse(json, out var parsed, out string error), error);
        Assert.True(parsed!.ResourceAlertsEnabled);

        string invalido = SettingsTransfer.Export(Sample())
            .Replace("\"alertasRecurso\": false", "\"alertasRecurso\": \"não\"",
                StringComparison.Ordinal);
        Assert.False(SettingsTransfer.TryParse(invalido, out _, out _));

        // Atualização automática: arquivo antigo sem o campo vale
        // desligada — emenda declarada da MF-AUTOUPDATE-PADRAO: o padrão
        // antigo (ligada) contradizia a decisão F20/C-34 (desligada e
        // dormente até a primeira publicação manual).
        string semAtualizacao = SettingsTransfer.Export(Sample())
            .Replace("\"atualizacaoAutomatica\": false,", "", StringComparison.Ordinal);
        Assert.True(SettingsTransfer.TryParse(semAtualizacao, out var semCampo, out error), error);
        Assert.False(semCampo!.AutoUpdateEnabled);
        string atualizacaoInvalida = SettingsTransfer.Export(Sample())
            .Replace("\"atualizacaoAutomatica\": false",
                "\"atualizacaoAutomatica\": \"sim\"", StringComparison.Ordinal);
        Assert.False(SettingsTransfer.TryParse(atualizacaoInvalida, out _, out _));

        // Sentinela é opt-in: arquivo antigo sem o campo vale desligada.
        string semSentinela = SettingsTransfer.Export(Sample())
            .Replace("\"sentinela\": true,", "", StringComparison.Ordinal);
        Assert.True(SettingsTransfer.TryParse(semSentinela, out var antigo, out error), error);
        Assert.False(antigo!.SentinelEnabled);
    }

    [Fact]
    public void Importar_SubstituirRemoveSoPerfisTransferiveisAusentes()
    {
        string json = SettingsTransfer.Export(Sample());
        Assert.True(SettingsTransfer.TryParse(json, out var parsed, out _));
        var target = new AppSettings();
        target.GameProfiles["Steam:570"] = new GameProfile();
        target.GameProfiles[@"Manual:D:\manual.exe"] = new GameProfile();

        Action undo = parsed!.ApplyTo(target, replaceProfiles: true);

        Assert.True(target.GameProfiles.ContainsKey("Steam:730"));
        Assert.False(target.GameProfiles.ContainsKey("Steam:570"));
        Assert.True(target.GameProfiles.ContainsKey(@"Manual:D:\manual.exe"));

        undo();
        Assert.False(target.GameProfiles.ContainsKey("Steam:730"));
        Assert.True(target.GameProfiles.ContainsKey("Steam:570"));
        Assert.True(target.GameProfiles.ContainsKey(@"Manual:D:\manual.exe"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("não é json")]
    [InlineData("{}")]
    [InlineData("{\"esquema\":2,\"tipo\":\"reset-explode-preferencias\",\"preferencias\":{},\"perfisDeJogo\":{}}")]
    [InlineData("{\"esquema\":1,\"tipo\":\"outro\",\"preferencias\":{},\"perfisDeJogo\":{}}")]
    public void Importar_ArquivoInvalidoEhRecusado(string json)
    {
        Assert.False(SettingsTransfer.TryParse(json, out var parsed, out string error));
        Assert.Null(parsed);
        Assert.NotEmpty(error);
    }

    [Fact]
    public void Importar_TipoErradoEPerfilManualSaoRecusados()
    {
        string valid = SettingsTransfer.Export(Sample());
        string wrongType = valid.Replace("\"temaClaro\": true", "\"temaClaro\": \"sim\"", StringComparison.Ordinal);
        Assert.False(SettingsTransfer.TryParse(wrongType, out _, out _));

        string manual = valid.Replace("\"Steam:730\"", "\"Manual:C:\\\\Jogos\\\\manual.exe\"", StringComparison.Ordinal);
        Assert.False(SettingsTransfer.TryParse(manual, out _, out _));
    }

    [Fact]
    public void Importar_ValoresForaDaFaixaSaoSaneados()
    {
        string json = SettingsTransfer.Export(Sample())
            .Replace("\"overlayCanto\": \"BR\"", "\"overlayCanto\": \"MEIO\"", StringComparison.Ordinal)
            .Replace("\"overlayEscala\": 1.5", "\"overlayEscala\": 99", StringComparison.Ordinal)
            .Replace("\"prioridade\": \"high\"", "\"prioridade\": \"turbo\"", StringComparison.Ordinal)
            .Replace("\"hz\": 240", "\"hz\": -5", StringComparison.Ordinal);

        Assert.True(SettingsTransfer.TryParse(json, out var parsed, out string error), error);
        var target = new AppSettings();
        parsed!.ApplyTo(target, replaceProfiles: false);

        Assert.Equal("TL", target.OverlayCorner);
        Assert.Equal(2.0, target.OverlayScale);
        Assert.Equal("normal", target.GameProfiles["Steam:730"].Priority);
        Assert.Equal(0, target.GameProfiles["Steam:730"].Hz);
    }

    [Fact]
    public void Importar_ArquivoGrandeDemaisEhRecusado()
    {
        string json = new(' ', SettingsTransfer.MaxJsonChars + 1);
        Assert.False(SettingsTransfer.TryParse(json, out _, out string error));
        Assert.Contains("grande demais", error);
    }

    [Theory]
    [InlineData("Steam:730", true)]
    [InlineData("Epic Games:Fortnite", true)]
    [InlineData("GOG:123", true)]
    [InlineData("Ubisoft Connect:abc-1_2.3", true)]
    [InlineData(@"Manual:C:\Jogos\manual.exe", false)]
    [InlineData("Steam:../730", false)]
    [InlineData("Steam:", false)]
    [InlineData("Outra:730", false)]
    [InlineData(null, false)]
    public void ChaveDePerfil_SoLojaComIdentificadorPortatil(string? key, bool expected) =>
        Assert.Equal(expected, SettingsTransfer.IsSafeProfileKey(key));
    [Fact]
    public void Exportar_AcimaDoTeto_SinalizaOmitidosSemTruncarCalado()
    {
        var settings = new AppSettings();
        for (int i = 1; i <= SettingsTransfer.MaxProfiles + 1; i++)
            settings.GameProfiles["Steam:" + i] = new GameProfile();
        string json = SettingsTransfer.Export(settings, out int omitted);
        Assert.Equal(1, omitted);
        using var doc = System.Text.Json.JsonDocument.Parse(json);
        Assert.Equal(SettingsTransfer.MaxProfiles,
            doc.RootElement.GetProperty("perfisDeJogo").EnumerateObject().Count());
        // Dentro do teto, nada omitido.
        SettingsTransfer.Export(Sample(), out int omittedSample);
        Assert.Equal(0, omittedSample);
    }


    [Fact]
    public void MesclarAcimaDoTeto_ContaPerfisOmitidos()
    {
        var source = new AppSettings();
        for (int i = 0; i < 500; i++)
            source.GameProfiles[$"Steam:{10000 + i}"] = new GameProfile();
        string json = SettingsTransfer.Export(source, out int omittedExport);
        Assert.Equal(0, omittedExport);
        Assert.True(SettingsTransfer.TryParse(json, out var parsed, out string error), error);

        var target = new AppSettings();
        for (int i = 0; i < 900; i++)
            target.GameProfiles[$"Steam:{20000 + i}"] = new GameProfile();
        parsed!.ApplyTo(target, replaceProfiles: false, out int omitted);
        Assert.Equal(1000, target.GameProfiles.Count);
        Assert.Equal(400, omitted);
    }
}
