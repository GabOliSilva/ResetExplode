using System.IO;
using System.Text.Json;

namespace ResetExplode;

/// <summary>Identidade de um programa auxiliar aberto pelo perfil do
/// jogo (mesma conferência PID+início+sessão+nome do restante).</summary>
internal sealed record GameHelperIdentity(int Pid, long StartTicksUtc, string Name);

/// <summary>
/// Diário da restauração pendente do perfil de jogo: plano de energia
/// anterior e auxiliares que devem fechar com o jogo. Fechar o app (ou
/// queda de energia/travamento) com o jogo aberto matava o processo
/// antes da restauração assíncrona terminar — o PC ficava em Alto
/// desempenho e os auxiliares abertos, sem registro do que desfazer.
/// O diário é gravado ANTES de aplicar e apagado só depois de
/// restaurar; na abertura seguinte, o que restou é desfeito.
/// </summary>
internal sealed record GameRestorePending(
    string? OldPlan, IReadOnlyList<GameHelperIdentity> Helpers)
{
    internal bool IsEmpty => OldPlan == null && Helpers.Count == 0;
}

internal static class GameRestoreJournal
{
    internal const string FileName = "jogo-restauracao-pendente.json";
    internal const int MaxHelpers = 64;
    private const int MaxBytes = 64_000;
    private static readonly char[] InvalidNameChars = { '\\', '/', '"' };

    internal static string DefaultPath => Path.Combine(AppSettings.Folder, FileName);

    /// <summary>GUID de plano válido (formato do powercfg), normalizado;
    /// qualquer outra coisa não vira argumento do powercfg.</summary>
    internal static string? NormalizePlan(string? plan) =>
        plan != null && Guid.TryParseExact(plan.Trim(), "D", out Guid guid)
            ? guid.ToString("D")
            : null;

    internal static string Serialize(GameRestorePending pending) =>
        JsonSerializer.Serialize(new
        {
            OldPlan = NormalizePlan(pending.OldPlan),
            Helpers = pending.Helpers
                .Where(h => h.Pid > 0 && h.StartTicksUtc >= 0
                            && IsValidName(h.Name))
                .Take(MaxHelpers)
                .Select(h => new { h.Pid, h.StartTicksUtc, h.Name })
                .ToArray(),
        });

    private static bool IsValidName(string? name) =>
        !string.IsNullOrWhiteSpace(name) && name.Length <= 128
        && !name.Any(char.IsControl)
        && name.IndexOfAny(InvalidNameChars) < 0;

    /// <summary>Leitura estrita: formato fora do esperado é diário
    /// inválido (null), nunca restauração parcial inventada.</summary>
    internal static GameRestorePending? Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text) || text.Length > MaxBytes)
            return null;
        try
        {
            using JsonDocument doc = JsonDocument.Parse(text);
            JsonElement root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return null;
            string? oldPlan = null;
            if (root.TryGetProperty("OldPlan", out JsonElement planEl)
                && planEl.ValueKind == JsonValueKind.String)
            {
                oldPlan = NormalizePlan(planEl.GetString());
                if (oldPlan == null) return null;
            }
            var helpers = new List<GameHelperIdentity>();
            if (root.TryGetProperty("Helpers", out JsonElement helpersEl))
            {
                if (helpersEl.ValueKind != JsonValueKind.Array) return null;
                if (helpersEl.GetArrayLength() > MaxHelpers) return null;
                foreach (JsonElement item in helpersEl.EnumerateArray())
                {
                    if (item.ValueKind != JsonValueKind.Object
                        || !item.TryGetProperty("Pid", out JsonElement pidEl)
                        || !pidEl.TryGetInt32(out int pid) || pid <= 0
                        || !item.TryGetProperty("StartTicksUtc", out JsonElement ticksEl)
                        || !ticksEl.TryGetInt64(out long ticks) || ticks < 0
                        || !item.TryGetProperty("Name", out JsonElement nameEl)
                        || nameEl.ValueKind != JsonValueKind.String
                        || !IsValidName(nameEl.GetString()))
                        return null;
                    helpers.Add(new GameHelperIdentity(
                        pid, ticks, nameEl.GetString()!));
                }
            }
            var pending = new GameRestorePending(oldPlan, helpers);
            return pending.IsEmpty ? null : pending;
        }
        catch (JsonException ex)
        {
            AppLog.Warn("jogos", "Diário de restauração do jogo ilegível; nada foi restaurado a partir dele.", ex);
            return null;
        }
    }

    /// <summary>Grava o diário (escrita atômica). Lança em falha: quem
    /// aplica o plano decide não aplicar sem diário.</summary>
    internal static void Save(string path, GameRestorePending pending)
    {
        string? folder = Path.GetDirectoryName(Path.GetFullPath(path));
        if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);
        AtomicFile.WriteText(path, Serialize(pending));
    }

    /// <summary>Diário pendente, ou null sem diário/sem nada a fazer.
    /// Arquivo como link é recusado: o alvo plantado não manda fechar
    /// programa nem trocar plano pela abertura do app.</summary>
    internal static GameRestorePending? Load(string path)
    {
        try
        {
            if (!File.Exists(path)) return null;
            if (AppSettings.IsLink(path))
            {
                AppLog.Warn("jogos", "Diário de restauração do jogo é um link; restauração recusada.");
                return null;
            }
            return Parse(LocalFiles.ReadTextCapped(path, MaxBytes));
        }
        catch (Exception ex)
        {
            AppLog.Warn("jogos", "Falha ao ler o diário de restauração do jogo.", ex);
            return null;
        }
    }

    internal static void Clear(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); }
        catch (Exception ex)
        {
            AppLog.Warn("jogos", "Não foi possível apagar o diário de restauração do jogo.", ex);
        }
    }

    /// <summary>Funde pendência antiga (recuperação que falhou na
    /// abertura) com a da partida nova: o plano mais antigo prevalece
    /// e os auxiliares se unem por identidade. Sem isso, o SaveJournal
    /// da partida seguinte apagava do registro o que ainda faltava
    /// desfazer, para sempre.</summary>
    internal static GameRestorePending Merge(
        GameRestorePending? existing, GameRestorePending current)
    {
        if (existing == null) return current;
        var helpers = new List<GameHelperIdentity>(existing.Helpers);
        foreach (GameHelperIdentity h in current.Helpers)
            if (!helpers.Contains(h)) helpers.Add(h);
        return new GameRestorePending(
            existing.OldPlan ?? current.OldPlan,
            helpers.Take(MaxHelpers).ToList());
    }

    /// <summary>Só restaura o plano se o atual ainda é o Alto
    /// desempenho que o perfil ativou: plano trocado pela pessoa
    /// depois não é sobrescrito pela recuperação.</summary>
    internal static bool ShouldRestorePlan(
        string? currentPlan, string? oldPlan, string highPerformance)
    {
        string? current = NormalizePlan(currentPlan);
        string? old = NormalizePlan(oldPlan);
        string high = NormalizePlan(highPerformance) ?? "";
        return current != null && old != null
            && string.Equals(current, high, StringComparison.Ordinal)
            && !string.Equals(old, high, StringComparison.Ordinal);
    }
}
