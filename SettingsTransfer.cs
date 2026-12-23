using System.Text.Json;

namespace ResetExplode;

/// <summary>
/// Transferência manual de preferências entre instalações por allowlist.
///
/// O arquivo exportado é construído campo a campo: nunca serializa
/// <see cref="AppSettings"/> inteiro. Ficam de fora a chave da API, backups
/// de restauração (ajustes, ComDB e inicialização), benchmarks, jogos
/// manuais e, dentro dos perfis, caminho do executável, programas
/// auxiliares e argumentos extras. Assim, importar um arquivo de outra
/// máquina não traz segredo, caminho local nem comando para executar.
/// </summary>
internal static class SettingsTransfer
{
    internal const int Schema = 1;
    internal const string Kind = "reset-explode-preferencias";
    internal const int MaxJsonChars = 1_000_000;
    internal const int MaxProfiles = 500;

    private static readonly string[] SafeStores =
        { "Steam", "Epic Games", "GOG", "Ubisoft Connect" };

    /// <summary>Preferências já validadas, prontas para confirmar e aplicar.</summary>
    internal sealed class Parsed
    {
        internal required bool LightTheme { get; init; }
        internal required bool LowModeEnabled { get; init; }
        internal required bool ThermalAlertsEnabled { get; init; }
        internal required bool BatteryAlertsEnabled { get; init; }
        internal required bool ResourceAlertsEnabled { get; init; }
        internal required bool SentinelEnabled { get; init; }
        internal required bool AutoUpdateEnabled { get; init; }
        internal required string OverlayCorner { get; init; }
        internal required double OverlayScale { get; init; }
        internal required List<string>? OverlayItems { get; init; }
        internal required IReadOnlyDictionary<string, GameProfile> Profiles { get; init; }

        internal int ProfileCount => Profiles.Count;

        /// <summary>
        /// Aplica só os campos transferíveis e devolve uma ação de desfazer
        /// em memória, para a janela reverter se a gravação em disco falhar.
        /// Ao mesclar, perfis locais ausentes no arquivo permanecem. Ao
        /// substituir, saem apenas perfis de lojas transferíveis ausentes no
        /// arquivo; perfis manuais e os campos locais de execução
        /// (executável, auxiliares e argumentos) sempre permanecem.
        /// </summary>
        internal Action ApplyTo(AppSettings target, bool replaceProfiles) =>
            ApplyTo(target, replaceProfiles, out _);

        /// <summary>Mesma aplicação contando perfis que o teto de
        /// 1.000 do settings deixou de fora (importados ou locais):
        /// mesclar 900 locais + 500 do arquivo perdia 400 em silêncio
        /// e a janela confirmava os 500.</summary>
        internal Action ApplyTo(AppSettings target, bool replaceProfiles,
            out int omittedProfiles)
        {
            var localKeys = new HashSet<string>(target.GameProfiles.Keys);
            bool oldLightTheme = target.LightTheme;
            bool oldLowMode = target.LowModeEnabled;
            bool oldThermalAlerts = target.ThermalAlertsEnabled;
            bool oldBatteryAlerts = target.BatteryAlertsEnabled;
            bool oldResourceAlerts = target.ResourceAlertsEnabled;
            bool oldSentinel = target.SentinelEnabled;
            bool oldAutoUpdate = target.AutoUpdateEnabled;
            string oldOverlayCorner = target.OverlayCorner;
            double oldOverlayScale = target.OverlayScale;
            List<string>? oldOverlayItems = target.OverlayItems?.ToList();
            var oldProfiles = new Dictionary<string, GameProfile>(target.GameProfiles);
            var oldUserSetKeys = target.UserSetKeys == null
                ? new HashSet<string>() : new HashSet<string>(target.UserSetKeys);

            target.LightTheme = LightTheme;
            target.LowModeEnabled = LowModeEnabled;
            target.ThermalAlertsEnabled = ThermalAlertsEnabled;
            target.BatteryAlertsEnabled = BatteryAlertsEnabled;
            target.ResourceAlertsEnabled = ResourceAlertsEnabled;
            target.SentinelEnabled = SentinelEnabled;
            target.AutoUpdateEnabled = AutoUpdateEnabled;
            target.OverlayCorner = OverlayCorner;
            target.OverlayScale = OverlayScale;
            target.OverlayItems = OverlayItems?.ToList();
            // MF-GUARDA-PROVENIENCIA-PREFS: importar e ato confirmado
            // do usuario — as chaves aplicadas viram proveniencia dele
            // e nenhuma migracao futura as reescreve.
            foreach (string key in new[]
            {
                nameof(AppSettings.LightTheme), nameof(AppSettings.LowModeEnabled),
                nameof(AppSettings.ThermalAlertsEnabled), nameof(AppSettings.BatteryAlertsEnabled),
                nameof(AppSettings.ResourceAlertsEnabled), nameof(AppSettings.SentinelEnabled),
                nameof(AppSettings.AutoUpdateEnabled),
            })
                target.MarkUserSet(key);

            if (replaceProfiles)
            {
                foreach (string key in target.GameProfiles.Keys
                             .Where(IsSafeProfileKey)
                             .Where(key => !Profiles.ContainsKey(key))
                             .ToList())
                    target.GameProfiles.Remove(key);
            }

            foreach ((string key, GameProfile imported) in Profiles)
            {
                target.GameProfiles.TryGetValue(key, out GameProfile? local);
                target.GameProfiles[key] = new GameProfile
                {
                    Priority = imported.Priority,
                    HighPerfPlan = imported.HighPerfPlan,
                    GpuHigh = imported.GpuHigh,
                    DisableFso = imported.DisableFso,
                    ExePath = local?.ExePath,
                    WinMode = imported.WinMode,
                    Res = imported.Res,
                    Hz = imported.Hz,
                    Style = imported.Style,
                    Extra = local?.Extra ?? "",
                    Helpers = local?.Helpers ?? new List<HelperProgram>(),
                };
            }
            // Teto com escolha determinística (ordem de chave), como
            // na exportação — não a ordem de enumeração do dicionário.
            if (target.GameProfiles.Count > 1000)
                target.GameProfiles = target.GameProfiles
                    .OrderBy(kv => kv.Key, StringComparer.Ordinal)
                    .ToDictionary(kv => kv.Key, kv => kv.Value);
            target.Sanitize();
            omittedProfiles =
                Profiles.Keys.Count(k => !target.GameProfiles.ContainsKey(k)) +
                localKeys.Count(k => !target.GameProfiles.ContainsKey(k) &&
                                     !Profiles.ContainsKey(k) &&
                                     !(replaceProfiles && IsSafeProfileKey(k)));

            return () =>
            {
                target.LightTheme = oldLightTheme;
                target.LowModeEnabled = oldLowMode;
                target.ThermalAlertsEnabled = oldThermalAlerts;
                target.BatteryAlertsEnabled = oldBatteryAlerts;
                target.ResourceAlertsEnabled = oldResourceAlerts;
                target.SentinelEnabled = oldSentinel;
                target.AutoUpdateEnabled = oldAutoUpdate;
                target.OverlayCorner = oldOverlayCorner;
                target.OverlayScale = oldOverlayScale;
                target.OverlayItems = oldOverlayItems;
                target.GameProfiles = oldProfiles;
                target.UserSetKeys = oldUserSetKeys;
            };
        }
    }

    /// <summary>JSON exportável com somente os campos da allowlist.</summary>
    internal static string Export(AppSettings settings) =>
        Export(settings, out _);

    /// <summary>
    /// Exportação com a conta de perfis omitidos pelo teto: settings
    /// admite até 1.000 perfis e o arquivo até <see cref="MaxProfiles"/>;
    /// truncar em silêncio fazia exportar/reimportar perder perfil sem
    /// sinal. A escolha é determinística (ordem de chave), não a ordem
    /// de enumeração do dicionário.
    /// </summary>
    internal static string Export(AppSettings settings, out int omittedProfiles)
    {
        AppSettings safe = settings.Sanitize();
        var profiles = new SortedDictionary<string, object>(StringComparer.Ordinal);
        omittedProfiles = 0;
        foreach ((string key, GameProfile profile) in safe.GameProfiles
                     .OrderBy(kv => kv.Key, StringComparer.Ordinal))
        {
            if (!IsSafeProfileKey(key)) continue;
            if (profiles.Count >= MaxProfiles)
            {
                omittedProfiles++;
                continue;
            }
            profiles[key] = new
            {
                prioridade = profile.Priority,
                planoAltoDesempenho = profile.HighPerfPlan,
                gpuAlta = profile.GpuHigh,
                desativarFso = profile.DisableFso,
                modoJanela = profile.WinMode,
                resolucao = profile.Res,
                hz = profile.Hz,
                estilo = profile.Style,
            };
        }

        return JsonSerializer.Serialize(new
        {
            esquema = Schema,
            tipo = Kind,
            preferencias = new
            {
                temaClaro = safe.LightTheme,
                modoLow = safe.LowModeEnabled,
                alertasTemperatura = safe.ThermalAlertsEnabled,
                alertasBateria = safe.BatteryAlertsEnabled,
                alertasRecurso = safe.ResourceAlertsEnabled,
                sentinela = safe.SentinelEnabled,
                atualizacaoAutomatica = safe.AutoUpdateEnabled,
                overlayCanto = safe.OverlayCorner,
                overlayEscala = safe.OverlayScale,
                overlayItens = FilterOverlayItems(safe.OverlayItems),
            },
            perfisDeJogo = profiles,
        }, JsonOptions.IndentedRelaxed);
    }

    /// <summary>
    /// Lê e valida o arquivo sem tocar nas configurações atuais. Qualquer
    /// esquema/tipo diferente, tamanho excessivo ou tipo de campo errado
    /// recusa o arquivo inteiro; valores fora da faixa são saneados.
    /// </summary>
    internal static bool TryParse(string? json, out Parsed? parsed, out string error)
    {
        parsed = null;
        error = "";
        if (json is { Length: > MaxJsonChars })
        {
            error = "O arquivo de preferências é grande demais.";
            return false;
        }
        if (string.IsNullOrWhiteSpace(json))
        {
            error = "O arquivo de preferências está vazio.";
            return false;
        }

        try
        {
            using JsonDocument doc = JsonDocument.Parse(json, new JsonDocumentOptions
            {
                MaxDepth = 16,
            });
            JsonElement root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object ||
                !TryGetInt(root, "esquema", out int schema) || schema != Schema ||
                !TryGetString(root, "tipo", out string kind) || kind != Kind ||
                !root.TryGetProperty("preferencias", out JsonElement prefs) ||
                prefs.ValueKind != JsonValueKind.Object ||
                !root.TryGetProperty("perfisDeJogo", out JsonElement profilesElement) ||
                profilesElement.ValueKind != JsonValueKind.Object)
            {
                error = "Este arquivo não é uma exportação de preferências do RESET EXPLODE.";
                return false;
            }

            if (!TryGetBool(prefs, "temaClaro", out bool lightTheme) ||
                !TryGetBool(prefs, "alertasTemperatura", out bool thermalAlerts) ||
                !TryGetBool(prefs, "alertasBateria", out bool batteryAlerts) ||
                !TryGetString(prefs, "overlayCanto", out string overlayCorner) ||
                !TryGetDouble(prefs, "overlayEscala", out double overlayScale) ||
                !TryGetOverlayItems(prefs, out List<string>? overlayItems))
            {
                error = "As preferências do arquivo estão incompletas ou em formato inválido.";
                return false;
            }

            // Campo novo: arquivo exportado antes dele não o traz e vale o
            // padrão ligado; se vier, precisa ser booleano.
            bool resourceAlerts = true;
            if (prefs.TryGetProperty("alertasRecurso", out _) &&
                !TryGetBool(prefs, "alertasRecurso", out resourceAlerts))
            {
                error = "As preferências do arquivo estão incompletas ou em formato inválido.";
                return false;
            }

            // Sentinela é opt-in: arquivo antigo sem o campo vale desligada.
            bool sentinel = false;
            if (prefs.TryGetProperty("sentinela", out _) &&
                !TryGetBool(prefs, "sentinela", out sentinel))
            {
                error = "As preferências do arquivo estão incompletas ou em formato inválido.";
                return false;
            }

            // Atualização automática: arquivo antigo sem o campo vale o
            // padrão desligado (F20/C-34: desligada e dormente até a
            // primeira publicação manual); se vier, precisa ser booleano.
            bool autoUpdate = false;
            if (prefs.TryGetProperty("atualizacaoAutomatica", out _) &&
                !TryGetBool(prefs, "atualizacaoAutomatica", out autoUpdate))
            {
                error = "As preferências do arquivo estão incompletas ou em formato inválido.";
                return false;
            }

            // Modo Low: arquivo antigo sem o campo vale desligado
            // (o padrão); se vier, precisa ser booleano.
            bool lowMode = false;
            if (prefs.TryGetProperty("modoLow", out _) &&
                !TryGetBool(prefs, "modoLow", out lowMode))
            {
                error = "As preferências do arquivo estão incompletas ou em formato inválido.";
                return false;
            }

            var profiles = new Dictionary<string, GameProfile>(StringComparer.Ordinal);
            foreach (JsonProperty property in profilesElement.EnumerateObject())
            {
                if (profiles.Count >= MaxProfiles)
                {
                    error = "O arquivo tem perfis de jogo demais.";
                    return false;
                }
                if (!IsSafeProfileKey(property.Name) ||
                    property.Value.ValueKind != JsonValueKind.Object ||
                    !TryParseProfile(property.Value, out GameProfile? profile) ||
                    profile == null)
                {
                    error = "Um perfil de jogo do arquivo está em formato inválido.";
                    return false;
                }
                profiles[property.Name] = profile;
            }

            var probe = new AppSettings
            {
                OverlayCorner = overlayCorner,
                OverlayScale = overlayScale,
                OverlayItems = overlayItems,
                GameProfiles = profiles,
            }.Sanitize();

            parsed = new Parsed
            {
                LightTheme = lightTheme,
                LowModeEnabled = lowMode,
                ThermalAlertsEnabled = thermalAlerts,
                BatteryAlertsEnabled = batteryAlerts,
                ResourceAlertsEnabled = resourceAlerts,
                SentinelEnabled = sentinel,
                AutoUpdateEnabled = autoUpdate,
                OverlayCorner = probe.OverlayCorner,
                OverlayScale = probe.OverlayScale,
                OverlayItems = FilterOverlayItems(probe.OverlayItems),
                Profiles = probe.GameProfiles,
            };
            return true;
        }
        catch (JsonException)
        {
            error = "O arquivo de preferências não é um JSON válido.";
            return false;
        }
    }

    /// <summary>
    /// Só perfis de lojas com identificador portátil entram. Perfil manual
    /// usa o caminho do .exe como chave e por isso nunca é transferido.
    /// </summary>
    internal static bool IsSafeProfileKey(string? key)
    {
        if (string.IsNullOrWhiteSpace(key) || key.Length > 160) return false;
        foreach (string store in SafeStores)
        {
            string prefix = store + ":";
            if (!key.StartsWith(prefix, StringComparison.Ordinal)) continue;
            string id = key[prefix.Length..];
            return id.Length is >= 1 and <= 128 &&
                   id.All(c => char.IsLetterOrDigit(c) || c is '.' or '_' or '-');
        }
        return false;
    }

    private static bool TryParseProfile(JsonElement element, out GameProfile? profile)
    {
        profile = null;
        if (!TryGetString(element, "prioridade", out string priority) ||
            !TryGetBool(element, "planoAltoDesempenho", out bool highPerfPlan) ||
            !TryGetBool(element, "gpuAlta", out bool gpuHigh) ||
            !TryGetBool(element, "desativarFso", out bool disableFso) ||
            !TryGetString(element, "modoJanela", out string winMode) ||
            !TryGetString(element, "resolucao", out string res) ||
            !TryGetInt(element, "hz", out int hz) ||
            !TryGetString(element, "estilo", out string style))
            return false;

        profile = new GameProfile
        {
            Priority = priority,
            HighPerfPlan = highPerfPlan,
            GpuHigh = gpuHigh,
            DisableFso = disableFso,
            WinMode = winMode,
            Res = res,
            Hz = hz,
            Style = style,
        };
        return true;
    }

    private static List<string>? FilterOverlayItems(List<string>? items)
    {
        if (items == null) return null;
        var wanted = items.ToHashSet(StringComparer.Ordinal);
        return OverlayMetrics.All
            .Where(metric => wanted.Contains(metric.Key))
            .Select(metric => metric.Key)
            .ToList();
    }

    private static bool TryGetBool(JsonElement obj, string name, out bool value)
    {
        value = false;
        if (!obj.TryGetProperty(name, out JsonElement element)) return false;
        if (element.ValueKind == JsonValueKind.True) { value = true; return true; }
        if (element.ValueKind == JsonValueKind.False) { value = false; return true; }
        return false;
    }

    private static bool TryGetString(JsonElement obj, string name, out string value)
    {
        value = "";
        if (!obj.TryGetProperty(name, out JsonElement element) ||
            element.ValueKind != JsonValueKind.String)
            return false;
        value = element.GetString() ?? "";
        return value.Length <= 256;
    }

    private static bool TryGetInt(JsonElement obj, string name, out int value)
    {
        value = 0;
        return obj.TryGetProperty(name, out JsonElement element) &&
               element.ValueKind == JsonValueKind.Number &&
               element.TryGetInt32(out value);
    }

    private static bool TryGetDouble(JsonElement obj, string name, out double value)
    {
        value = 0;
        return obj.TryGetProperty(name, out JsonElement element) &&
               element.ValueKind == JsonValueKind.Number &&
               element.TryGetDouble(out value) &&
               double.IsFinite(value);
    }

    private static bool TryGetOverlayItems(JsonElement prefs, out List<string>? items)
    {
        items = null;
        if (!prefs.TryGetProperty("overlayItens", out JsonElement element)) return false;
        if (element.ValueKind == JsonValueKind.Null) return true;
        if (element.ValueKind != JsonValueKind.Array ||
            element.GetArrayLength() > OverlayMetrics.All.Length)
            return false;
        items = new List<string>();
        foreach (JsonElement item in element.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.String) return false;
            string? key = item.GetString();
            if (string.IsNullOrWhiteSpace(key) || key.Length > 64) return false;
            items.Add(key);
        }
        return true;
    }
}
