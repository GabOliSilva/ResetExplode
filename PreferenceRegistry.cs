namespace ResetExplode;

/// <summary>
/// Uma chave booleana persistida do <see cref="AppSettings"/>:
/// nome, padrão de instalação nova e se é preferência do usuário
/// (interruptor) ou estado interno (carimbo de migração e afins).
/// </summary>
public sealed record PreferenceKeyInfo(string Name, bool Default, bool IsUserPreference);

/// <summary>
/// Uma troca de padrão já acontecida: chave, padrão antigo, padrão
/// novo e a decisão que mandou. Troca de padrão sem entrada aqui e
/// sem migração é o defeito que o E1-04 provou na atualização
/// automática (a #1322 mudou o padrão e não migrou o arquivo).
/// </summary>
public sealed record PreferenceMigrationInfo(string Key, bool OldDefault, bool NewDefault, string Decision);

/// <summary>
/// MF-GUARDA-PROVENIENCIA-PREFS (E1-04, regra R-19: preferência nunca
/// muda de significado em silêncio entre versões). Este registro é a
/// lista declarada de TODAS as chaves booleanas persistidas: a guarda
/// de suíte compara com a reflexão do AppSettings — chave nova sem
/// entrada aqui quebra o teste, e a entrada obriga a declarar padrão
/// e natureza. Junto vive o registro das trocas de padrão
/// (<see cref="Migrations"/>): trocar um padrão exige, na mesma PR,
/// entrada aqui, a migração e o teste. A proveniência de toque do
/// usuário vive em <see cref="AppSettings.UserSetKeys"/>.
/// </summary>
public static class PreferenceRegistry
{
    public static IReadOnlyList<PreferenceKeyInfo> Keys { get; } = new[]
    {
        new PreferenceKeyInfo(nameof(AppSettings.LightTheme), false, true),
        new PreferenceKeyInfo(nameof(AppSettings.LowModeEnabled), false, true),
        new PreferenceKeyInfo(nameof(AppSettings.LowModeChoiceMade), false, true),
        new PreferenceKeyInfo(nameof(AppSettings.ThermalAlertsEnabled), true, true),
        new PreferenceKeyInfo(nameof(AppSettings.BatteryAlertsEnabled), true, true),
        new PreferenceKeyInfo(nameof(AppSettings.ResourceAlertsEnabled), true, true),
        new PreferenceKeyInfo(nameof(AppSettings.SentinelEnabled), false, true),
        new PreferenceKeyInfo(nameof(AppSettings.AutoUpdateEnabled), false, true),
        new PreferenceKeyInfo(nameof(AppSettings.AutoUpdateDefaultMigrated), false, false),
        new PreferenceKeyInfo(nameof(AppSettings.AutoUpdateMigrationNoticePending), false, false),
    };

    public static IReadOnlyList<PreferenceMigrationInfo> Migrations { get; } = new[]
    {
        new PreferenceMigrationInfo(
            nameof(AppSettings.AutoUpdateEnabled), true, false,
            "F20/C-34: atualização automática desligada e dormente até a primeira " +
            "publicação manual. Padrão trocado na PR #1322 (2026-12-22); migração " +
            "dos arquivos herdados na MF-MIGRACAO-AUTOUPDATE."),
    };

    /// <summary>A chave está declarada no registro?</summary>
    public static bool IsDeclared(string name) =>
        Keys.Any(k => string.Equals(k.Name, name, StringComparison.Ordinal));
}
