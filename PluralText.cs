namespace ResetExplode;

/// <summary>
/// Pluralização simples em português para contagens na tela:
/// 1 usa o singular, qualquer outro valor (inclusive 0 e negativo
/// saneado para 0 na exibição da contagem) usa o plural. Evita o
/// texto preguiçoso "evento(s)"/"disco(s)" e o erro "1 jogos".
/// </summary>
internal static class PluralText
{
    /// <summary>"1 evento" / "12 eventos" (contagem negativa vira 0).</summary>
    internal static string Count(int count, string singular, string plural)
    {
        int n = Math.Max(0, count);
        return n == 1 ? $"1 {singular}" : $"{n} {plural}";
    }

    /// <summary>Só a palavra certa para a contagem, sem o número.</summary>
    internal static string Word(int count, string singular, string plural) =>
        count == 1 ? singular : plural;
}
