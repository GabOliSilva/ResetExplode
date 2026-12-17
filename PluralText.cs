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

    /// <summary>Mesma regra para contagem longa (erros de memória).</summary>
    internal static string Count(long count, string singular, string plural)
    {
        long n = Math.Max(0, count);
        return n == 1 ? $"1 {singular}" : $"{n} {plural}";
    }

    /// <summary>"100+ erros" quando a leitura bateu no teto: a
    /// contagem é piso, não exata. Sem teto, regra normal.</summary>
    internal static string CountCapped(int count, bool capped,
        string singular, string plural)
    {
        int n = Math.Max(0, count);
        return capped ? $"{n}+ {plural}" : Count(n, singular, plural);
    }

    /// <summary>Palavra para contagem com teto exibido ("1000+"):
    /// capada é sempre plural; sem teto, 1 pede singular.</summary>
    internal static string WordCapped(int count, bool capped, string singular, string plural) =>
        !capped && count == 1 ? singular : plural;

    /// <summary>Só a palavra certa para a contagem, sem o número.</summary>
    internal static string Word(int count, string singular, string plural) =>
        count == 1 ? singular : plural;

    /// <summary>Palavra para quantidade fracionária exibida com uma
    /// casa ("1 dia" / "2,5 dias"): decide pelo valor arredondado que
    /// a tela mostra, não pelo cru — 0,96 e 1,04 exibem "1" e pedem
    /// singular ("1 dias" era o defeito); não finito cai no plural.</summary>
    internal static string Word(double count, string singular, string plural) =>
        Math.Round(count, 1, MidpointRounding.AwayFromZero) == 1
            ? singular : plural;
}
