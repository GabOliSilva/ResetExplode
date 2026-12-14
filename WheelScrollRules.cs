namespace ResetExplode;

/// <summary>
/// Matemática pura da rodinha do mouse (sem WPF): a janela lê o evento e
/// aplica o deslocamento no ScrollViewer certo. Existe porque a rolagem
/// padrão do framework não descia em validação real (2026-12-14, GAB-6):
/// a rodinha para cima, arrastar a barra e Page Down funcionavam, mas a
/// rodinha para baixo não movia nenhuma página. Com o deslocamento
/// calculado aqui e aplicado via ScrollToVerticalOffset (o mesmo caminho
/// do arrasto, que funciona), os dois sentidos ficam determinísticos.
/// </summary>
internal static class WheelScrollRules
{
    /// <summary>Altura de uma linha de rolagem, a mesma do LineDown do WPF.</summary>
    internal const double LineHeight = 16;

    /// <summary>Linhas por clique da rodinha quando o Windows não informa.</summary>
    internal const int DefaultWheelLines = 3;

    /// <summary>
    /// Dá para rolar neste sentido? Delta negativo é rodinha para baixo
    /// (conteúdo sobe, deslocamento aumenta); positivo é para cima.
    /// A folga de meio pixel evita prender a rolagem num resíduo de
    /// arredondamento de layout perto das pontas.
    /// </summary>
    internal static bool CanScroll(double offset, double scrollable, int delta)
    {
        if (delta == 0 || !double.IsFinite(offset) || !double.IsFinite(scrollable))
            return false;
        return delta < 0 ? offset < scrollable - 0.5 : offset > 0.5;
    }

    /// <summary>
    /// Novo deslocamento vertical para um evento da rodinha, preso entre
    /// 0 e o máximo rolável. Um clique padrão tem delta 120 e move as
    /// linhas configuradas no Windows (WheelScrollLines; negativo é uma
    /// página inteira). Deltas menores, de rodinha de alta resolução,
    /// movem proporcionalmente, sem perder o movimento.
    /// <paramref name="logicalUnits"/> marca lista/grade, cujo
    /// deslocamento é medido em itens, não em pixels: nelas o passo é o
    /// número de linhas em itens, sem multiplicar pela altura da linha
    /// (senão um clique pularia dezenas de itens). No modo página o
    /// viewport já está na unidade certa nos dois casos.
    /// </summary>
    internal static double NewOffset(
        double offset, double scrollable, double viewport, int delta, int wheelLines,
        bool logicalUnits = false)
    {
        double max = double.IsFinite(scrollable) ? Math.Max(0, scrollable) : 0;
        double current = double.IsFinite(offset) ? Math.Clamp(offset, 0, max) : 0;
        if (delta == 0 || max == 0 || !double.IsFinite(offset))
            return current;
        // Valores absurdos vindos do sistema/mouse (linhas gigantes,
        // delta agregado enorme) são presos a uma faixa sã: em
        // validação real (GAB-6) descer lançava OverflowException
        // contida e a página não movia, enquanto subir funcionava.
        double safeDelta = Math.Clamp((double)delta, -1200, 1200);
        double lines = wheelLines == 0 ? DefaultWheelLines
            : Math.Clamp(wheelLines, 1, 100);
        double step = wheelLines < 0
            ? Math.Min(max, double.IsFinite(viewport) ? Math.Max(0, viewport) : 0)
            : lines * (logicalUnits ? 1 : LineHeight);
        return Math.Clamp(current - safeDelta / 120.0 * step, 0, max);
    }

    /// <summary>
    /// Acumula o passo fracionário da rodinha de alta resolução: só a
    /// parte inteira (1 px ou 1 item) é aplicada agora e o resíduo fica
    /// para os próximos eventos. Sem isso, descer 0,4 px por evento era
    /// truncado pelo offset inteiro e nunca saía do lugar, enquanto
    /// subir 0,4 px movia — a assimetria vista em validação real
    /// (GAB-6). Trocar de sentido descarta o resíduo anterior, para a
    /// página não andar para o lado errado ao inverter a rodinha.
    /// </summary>
    internal static (double Step, double Remainder) AccumulateStep(
        double remainder, double rawStep)
    {
        if (!double.IsFinite(rawStep) || rawStep == 0)
            return (0, double.IsFinite(remainder) ? remainder : 0);
        double kept = double.IsFinite(remainder)
            && Math.Sign(remainder) == Math.Sign(rawStep) ? remainder : 0;
        double total = Math.Clamp(kept + rawStep, -100000, 100000);
        double step = Math.Truncate(total);
        return (step, total - step);
    }
}
