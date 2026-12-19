namespace ResetExplode;

/// <summary>
/// Selo de impacto da inicialização (item 3, parte 2, da fila de
/// Otimização/Upgrade aprovada por Gabriel em 2026-12-19).
/// Lógica pura sobre a entrada já lida pelo StartupManager.
///
/// Honestidade do selo: o Windows mede o impacto real da
/// inicialização pelo tempo de boot de cada programa, e esse
/// histórico não está disponível para o app — inventar um selo
/// "alto/médio/baixo" seria chute. O selo aqui usa só fato
/// verificável da própria entrada, na mesma precedência do
/// estado exibido na página Inicialização (StartupEntry.State):
/// ilegível ou estado não lido = SEM LEITURA; arquivo que não
/// existe ou programa desativado = NÃO PESA (não abre com o
/// Windows); ativado = PESA (abre junto com o Windows, é isso
/// que o selo afirma — nada além disso).
///
/// A gestão continua só na página Inicialização: ativar,
/// desativar, remover e restaurar (com backup) ficam lá. Na
/// Otimização este selo é resumo só de leitura.
/// </summary>
internal static class StartupImpact
{
    internal enum Seal { Weight, NoWeight, Unknown }

    internal readonly record struct Verdict(Seal Seal, string Text);

    internal static Verdict For(StartupEntry e)
    {
        if (e.Unreadable)
            return new Verdict(Seal.Unknown,
                "SEM LEITURA — valor ilegível no registro; sem chutar impacto nem remover.");
        if (e.ApprovalUnreadable)
            return new Verdict(Seal.Unknown,
                "SEM LEITURA — não deu para ler se está ativado.");
        if (e.FileMissing)
            return new Verdict(Seal.NoWeight,
                "NÃO PESA — o arquivo não existe mais; não abre com o Windows.");
        if (!e.Enabled)
            return new Verdict(Seal.NoWeight,
                "NÃO PESA — desativado; não abre com o Windows.");
        return new Verdict(Seal.Weight,
            "PESA — ativado: abre junto com o Windows.");
    }

    /// <summary>Resumo para a Otimização: contagens por selo e os
    /// nomes dos que pesam (na ordem da lista, que o
    /// StartupManager já entrega ordenada por nome; acima de 12,
    /// resume com "e mais N"). Fonte que falhou ao ler é dita no
    /// texto — lista parcial não pode parecer completa (C-13).
    /// Sem entradas e sem falhas: nenhum programa na
    /// inicialização. Sem entradas COM falhas: ausência honesta,
    /// não "nenhum".</summary>
    internal static string Summary(
        IReadOnlyList<StartupEntry>? entries,
        IReadOnlyList<string>? failedSources)
    {
        var list = entries ?? Array.Empty<StartupEntry>();
        var failed = failedSources ?? Array.Empty<string>();
        if (list.Count == 0)
            return failed.Count > 0
                ? "Inicialização: não deu para ler a lista completa " +
                  $"(fontes sem leitura: {string.Join(", ", failed)})."
                : "Inicialização: nenhum programa abre junto com o Windows.";
        int weight = 0, noWeight = 0, unknown = 0;
        var heavyNames = new List<string>();
        foreach (var e in list)
        {
            switch (For(e).Seal)
            {
                case Seal.Weight: weight++; heavyNames.Add(e.Name); break;
                case Seal.NoWeight: noWeight++; break;
                default: unknown++; break;
            }
        }
        var parts = new List<string>
        {
            $"Inicialização: {PluralText.Count(list.Count, "programa", "programas")} na lista; " +
            $"{weight} {(weight == 1 ? "ativo (pesa" : "ativos (pesam")} na entrada), " +
            $"{noWeight} {(noWeight == 1 ? "não pesa" : "não pesam")}, {unknown} sem leitura.",
        };
        if (heavyNames.Count > 0)
        {
            string names = heavyNames.Count <= 12
                ? string.Join(", ", heavyNames)
                : string.Join(", ", heavyNames.Take(12)) + $" e mais {heavyNames.Count - 12}";
            parts.Add($"Ativos: {names}.");
        }
        if (failed.Count > 0)
            parts.Add($"Fontes sem leitura: {string.Join(", ", failed)} — a lista pode estar incompleta.");
        parts.Add("Para desativar ou remover com restauração, use a página Inicialização.");
        return string.Join("\n", parts);
    }
}
