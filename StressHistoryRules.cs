namespace ResetExplode;

/// <summary>
/// Histórico circular de temperatura do stress test e acompanhamento da
/// máxima. Sem UI: a janela guarda as listas e os valores.
/// </summary>
internal static class StressHistoryRules
{
    /// <summary>
    /// Acrescenta a amostra (se houver) removendo só a mais antiga quando
    /// passa da capacidade, e devolve a nova máxima. A máxima só sobe e só
    /// é acompanhada quando <paramref name="trackMax"/> está ativo (teste
    /// rodando). Amostra NaN entra no histórico, mas nunca vira máxima.
    /// </summary>
    internal static float Append(List<double> history, float? sample,
        int capacity, bool trackMax, float currentMax)
    {
        if (sample is not float value) return currentMax;
        history.Add(value);
        if (history.Count > capacity) history.RemoveAt(0);
        return trackMax && value > currentMax ? value : currentMax;
    }
}
