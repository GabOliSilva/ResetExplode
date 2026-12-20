namespace ResetExplode;

/// <summary>
/// Perfil "Antes de jogar" da página Otimização (item 4 da fila de
/// Otimização/Upgrade): um clique liga os ajustes de jogo, fecha os
/// programas sugeridos e limpa a memória; "Restaurar perfil" devolve
/// cada ajuste ao estado em que estava ANTES do perfil.
///
/// Só lógica pura e textos: quem lê o estado, aplica e fecha é a tela,
/// reaproveitando Tweak.Write, Optimizer.ListApps/CloseApps e
/// Optimizer.CleanMemory — nenhuma lógica de ajuste é duplicada aqui.
///
/// Escolhas honestas do desenho:
/// - O subconjunto NÃO inclui o HAGS: ele exige administrador (UAC com
///   relançamento do app) e só vale depois de reiniciar, ou seja, não
///   produz efeito na sessão e quebraria o "um clique".
/// - O retrato (snapshot) é o estado pré-perfil, não o original
///   pré-app: restaurar o perfil não desfaz um ajuste que a pessoa já
///   tinha ligado individualmente, e não toca no TweakBackup (os
///   originais guardados continuam guardados para o RESTAURAR
///   ORIGINAIS).
/// - Programa fechado não reabre sozinho: o app não guarda caminho nem
///   estado dele. Isso é dito na confirmação, no cartão e no restaurar.
/// </summary>
internal static class PlayProfile
{
    /// <summary>Ajustes do perfil, na ordem de aplicação: só os sem
    /// administrador e sem reiniciar (efeito imediato na sessão).</summary>
    internal static readonly string[] TweakIds =
        { "power", "gamemode", "gamedvr", "windowed", "mouse" };

    internal static bool IsTweakId(string? id) =>
        id != null && TweakIds.Contains(id, StringComparer.Ordinal);

    /// <summary>Só ids do perfil sobrevivem, na ordem do perfil: retrato
    /// gravado por versão futura ou editado à mão não injeta ajuste fora
    /// do subconjunto seguro.</summary>
    internal static Dictionary<string, bool> Sanitize(
        IReadOnlyDictionary<string, bool>? snapshot)
    {
        var clean = new Dictionary<string, bool>();
        if (snapshot == null) return clean;
        foreach (string id in TweakIds)
            if (snapshot.TryGetValue(id, out bool on))
                clean[id] = on;
        return clean;
    }

    /// <summary>Perfil aplicado = retrato presente (não vazio).</summary>
    internal static bool IsActive(IReadOnlyDictionary<string, bool>? snapshot) =>
        Sanitize(snapshot).Count > 0;

    /// <summary>Retrato a guardar antes de aplicar: o estado atual só
    /// dos ajustes do perfil que foram lidos de verdade.</summary>
    internal static Dictionary<string, bool> BuildSnapshot(
        IReadOnlyDictionary<string, bool> states) => Sanitize(states);

    /// <summary>Ids a ligar: os do perfil lidos como desligados. Ajuste
    /// sem leitura não entra (a tela aborta antes, sem leitura não há
    /// aplicação).</summary>
    internal static List<string> ToTurnOn(IReadOnlyDictionary<string, bool> states) =>
        TweakIds.Where(id => states.TryGetValue(id, out bool on) && !on).ToList();

    /// <summary>Confirmação do perfil, com tudo que vai acontecer —
    /// inclusive o que NÃO é desfeito sozinho.</summary>
    internal static string ConfirmText(
        IEnumerable<string>? tweakTitlesToTurnOn,
        IEnumerable<string>? appTitles)
    {
        var tweaks = tweakTitlesToTurnOn?.ToList() ?? new List<string>();
        var apps = appTitles?.ToList() ?? new List<string>();
        string tweakLine = tweaks.Count == 0
            ? "1. Ajustes de jogo: todos já estão ligados, nada a ligar."
            : "1. Ligar os ajustes de jogo:\n" +
              string.Join("\n", tweaks.Select(t => $"  • {t}"));
        string appLine = apps.Count == 0
            ? "2. Programas sugeridos abertos: nenhum para fechar."
            : "2. Fechar os programas sugeridos:\n" +
              string.Join("\n", apps.Select(t => $"  • {t}"));
        return "O perfil ANTES DE JOGAR vai:\n\n" +
               tweakLine + "\n" +
               appLine + "\n" +
               "3. Limpar a memória (a disponibilidade sobe agora; o efeito dessa parte é temporário).\n\n" +
               "Programas fechados NÃO reabrem sozinhos depois. " +
               "RESTAURAR PERFIL devolve os ajustes ao estado em que estavam antes do perfil. " +
               "Salve o que estiver aberto nos programas da lista antes. Continuar?";
    }

    /// <summary>Parte dos ajustes no resultado da aplicação.</summary>
    internal static string ApplyTweakText(
        IReadOnlyList<string> turnedOn,
        IReadOnlyList<string> alreadyOn,
        IReadOnlyList<string> failed)
    {
        var parts = new List<string>();
        if (turnedOn.Count > 0)
            parts.Add($"ajustes ligados: {string.Join(", ", turnedOn)}");
        if (alreadyOn.Count > 0)
            parts.Add($"já estavam ligados: {string.Join(", ", alreadyOn)}");
        if (failed.Count > 0)
            parts.Add($"não ligaram (o Windows não aceitou): {string.Join(", ", failed)}");
        return parts.Count == 0 ? "nenhum ajuste do perfil foi alterado"
                                : string.Join("; ", parts);
    }

    /// <summary>Resultado do restaurar do perfil.</summary>
    internal static string RestoreText(
        IReadOnlyList<string> restored,
        IReadOnlyList<string> failed)
    {
        var parts = new List<string>();
        if (restored.Count > 0)
            parts.Add($"ajustes devolvidos ao estado anterior: {string.Join(", ", restored)}");
        if (failed.Count > 0)
            parts.Add($"não voltaram (o Windows não aceitou; tente de novo): {string.Join(", ", failed)}");
        parts.Add("programas fechados pelo perfil não reabrem sozinhos");
        return "Perfil restaurado: " + string.Join("; ", parts) + ".";
    }

    /// <summary>Rótulo curto da pílula do cartão do perfil: o estado
    /// em duas/três palavras, derivado da mesma régua de IsActive que
    /// manda no StatusText completo.</summary>
    internal static string PillText(IReadOnlyDictionary<string, bool>? snapshot) =>
        IsActive(snapshot) ? "Perfil aplicado" : "Perfil não aplicado";

    /// <summary>Estado do cartão do perfil.</summary>
    internal static string StatusText(IReadOnlyDictionary<string, bool>? snapshot) =>
        IsActive(snapshot)
            ? "Perfil ANTES DE JOGAR ativo: os ajustes de jogo foram ligados pelo perfil. " +
              "RESTAURAR PERFIL devolve cada ajuste ao estado em que estava antes do perfil."
            : "Um clique: liga os ajustes de jogo (energia, Modo de Jogo, Game DVR, jogos em janela e mouse), " +
              "fecha os programas sugeridos e limpa a memória. Sem administrador e sem reiniciar. " +
              "Restaurar devolve os ajustes ao estado anterior ao perfil; programas fechados não reabrem sozinhos.";
}
