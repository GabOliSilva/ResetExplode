using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Frente MF-AJUSTES-SINCRONIA (rodízio de 2026-12-22, análise das
/// 23:57): no print dos Ajustes, "Temperatura sustentada" e
/// "Recursos" mostravam a pílula "Ativo" com o interruptor da mesma
/// linha DESLIGADO. Causa provada por leitura: a sincronização dos
/// interruptores com as preferências salvas só acontecia dentro de
/// RefreshHistory (página do Histórico) — abrir os Ajustes antes do
/// Histórico mostrava os padrões do XAML (interruptores desligados,
/// pílulas "Ativo" visíveis), porque NavigationRules.OnOpen não
/// tinha ação para PageSettings. Sentinela e Modo Low só pareciam
/// certos por coincidência com os padrões. Guardas estruturais: a
/// página de Ajustes sincroniza ao abrir, pelo mesmo caminho que o
/// Histórico usa, cobrindo os seis interruptores.
/// </summary>
public sealed class SettingsSyncGuardTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static string Fonte(string rel) =>
        File.ReadAllText(Path.Combine(Raiz, rel)).Replace("\r\n", "\n");

    private static string Corpo(string fonte, string assinatura)
    {
        int i = fonte.IndexOf(assinatura, StringComparison.Ordinal);
        Assert.True(i >= 0, assinatura);
        int abre = fonte.IndexOf('{', i);
        int prof = 0;
        for (int j = abre; j < fonte.Length; j++)
        {
            if (fonte[j] == '{') prof++;
            else if (fonte[j] == '}' && --prof == 0) return fonte[abre..(j + 1)];
        }
        throw new InvalidOperationException(assinatura);
    }

    [Fact]
    public void MapaDeNavegacao_AjustesTemAcaoDeSincronia()
    {
        string fonte = Fonte("NavigationRules.cs");
        Assert.Contains("Settings,", fonte, StringComparison.Ordinal);
        Assert.Contains("\"PageSettings\" => new[] { PageOpenAction.Settings }",
            fonte, StringComparison.Ordinal);
    }

    [Fact]
    public void AberturaDaPagina_ChamaASincronia()
    {
        string fonte = Fonte("MainWindow.xaml.cs");
        Assert.Contains("case PageOpenAction.Settings: SyncSettingsControls(); break;",
            fonte, StringComparison.Ordinal);
    }

    [Fact]
    public void Sincronia_CobreOsSeisInterruptoresERepintaAsPilulas()
    {
        string corpo = Corpo(Fonte("MainWindow.History.cs"),
            "private void SyncSettingsControls()");
        foreach (string atribuicao in new[]
        {
            "ChkThermalAlerts.IsChecked = _settings.ThermalAlertsEnabled;",
            "ChkBatteryAlerts.IsChecked = _settings.BatteryAlertsEnabled;",
            "ChkResourceAlerts.IsChecked = _settings.ResourceAlertsEnabled;",
            "ChkSentinel.IsChecked = _settings.SentinelEnabled;",
            "ChkAutoUpdate.IsChecked = _settings.AutoUpdateEnabled;",
            "ChkLowMode.IsChecked = _settings.LowModeEnabled;",
            "RefreshSettingsPills();",
        })
            Assert.Contains(atribuicao, corpo, StringComparison.Ordinal);
    }

    [Fact]
    public void Historico_ReaproveitaAMesmaSincronia()
    {
        string corpo = Corpo(Fonte("MainWindow.History.cs"),
            "private void RefreshHistory(bool anunciar = false)");
        Assert.Contains("SyncSettingsControls();", corpo, StringComparison.Ordinal);
        // A cópia solta das atribuições não volta ao RefreshHistory:
        // uma única fonte de verdade para interruptor e pílula.
        Assert.DoesNotContain("ChkThermalAlerts.IsChecked", corpo, StringComparison.Ordinal);
    }
}
