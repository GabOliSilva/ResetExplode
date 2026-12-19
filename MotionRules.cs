namespace ResetExplode;

/// <summary>
/// Escala de movimento do Design System v2 (Linear x Raycast), secao 6 do
/// estudo de design sofisticado: duracoes de 80 a 180 ms, nada acima disso
/// entre transicoes discretas, e respeito ao modo de movimento reduzido do
/// Windows (AnimationsEnabled / SystemParameters.ClientAreaAnimation).
/// Hoje a unica animacao de interface e o fade do aviso (toast); efeitos de
/// LED e cenas de benchmark sao conteudo escolhido pelo usuario, nao
/// animacao de interface, e nao entram aqui. As constantes sao a fonte
/// unica que as frentes de paleta, navegacao, overlay e toast devem usar
/// ao implementar as microinteracoes especificadas na secao 6.4 - nenhuma
/// frente digita duracao solta no controle.
/// </summary>
internal static class MotionRules
{
    /// <summary>Feedback tatil imediato: fundo de hover, anel de foco, estado pressionado (6.2).</summary>
    internal const int InstantMs = 80;

    /// <summary>Fechamentos e saidas; retorno de hover; deslize de selecao de 1 item (6.2).</summary>
    internal const int FastMs = 120;

    /// <summary>Padrao: deslize de selecao, troca de pagina, expansao, saida de toast (6.2).</summary>
    internal const int StandardMs = 150;

    /// <summary>Aberturas percebidas: paleta Ctrl+K, modais, entrada de toast. Teto discreto (6.2).</summary>
    internal const int EmphasisMs = 180;

    /// <summary>Rotacao continua do indicador de carregamento: 360 graus lineares (6.4.9).</summary>
    internal const int SpinnerCycleMs = 900;

    /// <summary>Espera antes de mostrar o spinner: operacao mais rapida que isso nao mostra nada (6.4.9).</summary>
    internal const int SpinnerDelayMs = 200;

    /// <summary>Ciclo do pulso de skeleton e de "coletando" (6.4.9). Nunca em texto legivel nem em numero.</summary>
    internal const int SkeletonPulseCycleMs = 800;

    /// <summary>Segmento indeterminado da barra de progresso, ciclo linear (6.4.10).</summary>
    internal const int IndeterminateCycleMs = 1200;

    /// <summary>Atraso do tooltip no hover; no foco de teclado ele e imediato (6.4.11).</summary>
    internal const int TooltipDelayMs = 600;

    /// <summary>Duracao do fade em ms: zero quando o Windows pede sem animacao.</summary>
    internal static int FadeDurationMs(bool clientAreaAnimation) =>
        EffectiveMs(EmphasisMs, clientAreaAnimation);

    /// <summary>
    /// Duracao efetiva de qualquer transicao discreta: com o movimento
    /// reduzido do Windows ativo, toda duracao de 80-180 ms vira 0 ms
    /// (troca instantanea de estado), conforme a tabela da secao 6.7.
    /// </summary>
    internal static int EffectiveMs(int durationMs, bool clientAreaAnimation) =>
        clientAreaAnimation ? durationMs : 0;

    /// <summary>
    /// A selecao desliza ate 3 itens de distancia; salto maior troca de
    /// lugar sem deslize, so com o desvanecer cruzado de 80 ms (6.4.3).
    /// Durante a digitacao na paleta a selecao volta ao primeiro resultado
    /// sem animacao - isso e distancia tratada pela frente, nao por aqui.
    /// </summary>
    internal static bool SelectionSlides(int distance) =>
        Math.Abs(distance) is >= 1 and <= 3;

    /// <summary>Duracao do movimento do fundo de selecao conforme a distancia (6.4.3).</summary>
    internal static int SelectionDurationMs(int distance, bool clientAreaAnimation)
    {
        if (!clientAreaAnimation) return 0;
        int d = Math.Abs(distance);
        return d <= 1 ? FastMs : d <= 3 ? StandardMs : InstantMs;
    }
}
