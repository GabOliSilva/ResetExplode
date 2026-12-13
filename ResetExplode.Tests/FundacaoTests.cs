using Xunit;

namespace ResetExplode.Tests;

public sealed class VdfTests
{
    [Fact]
    public void Parse_Serialize_PreservaEstruturaEValor()
    {
        const string texto = "\"UserLocalConfigStore\"\n{\n\t\"Software\"\n\t{\n\t\t\"Valve\"\n\t\t{\n\t\t\t\"Steam\"\n\t\t\t{\n\t\t\t\t\"apps\"\n\t\t\t\t{\n\t\t\t\t\t\"730\"\n\t\t\t\t\t{\n\t\t\t\t\t\t\"LaunchOptions\" \"-novid\"\n\t\t\t\t\t}\n\t\t\t\t}\n\t\t\t}\n\t\t}\n\t}\n}\n";
        VdfNode root = Vdf.Parse(texto);
        VdfNode? app = root.Child("UserLocalConfigStore")?.Child("Software")
            ?.Child("Valve")?.Child("Steam")?.Child("apps")?.Child("730");
        Assert.Equal("-novid", app?.Get("LaunchOptions"));
        Assert.Contains("\"LaunchOptions\"", Vdf.Serialize(root));
    }

    [Fact]
    public void Set_AtualizaSemDuplicar()
    {
        var node = new VdfNode();
        node.Set("LaunchOptions", "-a");
        node.Set("launchoptions", "-b");
        Assert.Equal("-b", node.Get("LaunchOptions"));
        Assert.Single(node.Items);
    }
}

public sealed class GameCatalogTests
{
    [Fact]
    public void Estimate_RespeitaTetoDaEngine()
    {
        var game = new GameInfo("Teste", "FPS", GpuRef: 1000, CpuCap: 1000, EngineCap: 144);
        FpsEstimate estimate = GameCatalog.Estimate(game, 100, 100, "1920x1080", "Alto", "Off");
        Assert.Equal(144, estimate.Avg);
        Assert.Equal(Bottleneck.Engine, estimate.Limiter);
    }

    [Fact]
    public void ShortNames_RemovemRuidoDoFabricante()
    {
        Assert.Equal("RTX 5070", GameCatalog.ShortGpuName("NVIDIA GeForce RTX 5070"));
        Assert.Equal("Ryzen 7 7700X", GameCatalog.ShortCpuName("AMD Ryzen 7 7700X 8-Core Processor"));
    }
}

public sealed class BottleneckTests
{
    [Theory]
    [InlineData(99.0, null, null, Limiter.Vram)]
    [InlineData(null, 96f, null, Limiter.Thermal)]
    [InlineData(null, null, 95f, Limiter.Gpu)]
    public void Classify_PriorizaLimitesCriticos(
        double? vram, float? cpuTemp, float? gpuLoad, Limiter expected)
    {
        var sample = new LoadSample(gpuLoad, null, null, null, vram, null, null, cpuTemp, false, null);
        Assert.Equal(expected, sample.Classify());
    }

    [Fact]
    public void Classify_SemTelemetria_NaoInventaGargalo()
    {
        var sample = new LoadSample(null, null, null, null, null, null, null, null, false, null);
        Assert.Equal(Limiter.Capped, sample.Classify());
    }
}

public sealed class RestoreAllTests
{
    [Fact]
    public void RestoreAll_FalhaParcial_PreservaBackup()
    {
        var settings = new AppSettings();
        settings.TweakBackup["x"] = "original";
        var tweak = new Tweak
        {
            Id = "x",
            Title = "Teste",
            Restore = _ => throw new InvalidOperationException("falha simulada"),
        };
        WindowsTweaks.RestoreResult result = WindowsTweaks.RestoreAll(new[] { tweak }, settings, _ => { });
        Assert.False(result.FullSuccess);
        Assert.True(settings.TweakBackup.ContainsKey("x"));
    }
}

public sealed class GuardasContencaoTests
{
    public static string RaizPublica()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "Nvml.cs")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("Raiz não encontrada.");
    }

    [Fact]
    public void Nvml_NaoDeclaraEscritaDeHardware()
    {
        string fonte = File.ReadAllText(Path.Combine(RaizPublica(), "Nvml.cs"));
        Assert.DoesNotContain("nvmlDeviceSet", fonte);
        Assert.DoesNotContain("nvmlDeviceReset", fonte);
    }

    [Fact]
    public void Corsair_DllSemAssinatura_NaoEhAceita()
    {
        string instalador = File.ReadAllText(Path.Combine(RaizPublica(), "CorsairSdkInstaller.cs"));
        string verificador = File.ReadAllText(Path.Combine(RaizPublica(), "AuthenticodeSigner.cs"));
        Assert.DoesNotContain("0x800B0100", instalador);
        Assert.Contains("AuthenticodeSigner.Verify", instalador);
        Assert.Contains("WTD_REVOKE_WHOLECHAIN", verificador);
    }
}

public sealed class RelatorioTests
{
    [Fact]
    public void Relatorio_AnonimizaMaquinaEExportaCsv()
    {
        var data = new ReportData
        {
            Sensors = new() { new ReportSensor("CPU", "Temperatura", "Core", "60 °C", "40 °C", "80 °C") },
        };
        Assert.Equal("Computador", data.Machine);
        Assert.Contains("sensor", ReportBuilder.Csv(data));
        Assert.DoesNotContain(Environment.MachineName, ReportBuilder.Json(data));
    }
}

public sealed class PrivilegioTests
{
    [Fact]
    public void Manifest_AppPrincipalSemAdministrador()
    {
        string raiz = GuardasContencaoTests.RaizPublica();
        string manifest = File.ReadAllText(Path.Combine(raiz, "app.manifest"));
        Assert.Contains("asInvoker", manifest);
        Assert.DoesNotContain("requireAdministrator", manifest);
        // DPI por monitor e Windows 10/11 declarados: sem isto o Windows
        // virtualiza escala/versão e a validação em DPI != 100% nem começa.
        Assert.Contains("PerMonitorV2", manifest);
        Assert.Contains("{8e0f7a12-bfb3-4fe8-b9a5-48fd50a15a9a}", manifest);
    }

    [Fact]
    public void Ajustes_SomenteHagsExigeAdministrador()
    {
        string[] admin = WindowsTweaks.All().Where(t => t.NeedsAdmin).Select(t => t.Id).ToArray();
        Assert.Equal(new[] { "hags" }, admin);
    }

    [Fact]
    public void RestoreNeedsAdmin_SoQuandoAjusteAdminFoiAlterado()
    {
        var settings = new AppSettings();
        Assert.False(WindowsTweaks.RestoreNeedsAdmin(WindowsTweaks.All(), settings));
        settings.TweakBackup["hags"] = "1";
        Assert.True(WindowsTweaks.RestoreNeedsAdmin(WindowsTweaks.All(), settings));
    }
}
