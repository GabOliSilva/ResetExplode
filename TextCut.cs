namespace ResetExplode;

/// <summary>
/// Corte de texto livre por teto de caracteres sem partir par de
/// surrogates (emoji e afins) ao meio: a metade solta viraria Unicode
/// inválido na tela, no log e no relatório. Mesma regra que o log e o
/// histórico já aplicavam nos cortes deles, agora num lugar só.
/// </summary>
internal static class TextCut
{
    /// <summary>Prefixo de até <paramref name="max"/> caracteres; se o
    /// corte cairia entre as duas metades de um par de surrogates,
    /// devolve um caractere a menos. Teto menor ou igual a zero
    /// devolve vazio; texto dentro do teto volta intacto.</summary>
    internal static string Prefix(string? text, int max)
    {
        if (string.IsNullOrEmpty(text) || max <= 0) return "";
        if (text.Length <= max) return text;
        int cut = max;
        if (char.IsHighSurrogate(text[cut - 1])) cut--;
        return text[..cut];
    }
}
