namespace ResetExplode;

/// <summary>
/// Movimento reduzido: a única animação de interface é o fade do aviso
/// (toast). Efeitos de LED e cenas de benchmark são conteúdo escolhido
/// pelo usuário, não animação de interface, e não entram aqui.
/// </summary>
internal static class MotionRules
{
    /// <summary>Duração do fade em ms: zero quando o Windows pede sem animação.</summary>
    internal static int FadeDurationMs(bool clientAreaAnimation) =>
        clientAreaAnimation ? 180 : 0;
}
