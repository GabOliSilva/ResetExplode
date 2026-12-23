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

    /// <summary>Manchete do herói: o uso atual da memória em uma frase
    /// ("Memória em 35% de uso."); null sem leitura válida.</summary>
    internal static string? RamHeadline(long total, long available, CultureInfo culture)
    {
        if (RamStatus(total, available, culture) is not { } ram) return null;
        double used = total - Math.Clamp(available, 0, total);
        return $"Memória em {(used / total).ToString("P0", culture)} de uso.";
    }

    /// <summary>Meta do rodapé do herói (mockup aprovado): a máquina
    /// em uma linha — CPU · GPU · uso de RAM já formatado. Parte
    /// vazia ou só com espaços é pulada; sem nenhuma parte, a linha
    /// some (""). Só apresentação: nenhum número é calculado aqui.</summary>
    internal static string HeroMeta(string? cpu, string? gpu, string? ramText) =>
        string.Join(" · ", new[] { cpu, gpu, ramText }
            .Select(p => (p ?? "").Trim())
            .Where(p => p.Length > 0));

    /// <summary>Um bloco do resultado da limpeza no herói: rótulo,
    /// valor grande e detalhe — nunca somados num placar único.</summary>
    internal sealed record ResultBlock(string Label, string Value, string Detail);

    /// <summary>
    /// Resultado da limpeza em TRÊS blocos separados (mockup aprovado
    /// de 2026-12-20; fecha a divergência (3) da PR #1216): Liberado
    /// (a subida temporária da disponibilidade + memória em espera),
    /// Fechados e enxugados (contagens separadas, com os nomes e a RAM
    /// dos fechados) e Merece atenção (pulados + não fecharam). Os
    /// textos honestos de ResultText são reaproveitados por bloco —
    /// ResultText segue existindo para o anúncio de acessibilidade e
    /// nenhum número muda.
    /// </summary>
    internal static IReadOnlyList<ResultBlock> ResultBlocks(
        CleanupResult mem, CloseResult close, CultureInfo culture,
        long? closedBytes = null)
    {
        string liberado = $"RAM disponível subiu {(mem.FreedBytes / 1048576.0).ToString("N0", culture)} MB agora com a limpeza — efeito temporário: quando um programa volta a usar a memória, o Windows traz as páginas de volta. " +
            (mem.StandbyPurged ? "Memória em espera limpa."
                               : $"Memória em espera não limpa ({mem.StandbyError}).");
        string fechadosValor = $"{PluralText.Count(close.Closed.Count, "fechado", "fechados")} · {PluralText.Count(mem.Trimmed, "enxugado", "enxugados")}";
        string fechadosDetalhe = close.Closed.Count > 0
            ? $"Fechados: {string.Join(", ", close.Closed)}" +
              (closedBytes is { } cb
                  ? $" (a RAM deles era cerca de {(cb / 1048576.0).ToString("N0", culture)} MB; volta quando reabrirem)."
                  : ".")
            : "Nenhum programa marcado foi fechado. A RAM dos fechados volta quando eles reabrirem.";
        var atencaoValorPartes = new List<string>();
        var atencaoDetalhePartes = new List<string>();
        if (mem.Skipped > 0)
        {
            atencaoValorPartes.Add(PluralText.Count(mem.Skipped, "pulado", "pulados"));
            atencaoDetalhePartes.Add("Pulados: protegidos ou em primeiro plano.");
        }
        if (close.NotClosed.Count > 0)
        {
            atencaoValorPartes.Add(PluralText.Count(close.NotClosed.Count, "não fechou", "não fecharam"));
            atencaoDetalhePartes.Add($"Não fecharam (podem ter algo não salvo ou pedir confirmação): {string.Join(", ", close.NotClosed)}.");
        }
        string atencaoValor = atencaoValorPartes.Count == 0 ? "Nada pendente" : string.Join(" · ", atencaoValorPartes);
        string atencaoDetalhe = atencaoDetalhePartes.Count == 0
            ? "Nada foi forçado, para não perder trabalho não salvo."
            : string.Join(" ", atencaoDetalhePartes) + " Nada foi forçado.";
        return new[]
        {
            new ResultBlock("Liberado",
                $"+{(mem.FreedBytes / 1048576.0).ToString("N0", culture)} MB", liberado),
            new ResultBlock("Fechados e enxugados", fechadosValor, fechadosDetalhe),
            new ResultBlock("Merece atenção", atencaoValor, atencaoDetalhe),
        };
    }

    /// <summary>Confirmação do OTIMIZA com a lista de programas marcados.</summary>
    internal static string ConfirmText(IEnumerable<string>? titles)
    {
        var list = titles?.ToList() ?? new List<string>();
        string joined = list.Count == 0 ? "nenhum programa marcado"
                                         : string.Join("\n", list.Select(t => $"  • {t}"));
        return "O RESET OTIMIZA vai:\n\n" +
               "1. Limpar a memória em espera e enxugar a RAM dos programas em segundo plano (os protegidos e o programa em uso ficam de fora; o efeito dessa parte é temporário).\n" +
               $"2. Fechar os programas marcados:\n{joined}\n\n" +
               "Salve o que estiver aberto nesses programas antes. Continuar?";
    }

    /// <summary>
    /// Resultado da limpeza de memória + fechamento de programas, em
    /// partes separadas e honestas (resolve o P-26): fechar programa
    /// libera a RAM dele até ele reabrir; enxugar só faz a
    /// disponibilidade subir agora, porque o Windows traz as páginas
    /// de volta quando o programa volta a usar a memória. Nada de um
    /// número único de "memória liberada" misturando os dois.
    /// </summary>
    internal static string ResultText(
        CleanupResult mem, CloseResult close, CultureInfo culture,
        long? closedBytes = null)
    {
        var parts = new List<string>();
        if (close.Closed.Count > 0)
            parts.Add($"Programas fechados: {string.Join(", ", close.Closed)}" +
                      (closedBytes is { } cb
                          ? $" (a RAM deles era cerca de {(cb / 1048576.0).ToString("N0", culture)} MB; volta quando reabrirem)"
                          : ""));
        if (close.NotClosed.Count > 0)
            parts.Add($"não fecharam (podem ter algo não salvo ou pedir confirmação): {string.Join(", ", close.NotClosed)}");
        parts.Add($"RAM disponível subiu {(mem.FreedBytes / 1048576.0).ToString("N0", culture)} MB agora com a limpeza — efeito temporário: quando um programa volta a usar a memória, o Windows traz as páginas de volta");
        parts.Add(mem.StandbyPurged ? "memória em espera limpa"
                                    : $"memória em espera não limpa ({mem.StandbyError})");
        parts.Add(PluralText.Count(mem.Trimmed, "programa enxugado", "programas enxugados"));
        if (mem.Skipped > 0)
            parts.Add($"{PluralText.Count(mem.Skipped, "pulado", "pulados")} (protegido ou em primeiro plano)");
        return string.Join(" · ", parts) + ".";
    }

    /// <summary>
    /// Resumo para o histórico local: só contagens e memória, sem nomes dos
    /// programas fechados. A subida da disponibilidade é registrada como
    /// o que ela é: efeito temporário da limpeza, não liberação definitiva.
    /// </summary>
    internal static string HistorySummary(
        CleanupResult mem, CloseResult close, CultureInfo culture) =>
        $"RAM disponível subiu {(mem.FreedBytes / 1048576.0).ToString("N0", culture)} MB na limpeza (efeito temporário); " +
        $"{PluralText.Count(close.Closed.Count, "programa fechado", "programas fechados")}, {PluralText.Count(close.NotClosed.Count, "não fechado", "não fechados")}; " +
        $"{PluralText.Count(mem.Trimmed, "programa enxugado", "programas enxugados")}, {PluralText.Count(mem.Skipped, "pulado", "pulados")}.";

    /// <summary>
    /// Estado da lista de programas para fechar: lendo, vazia ou com
    /// itens ("" = nada a dizer, a lista fala por si).
    /// </summary>
    internal static string AppsStatus(bool loading, int count) =>
        loading ? "Lendo os programas abertos…"
        : count <= 0 ? "Nenhum programa aberto para fechar no momento."
        : "";

    /// <summary>
    /// Prévia do RESTAURAR ORIGINAIS (MF-RESTAURAR-ORIGINAIS-PREVIA):
    /// a confirmação lista os ajustes que têm o valor original guardado
    /// (título e estado atual), em vez da pergunta genérica no escuro —
    /// é a restauração mais ampla do app e era a de prévia mais pobre
    /// (E1-02, lacuna L1). Só entram os ajustes passados pelo chamador
    /// (os com backup); título vazio é pulado e título repetido entra
    /// uma vez. A lista visível tem teto de 8 itens e resume o resto
    /// ("e mais N ajustes"), no padrão do esboço da E1-02. Sem ajuste,
    /// devolve a mesma frase informativa que a tela já mostra nesse caso.
    /// </summary>
    internal static string RestoreOriginalsConfirmText(
        IEnumerable<(string Title, bool IsOn)>? backed)
    {
        var list = new List<(string Title, bool IsOn)>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (title, isOn) in backed ?? Enumerable.Empty<(string, bool)>())
        {
            string clean = (title ?? "").Trim();
            if (clean.Length == 0 || !seen.Add(clean)) continue;
            list.Add((clean, isOn));
        }
        if (list.Count == 0)
            return "Nenhum ajuste foi alterado pelo RESET EXPLODE ainda.";
        string header = list.Count == 1
            ? "Voltar o ajuste abaixo para como estava antes do RESET EXPLODE alterá-lo?"
            : $"Voltar os {list.Count} ajustes abaixo para como estavam antes do RESET EXPLODE alterá-los?";
        var lines = list.Take(8)
            .Select(item => $"  • {item.Title} (hoje: {(item.IsOn ? "ligado" : "desligado")})")
            .ToList();
        if (list.Count > 8)
            lines.Add($"  • e mais {list.Count - 8} {PluralText.Word(list.Count - 8, "ajuste", "ajustes")}");
        return header + "\n\n" + string.Join("\n", lines) +
               "\n\nSó entram os ajustes que o RESET EXPLODE alterou, com o valor original guardado. Continuar?";
    }

    /// <summary>Status de um ajuste após tentar aplicar/desligar.</summary>
    internal static string TweakStatus(bool isOn, bool turnOn, bool needsRestart) =>
        isOn == turnOn
            ? (turnOn ? "Aplicado." : "Desligado.") +
              (needsRestart ? " Reinicie o PC para valer." : "")
            : "O Windows não aceitou a mudança (pode exigir administrador).";
}
