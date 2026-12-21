using System.ComponentModel;
using System.Globalization;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace ResetExplode;

/// <summary>
/// Ajuste do Windows para jogos: lê o estado atual, aplica e guarda o valor original (em AppSettings.TweakBackup)
/// na primeira vez que é alterado, para "Restaurar originais" desfazer tudo.
/// Só ajustes documentados e reversíveis; nada que reduza a segurança (Defender, VBS/HVCI, UAC, Windows Update).
/// </summary>
public sealed class Tweak : INotifyPropertyChanged
{
    public string Id { get; init; } = "";
    public string Title { get; init; } = "";
    public string Description { get; init; } = "";
    public string Effect { get; init; } = "";
    public bool NeedsRestart { get; init; }
    /// <summary>Escreve fora do perfil do usuário (ex.: HKLM): exige elevação sob demanda.</summary>
    public bool NeedsAdmin { get; init; }
    internal Func<bool?> Read { get; init; } = () => null;
    internal Action<bool, AppSettings> Write { get; init; } = (_, _) => { };
    internal Action<AppSettings> Restore { get; init; } = _ => { };

    private bool _isOn;
    public bool IsOn { get => _isOn; set { _isOn = value; Changed(nameof(IsOn)); } }
    private string _status = "";
    public string Status { get => _status; set { _status = value; Changed(nameof(Status)); } }
    /// <summary>Selo de administrador separado (S6): a página mostra
    /// um selo por condição, nunca um texto fundido; vazio = sem selo
    /// (a linha não desenha pílula nenhuma nesse caso).</summary>
    public string BadgeAdmin => NeedsAdmin ? "REQUER ADMINISTRADOR" : "";
    /// <summary>Selo de reinício separado (S6), mesmo molde do de administrador.</summary>
    public string BadgeRestart => NeedsRestart ? "REQUER REINICIAR" : "";
    public string Badge => string.Join(" · ", new[] { NeedsAdmin ? "REQUER ADMINISTRADOR" : "", NeedsRestart ? "REQUER REINICIAR" : "" }.Where(p => p.Length > 0));

    public void Refresh() => IsOn = ReadState();

    /// <summary>Lê o estado sem tocar na UI (a leitura do plano de energia chama powercfg).
    /// Leitura desconhecida (null = "não sei", ex.: plano de energia sem
    /// GUID reconhecível na saída do powercfg) lança, para a tela mostrar
    /// "Não foi possível ler" em vez de exibir desligado sem aviso —
    /// null não é ausência (P-25). Todos os chamadores já tratam exceção.</summary>
    internal bool ReadState() => Read() ??
        throw new InvalidOperationException(
            "Não consegui ler o estado atual deste ajuste.");

    private void Changed(string p) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(p));
    public event PropertyChangedEventHandler? PropertyChanged;
}

public static class WindowsTweaks
{
    private const string HighPerformance = "8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c";

    private static readonly string[] MouseNames = { "MouseSpeed", "MouseThreshold1", "MouseThreshold2" };
    private static readonly string[] MouseOff = { "0", "0", "0" };
    private static readonly string[] MouseOn = { "1", "6", "10" }; // padrão do Windows

    public static List<Tweak> All() => new()
    {
        new Tweak
        {
            Id = "power", Title = "Plano de energia: Alto desempenho",
            Description = "Mantém a CPU pronta para subir o clock na hora, sem economia agressiva de energia.",
            Effect = "Menos engasgos e 1% low melhor em alguns jogos. Em notebooks gasta mais bateria.",
            Read = () => ActiveScheme()?.Equals(HighPerformance, StringComparison.OrdinalIgnoreCase),
            Write = (on, s) =>
            {
                if (!s.HasTweakBackup("power"))
                {
                    // Backup nulo faria a restauração descartar o plano
                    // original declarando sucesso: sem leitura, não mexe.
                    string? atual = ActiveScheme();
                    if (atual == null)
                        throw new InvalidOperationException(
                            "Não consegui ler o plano de energia atual; nada foi alterado.");
                    s.SetTweakBackup("power", atual);
                }
                if (on)
                {
                    // Alguns PCs vêm sem o plano listado: duplicar o modelo padrão o recria com o mesmo GUID.
                    if (!PowerCfg("/list").Contains(HighPerformance, StringComparison.OrdinalIgnoreCase))
                        PowerCfg($"-duplicatescheme {HighPerformance} {HighPerformance}");
                    PowerCfg($"/setactive {HighPerformance}");
                }
                else if (s.GetTweakBackup("power") is string prev && Guid.TryParse(prev, out Guid prevGuid) &&
                         !prev.Equals(HighPerformance, StringComparison.OrdinalIgnoreCase))
                    PowerCfg($"/setactive {prevGuid}");
                else PowerCfg("/setactive 381b4222-f694-41f0-9685-ff5bb260df2e"); // Equilibrado
            },
            Restore = s =>
            {
                if (s.GetTweakBackup("power") is string prev && Guid.TryParse(prev, out Guid guid))
                    PowerCfg($"/setactive {guid}");
                else if (s.HasTweakBackup("power"))
                    // Não declarar restaurado nem apagar o backup: o
                    // plano original guardado não pôde ser reaplicado.
                    throw new InvalidOperationException(
                        "O plano de energia guardado era inválido e não pôde ser restaurado.");
            },
        },
        RegTweak("gamemode", "Modo de Jogo",
            "Dá prioridade ao jogo e evita que o Windows Update instale ou reinicie durante a partida.",
            "Recomendado ligado (é o padrão do Windows 11).",
            Registry.CurrentUser, @"Software\Microsoft\GameBar", "AutoGameModeEnabled", on: 1, off: 0, absentMeansOn: true),
        new Tweak
        {
            Id = "gamedvr", Title = "Desativar gravação em segundo plano (Game DVR)",
            Description = "Desliga a captura contínua do Xbox Game Bar, que grava os últimos minutos de jogo o tempo todo.",
            Effect = "Recupera alguns FPS e reduz uso de GPU/disco. Você perde o \"gravar o que aconteceu\" do Game Bar.",
            Read = () => (ReadDword(Registry.CurrentUser, @"System\GameConfigStore", "GameDVR_Enabled") ?? 1) == 0 &&
                         (ReadDword(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\GameDVR", "AppCaptureEnabled") ?? 1) == 0,
            Write = (on, s) =>
            {
                SetDword(s, "gamedvr.a", Registry.CurrentUser, @"System\GameConfigStore", "GameDVR_Enabled", on ? 0 : 1);
                SetDword(s, "gamedvr.b", Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\GameDVR", "AppCaptureEnabled", on ? 0 : 1);
            },
            Restore = s =>
            {
                RestoreDword(s, "gamedvr.a", Registry.CurrentUser, @"System\GameConfigStore", "GameDVR_Enabled");
                RestoreDword(s, "gamedvr.b", Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\GameDVR", "AppCaptureEnabled");
            },
        },
        RegTweak("hags", "Agendamento de GPU acelerado por hardware",
            "A própria placa de vídeo gerencia sua fila de trabalho, em vez da CPU.",
            "Necessário para o Frame Generation do DLSS 3/4. Pode reduzir latência. Requer GPU e driver compatíveis.",
            Registry.LocalMachine, @"SYSTEM\CurrentControlSet\Control\GraphicsDrivers", "HwSchMode", on: 2, off: 1,
            absentMeansOn: false, needsRestart: true, needsAdmin: true),
        new Tweak
        {
            Id = "windowed", Title = "Otimizações para jogos em janela",
            Description = "Faz jogos DirectX 10/11 em janela ou \"sem bordas\" usarem o modelo de apresentação moderno (flip).",
            Effect = "Menor latência e suporte a VRR/G-Sync em janela. Recurso do Windows 11.",
            Read = () => DxSettings().GetValueOrDefault("SwapEffectUpgradeEnable") == "1",
            Write = (on, s) =>
            {
                if (!s.HasTweakBackup("windowed"))
                {
                    using var dxKey = Registry.CurrentUser.OpenSubKey(DxPath);
                    s.SetTweakBackup("windowed", dxKey?.GetValue("DirectXUserGlobalSettings") as string ?? "<ausente>");
                }
                var d = DxSettings();
                d["SwapEffectUpgradeEnable"] = on ? "1" : "0";
                using var k = Registry.CurrentUser.CreateSubKey(DxPath);
                k.SetValue("DirectXUserGlobalSettings", string.Concat(d.Select(kv => $"{kv.Key}={kv.Value};")));
            },
            Restore = s =>
            {
                if (s.GetTweakBackup("windowed") is not string prev) return;
                using var k = Registry.CurrentUser.CreateSubKey(DxPath);
                if (prev == "<ausente>") k.DeleteValue("DirectXUserGlobalSettings", false);
                else k.SetValue("DirectXUserGlobalSettings", prev);
            },
        },
        new Tweak
        {
            Id = "mouse", Title = "Desligar aceleração do mouse",
            Description = "Desmarca \"Aprimorar precisão do ponteiro\": o cursor anda sempre a mesma distância para o mesmo movimento.",
            Effect = "Não muda FPS, mas deixa a mira consistente em jogos de tiro.",
            Read = () => ReadString(Registry.CurrentUser, @"Control Panel\Mouse", "MouseSpeed") == "0",
            Write = (on, s) =>
            {
                // Backup de ciclos anteriores é lido ANTES de guardar o
                // atual: religar a aceleração reaplica os limiares do
                // próprio usuário, não o padrão do Windows (C-12).
                var anteriores = MouseNames
                    .Select(n => s.GetTweakBackup($"mouse.{n}")).ToArray();
                foreach (var n in MouseNames)
                    if (!s.HasTweakBackup($"mouse.{n}")) s.SetTweakBackup($"mouse.{n}", ReadString(Registry.CurrentUser, @"Control Panel\Mouse", n));
                ApplyMouse(MouseValues(on, anteriores));
            },
            Restore = s =>
            {
                if (!s.HasTweakBackup("mouse.MouseSpeed")) return;
                ApplyMouse(MouseNames
                    .Select(n => s.GetTweakBackup($"mouse.{n}") ?? "0").ToArray());
            },
        },
    };

    /// <summary>Desfaz tudo que foi alterado pelo app (valores guardados antes da primeira alteração).</summary>
    public sealed record RestoreResult(IReadOnlyList<string> Restored, IReadOnlyList<string> Failed)
    {
        public bool FullSuccess => Failed.Count == 0;
    }

    /// <summary>Restaurar só exige elevação se algum ajuste administrativo foi de fato alterado.</summary>
    public static bool RestoreNeedsAdmin(IEnumerable<Tweak> tweaks, AppSettings s) =>
        tweaks.Any(t => t.NeedsAdmin && s.HasTweakBackup(t.Id));

    public static RestoreResult RestoreAll(IEnumerable<Tweak> tweaks, AppSettings s, Action<AppSettings>? save = null)
    {
        var restored = new List<string>();
        var failed = new List<string>();
        foreach (Tweak tweak in tweaks)
        {
            // Sem backup, o ajuste nunca foi alterado pelo app: nada foi
            // restaurado e ele não entra na contagem anunciada (antes todos
            // os ajustes do catálogo eram anunciados como restaurados,
            // mesmo os nunca tocados). As chaves de backup de um ajuste
            // podem ser o próprio Id ou Id + sufixo (gamedvr.a, mouse.*).
            if (!s.HasAnyTweakBackupFor(tweak.Id)) continue;
            try
            {
                tweak.Restore(s);
                restored.Add(tweak.Id);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                failed.Add($"{tweak.Title}: {UserErrorText.From(ex)}");
            }
        }
        if (failed.Count == 0)
            s.ClearTweakBackup();
        // Em falha parcial o backup inteiro é preservado: apagar só parte dele
        // exigiria mapear cada chave ao tweak e poderia perder o valor original.
        (save ?? (settings => settings.Save()))(s);
        return new RestoreResult(restored, failed);
    }

    // ------------------------------------------------------------------ registro

    private static Tweak RegTweak(string id, string title, string desc, string effect, RegistryKey hive, string path, string name,
                                  int on, int off, bool absentMeansOn, bool needsRestart = false, bool needsAdmin = false) => new()
    {
        Id = id, Title = title, Description = desc, Effect = effect, NeedsRestart = needsRestart, NeedsAdmin = needsAdmin,
        Read = () => (ReadDword(hive, path, name) is int v) ? v == on : absentMeansOn,
        Write = (enable, s) => SetDword(s, id, hive, path, name, enable ? on : off),
        Restore = s => RestoreDword(s, id, hive, path, name),
    };

    private static int? ReadDword(RegistryKey hive, string path, string name)
    {
        using var k = hive.OpenSubKey(path);
        return k?.GetValue(name) is int v ? v : null;
    }

    private static string? ReadString(RegistryKey hive, string path, string name)
    {
        using var k = hive.OpenSubKey(path);
        return k?.GetValue(name)?.ToString();
    }

    private static void SetDword(AppSettings s, string backupKey, RegistryKey hive, string path, string name, int value)
    {
        if (!s.HasTweakBackup(backupKey))
            s.SetTweakBackup(backupKey, ReadDword(hive, path, name)?.ToString(CultureInfo.InvariantCulture) ?? "<ausente>");
        using var k = hive.CreateSubKey(path);
        k.SetValue(name, value, RegistryValueKind.DWord);
    }

    private static void RestoreDword(AppSettings s, string backupKey, RegistryKey hive, string path, string name)
    {
        if (s.GetTweakBackup(backupKey) is not string prev) return;
        using var k = hive.CreateSubKey(path);
        if (prev == "<ausente>") k.DeleteValue(name, false);
        else if (int.TryParse(prev, NumberStyles.Integer, CultureInfo.InvariantCulture, out int dword))
            k.SetValue(name, dword, RegistryValueKind.DWord);
        else
            AppLog.Warn("ajustes", $"Valor guardado de {backupKey} era inválido e foi descartado na restauração.");
    }

    private const string DxPath = @"Software\Microsoft\DirectX\UserGpuPreferences";

    /// <summary>"Chave=Valor;Chave=Valor;" → dicionário (o valor pode ter outras opções do usuário, que preservamos).</summary>
    private static Dictionary<string, string> DxSettings()
    {
        var d = new Dictionary<string, string>();
        string raw;
        using (var dxKey = Registry.CurrentUser.OpenSubKey(DxPath))
            raw = dxKey?.GetValue("DirectXUserGlobalSettings") as string ?? "";
        foreach (var part in raw.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            var kv = part.Split('=', 2);
            if (kv.Length == 2) d[kv[0].Trim()] = kv[1].Trim();
        }
        return d;
    }

    /// <summary>Valores do mouse para o estado pedido do ajuste (C-12).
    /// Ligado (aceleração desligada): sempre 0/0/0. Desligado (aceleração
    /// de volta): os valores guardados no backup de ciclos anteriores —
    /// limiares próprios do usuário não são trocados pelo padrão do
    /// Windows; o padrão só preenche o que nunca foi guardado. Um
    /// MouseSpeed guardado como "0" não religa a aceleração, então a
    /// velocidade volta ao padrão "1" mantendo os limiares guardados.</summary>
    internal static string[] MouseValues(bool on, IReadOnlyList<string?> backup)
    {
        if (on) return (string[])MouseOff.Clone();
        string Guardado(int i) =>
            backup.Count > i && backup[i] is { } v && v.Length > 0 ? v : MouseOn[i];
        string speed = Guardado(0);
        if (speed == "0") speed = MouseOn[0];
        return new[] { speed, Guardado(1), Guardado(2) };
    }

    private static void ApplyMouse(string[] v)
    {
        // Parse antes de escrever: valor inválido não deixa o registro
        // gravado com estado que a aplicação imediata não confirmou.
        var p = v.Select(x => int.TryParse(x, NumberStyles.Integer, CultureInfo.InvariantCulture, out int n)
            ? Math.Clamp(n, 0, 1000) : 0).ToArray();
        using (var k = Registry.CurrentUser.CreateSubKey(@"Control Panel\Mouse"))
        {
            k.SetValue("MouseSpeed", p[0].ToString(CultureInfo.InvariantCulture));
            k.SetValue("MouseThreshold1", p[1].ToString(CultureInfo.InvariantCulture));
            k.SetValue("MouseThreshold2", p[2].ToString(CultureInfo.InvariantCulture));
        }
        // Aplica na hora, sem precisar sair da conta.
        SystemParametersInfo(0x0004 /* SPI_SETMOUSE */, 0, p, 0x01 | 0x02);
    }

    // ------------------------------------------------------------------ plano de energia

    private static string? ActiveScheme()
    {
        var m = System.Text.RegularExpressions.Regex.Match(PowerCfg("/getactivescheme"), @"[0-9a-fA-F\-]{36}");
        return m.Success ? m.Value.ToLowerInvariant() : null;
    }

    private static string PowerCfg(string args) =>
        PowerCfgRules.OutputOrThrow(
            ExternalProcess.Run("powercfg.exe", args, TimeSpan.FromSeconds(5)),
            "ajustar o plano de energia");

    [DllImport("user32.dll")] private static extern bool SystemParametersInfo(uint action, uint param, int[] data, uint winIni);
}
