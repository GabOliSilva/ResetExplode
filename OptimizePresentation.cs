using System.Globalization;

namespace ResetExplode;

/// <summary>
/// Apresentação pura do RESET OTIMIZA: uso de RAM, confirmação, resultado
/// da limpeza e status dos ajustes do Windows. Sem UI.
/// </summary>
internal static class OptimizePresentation
{
    /// <summary>Estado da RAM (texto + fração da barra); null sem leitura.</summary>
    internal static (string Text, double Fraction)? RamStatus(
        long total, long available, CultureInfo culture)
    {
        if (total <= 0) return null;
        // Leitura implausível (disponível fora de 0..total) é limitada:
        // fração negativa inverteria a barra na janela.
        double used = total - Math.Clamp(available, 0, total);
        string text = $"{(used / 1073741824.0).ToString("0.0", culture)} de " +
                      $"{(total / 1073741824.0).ToString("0.0", culture)} GB · " +
                      (used / total).ToString("P0", culture);
        return (text, used / total);
    }

    /// <summary>Confirmação do OTIMIZA com a lista de programas marcados.</summary>
    internal static string ConfirmText(IEnumerable<string>? titles)
    {
        var list = titles?.ToList() ?? new List<string>();
        string joined = list.Count == 0 ? "nenhum programa marcado"
                                         : string.Join("\n", list.Select(t => $"  • {t}"));
        return "O RESET OTIMIZA vai:\n\n" +
               "1. Limpar a memória em espera e enxugar a RAM dos programas.\n" +
               $"2. Fechar os programas marcados:\n{joined}\n\n" +
               "Salve o que estiver aberto nesses programas antes. Continuar?";
    }

    /// <summary>Resultado da limpeza de memória + fechamento de programas.</summary>
    internal static string ResultText(
        CleanupResult mem, CloseResult close, CultureInfo culture)
    {
        var parts = new List<string>
        {
            $"Memória liberada: {(mem.FreedBytes / 1048576.0).ToString("N0", culture)} MB",
            mem.StandbyPurged ? "memória em espera limpa"
                              : $"memória em espera não limpa ({mem.StandbyError})",
        };
        if (close.Closed.Count > 0) parts.Add($"fechados: {string.Join(", ", close.Closed)}");
        if (close.NotClosed.Count > 0)
            parts.Add($"não fecharam (podem ter algo não salvo ou pedir confirmação): {string.Join(", ", close.NotClosed)}");
        return string.Join(" · ", parts) + ".";
    }

    /// <summary>
    /// Resumo para o histórico local: só contagens e memória, sem nomes dos
    /// programas fechados.
    /// </summary>
    internal static string HistorySummary(
        CleanupResult mem, CloseResult close, CultureInfo culture) =>
        $"Memória liberada: {(mem.FreedBytes / 1048576.0).ToString("N0", culture)} MB; " +
        $"{PluralText.Count(close.Closed.Count, "programa fechado", "programas fechados")}, {PluralText.Count(close.NotClosed.Count, "não fechado", "não fechados")}.";

    /// <summary>
    /// Estado da lista de programas para fechar: lendo, vazia ou com
    /// itens ("" = nada a dizer, a lista fala por si).
    /// </summary>
    internal static string AppsStatus(bool loading, int count) =>
        loading ? "Lendo os programas abertos…"
        : count <= 0 ? "Nenhum programa aberto para fechar no momento."
        : "";

    /// <summary>Status de um ajuste após tentar aplicar/desligar.</summary>
    internal static string TweakStatus(bool isOn, bool turnOn, bool needsRestart) =>
        isOn == turnOn
            ? (turnOn ? "Aplicado." : "Desligado.") +
              (needsRestart ? " Reinicie o PC para valer." : "")
            : "O Windows não aceitou a mudança (pode exigir administrador).";
}
