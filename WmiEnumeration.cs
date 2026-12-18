namespace ResetExplode;

/// <summary>
/// Laço de enumeração com descarte garantido de cada item, extraído do
/// WmiQuery (C-40) para ser testado sem WMI de verdade: ao avançar, o item
/// anterior é descartado; ao sair com break/return, ao abandonar a
/// enumeração (Dispose do enumerador) ou com exceção da fonte, o item da
/// iteração corrente é descartado no finally — cada item entregue é
/// descartado exatamente uma vez, e item nunca puxado nunca é descartado.
/// Quem consome só pode usar o item durante a iteração — nunca guardar
/// para depois, porque ele já terá sido descartado.
/// </summary>
internal static class WmiEnumeration
{
    internal static IEnumerable<T> WithDisposal<T>(IEnumerable<T> source, Action<T> disposeItem)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(disposeItem);
        return Core(source, disposeItem);
    }

    private static IEnumerable<T> Core<T>(IEnumerable<T> source, Action<T> disposeItem)
    {
        T? atual = default;
        bool temAtual = false;
        try
        {
            foreach (T item in source)
            {
                atual = item;
                temAtual = true;
                yield return item;
                // Marca como já descartado ANTES de descartar: se o
                // próprio descarte lançar, o finally não tenta de novo.
                temAtual = false;
                atual = default;
                disposeItem(item);
            }
        }
        finally
        {
            // Saída antecipada (break/return/exceção/abandono): o item da
            // iteração corrente ainda não passou pelo descarte do laço.
            if (temAtual) disposeItem(atual!);
        }
    }
}
