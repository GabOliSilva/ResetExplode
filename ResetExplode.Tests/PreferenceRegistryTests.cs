using System.Reflection;
using System.Text.Json.Serialization;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// MF-GUARDA-PROVENIENCIA-PREFS (E1-04, regra R-19): toda chave
/// booleana persistida do AppSettings está declarada no
/// PreferenceRegistry com padrão e natureza; troca de padrão tem
/// entrada no registro de migrações; e cada interruptor da interface
/// (e a importação confirmada) marca a proveniência em UserSetKeys —
/// é o que separa "foi o usuário" de "foi migração".
/// </summary>
public sealed class PreferenceRegistryTests
{
    private static List<PropertyInfo> ChavesBooleanasPersistidas() =>
        typeof(AppSettings)
            .GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p.PropertyType == typeof(bool))
            .Where(p => p.GetCustomAttribute<JsonIgnoreAttribute>() == null)
            .ToList();

    [Fact]
    public void Registro_CobreTodaChaveBooleanaPersistida_SemSobrarNemFaltar()
    {
        string[] persistidas = ChavesBooleanasPersistidas()
            .Select(p => p.Name).OrderBy(n => n, StringComparer.Ordinal).ToArray();
        string[] registradas = PreferenceRegistry.Keys
            .Select(k => k.Name).OrderBy(n => n, StringComparer.Ordinal).ToArray();
        Assert.Equal(persistidas, registradas);
    }

    [Fact]
    public void Registro_PadraoDeclaradoEoDaInstalacaoNova()
    {
        var fresh = new AppSettings();
        foreach (PreferenceKeyInfo key in PreferenceRegistry.Keys)
        {
            PropertyInfo prop = typeof(AppSettings).GetProperty(key.Name)!;
            Assert.Equal(key.Default, (bool)prop.GetValue(fresh)!);
        }
    }

    [Fact]
    public void Registro_SemChaveDuplicada()
    {
        Assert.Equal(PreferenceRegistry.Keys.Count,
            PreferenceRegistry.Keys.Select(k => k.Name).Distinct().Count());
    }

    [Fact]
    public void Migracoes_TodaEntradaApontaParaPreferenciaRealComDecisao()
    {
        Assert.NotEmpty(PreferenceRegistry.Migrations);
        foreach (PreferenceMigrationInfo m in PreferenceRegistry.Migrations)
        {
            PreferenceKeyInfo key = Assert.Single(
                PreferenceRegistry.Keys, k => k.Name == m.Key);
            Assert.True(key.IsUserPreference);
            Assert.NotEqual(m.OldDefault, m.NewDefault);
            Assert.Equal(m.NewDefault, key.Default);
            Assert.False(string.IsNullOrWhiteSpace(m.Decision));
        }
    }

    [Fact]
    public void Migracoes_ATrocaDaAtualizacaoAutomaticaEstaRegistrada()
    {
        PreferenceMigrationInfo m = Assert.Single(
            PreferenceRegistry.Migrations, x => x.Key == nameof(AppSettings.AutoUpdateEnabled));
        Assert.True(m.OldDefault);
        Assert.False(m.NewDefault);
        Assert.Contains("F20/C-34", m.Decision);
    }

    [Fact]
    public void MarkUserSet_RegistraUmaVezEAceitaConjuntoNulo()
    {
        var s = new AppSettings { UserSetKeys = null! };
        s.MarkUserSet(nameof(AppSettings.AutoUpdateEnabled));
        s.MarkUserSet(nameof(AppSettings.AutoUpdateEnabled));
        Assert.NotNull(s.UserSetKeys);
        Assert.Single(s.UserSetKeys);
        Assert.Contains(nameof(AppSettings.AutoUpdateEnabled), s.UserSetKeys);
    }

    [Fact]
    public void Importacao_MarcaProvenienciaDasChavesAplicadasEDesfazerRestaura()
    {
        string json = SettingsTransfer.Export(new AppSettings { AutoUpdateEnabled = true });
        Assert.True(SettingsTransfer.TryParse(json, out var parsed, out string error), error);
        var target = new AppSettings();
        Action undo = parsed!.ApplyTo(target, replaceProfiles: false);
        Assert.True(target.AutoUpdateEnabled);
        Assert.Contains(nameof(AppSettings.AutoUpdateEnabled), target.UserSetKeys);
        Assert.Contains(nameof(AppSettings.LightTheme), target.UserSetKeys);
        undo();
        Assert.False(target.AutoUpdateEnabled);
        Assert.DoesNotContain(nameof(AppSettings.AutoUpdateEnabled), target.UserSetKeys);
    }

    [Theory]
    [InlineData("MainWindow.xaml.cs", "MarkUserSet(nameof(AppSettings.LowModeEnabled))", 2)]
    [InlineData("MainWindow.xaml.cs", "MarkUserSet(nameof(AppSettings.LowModeChoiceMade))", 2)]
    [InlineData("MainWindow.Update.cs", "MarkUserSet(nameof(AppSettings.AutoUpdateEnabled))", 1)]
    [InlineData("MainWindow.Net.cs", "MarkUserSet(nameof(AppSettings.LightTheme))", 1)]
    [InlineData("MainWindow.History.cs", "MarkUserSet(nameof(AppSettings.ThermalAlertsEnabled))", 1)]
    [InlineData("MainWindow.History.cs", "MarkUserSet(nameof(AppSettings.BatteryAlertsEnabled))", 1)]
    [InlineData("MainWindow.History.cs", "MarkUserSet(nameof(AppSettings.ResourceAlertsEnabled))", 1)]
    [InlineData("MainWindow.History.cs", "MarkUserSet(nameof(AppSettings.SentinelEnabled))", 1)]
    public void Guarda_InterruptorMarcaProveniencia(string file, string trecho, int vezes)
    {
        string fonte = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), file));
        Assert.Equal(vezes, fonte.Split(trecho).Length - 1);
    }
}
