namespace ResetExplode;

/// <summary>
/// Apresentação da gravação de sessão de sensores: o estado curto do
/// cabeçalho do expansor na página Sensores (spec de Sensores do zero,
/// §6). Função pura do estado — gravando mostra o decorrido; sessão
/// recuperada aguardando exportação se anuncia; com amostras paradas,
/// pronta para exportar; sem nada, nenhuma sessão gravada (o texto do
/// mockup aprovado). O texto longo de estado continua sendo o
/// SessionStatus dentro do corpo do expansor.
/// </summary>
internal static class SessionPresentation
{
    internal static string ShortText(bool recording, TimeSpan elapsed,
        bool recoveredPending, int samples)
    {
        if (recording) return $"Gravando · {elapsed:mm\\:ss}";
        if (recoveredPending) return "Sessão recuperada aguardando exportação";
        if (samples > 0) return "Parada · sessão pronta para exportar";
        return "Parada · nenhuma sessão gravada";
    }
}
