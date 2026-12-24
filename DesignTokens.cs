namespace ResetExplode;

/// <summary>
/// Tokens do design system, espelhados dos recursos do Theme.xaml.
/// O acabamento vigente é a pele Mac congelada por Gabriel em
/// 2026-12-19 19:03 (fundação + casca): raios generosos, vidro quente
/// e seleção em azul cheio. Token não muda comportamento; as telas
/// migram para os tokens nas frentes seguintes. Pisos de fonte são
/// os já aprovados (corpo 14, mínimo 12) — a remodelação não pode
/// regredir legibilidade.
/// </summary>
public static class DesignTokens
{
    // Raios (Theme.xaml: RadiusPanel/RadiusCard/RadiusModal/RadiusShell/RadiusPill/RadiusSegTrack/RadiusStatePill).
    public const double RadiusPanel = 12;
    // Campo de texto (Theme.xaml: RadiusInput): raio 10 da gramática
    // de campo da Frente 0 (fila D4 §4.8).
    public const double RadiusInput = 10;
    public const double RadiusCard = 14;
    public const double RadiusModal = 20;
    public const double RadiusShell = 24;
    public const double RadiusPill = 999;
    // Trilho segmentado (Theme.xaml: RadiusSegTrack): metade da
    // altura do trilho (~36); 999 ali deformava o Border largo
    // (rodízio de 2026-12-23, defeito 1).
    public const double RadiusSegTrack = 18;
    // Pílula de estado (Theme.xaml: RadiusStatePill): metade da
    // altura da pílula (~22 = Padding 3+3 + texto 12); 999 ali
    // deformava o Border largo na mesma lente (rodízio de
    // 2026-12-23, defeito 6b).
    public const double RadiusStatePill = 11;

    // Escala de raios das pecas pequenas (Theme.xaml: RadiusPeca1..9):
    // pontos, pilulas internas, trilhos e polegares de rolagem usam
    // 1/2/3/4/6/7/8/9 — declarada na MF-PELE-TOKENS-DECLARADOS
    // (E3-02/D2) porque as paginas ja usavam a escala sem ela existir
    // no documento da pele. 0 e canto reto; 5 nao e usado como raio.
    public const double RadiusPeca1 = 1;
    public const double RadiusPeca2 = 2;
    public const double RadiusPeca3 = 3;
    public const double RadiusPeca4 = 4;
    public const double RadiusPeca6 = 6;
    public const double RadiusPeca7 = 7;
    public const double RadiusPeca8 = 8;
    public const double RadiusPeca9 = 9;

    // Respiro (Theme.xaml: SpaceXs..SpaceXxl).
    public const double SpaceXs = 4;
    public const double SpaceS = 8;
    public const double SpaceM = 12;
    public const double SpaceL = 16;
    public const double SpaceXl = 24;
    public const double SpaceXxl = 32;

    // Respiros de pagina (Theme.xaml: SpaceCard/SpaceRow): o ritmo
    // interno das paginas — respiro de cartao 14 e de linha 18 —
    // medido pelo E3-02/D1 (53 e 23 ocorrencias na MainWindow) e
    // declarado na MF-PELE-TOKENS-DECLARADOS sem mudar um pixel:
    // declarar, nao migrar, porque o visual vigente e o aprovado.
    public const double SpaceCard = 14;
    public const double SpaceRow = 18;

    // Movimento em milissegundos (Theme.xaml: MotionFast/Base/Slow).
    public const int MotionFastMs = 120;
    public const int MotionBaseMs = 150;
    public const int MotionSlowMs = 180;

    // Pisos tipográficos herdados da direção aprovada.
    public const double FontBody = 14;
    public const double FontSecondary = 13;
    public const double FontMinimum = 12;

    // Vidro em 3 degraus (Theme.xaml: GlassSurface1/2, GlassFloating)
    // e a borda translúcida das superfícies de vidro (GlassLine).
    public const string GlassSurface1 = "#08FFFFFF";
    public const string GlassSurface2 = "#0EFFFFFF";
    public const string GlassFloating = "#14FFFFFF";
    public const string GlassLine = "#14FFFFFF";
    // Botão secundário em repouso (Theme.xaml: SecondaryGlass):
    // vidro branco a .13 da gramática da Frente 0 (fila D4 §4.4).
    public const string SecondaryGlass = "#21FFFFFF";
    // Filete de luz do cartão (Theme.xaml: CardSpecular): pico do
    // gradiente no escuro (#0DFFFFFF, branco .05 — o valor visual
    // da Frente 0, preservado na correção B1 da PR #1259) e no
    // claro (#26000000, o preto translúcido dos especulares
    // irmãos GlassSpecular/PanelSpecular). Espelho completo:
    // XAML (gradiente com este pico no escuro), Palette do
    // ThemeManager (escuro/claro nestes valores), Resolve (alto
    // contraste = GrayText do sistema, como os irmãos) e Apply
    // (reconstrói o gradiente a partir do pico resolvido).
    public const string CardSpecular = "#0DFFFFFF";
    public const string CardSpecularLight = "#26000000";
    // Superfície do cartão elevado (Theme.xaml: CardSurfaceTop/
    // CardSurfaceBottom; Palette do ThemeManager nos mesmos
    // valores): os stops do degradê CardSurfaceBrush — escuro em
    // torno do CardWarm #2A2A2E (topo acima, base abaixo) e claro
    // do branco ao degrau do CardWarm claro; no alto contraste os
    // dois viram a superfície do sistema (Resolve).
    public const string CardSurfaceTop = "#35353A";
    public const string CardSurfaceTopLight = "#FFFFFF";
    public const string CardSurfaceBottom = "#27272B";
    public const string CardSurfaceBottomLight = "#EBECEE";
    // Borda luminosa do cartão elevado (Theme.xaml: CardEdgeBrush):
    // a paleta carrega o PICO do degradê, como o CardSpecular —
    // escuro #33FFFFFF (branco a 20%), claro #26000000 (o preto
    // translúcido dos especulares irmãos), alto contraste =
    // GrayText do sistema, via Resolve; o Apply reconstrói o
    // degradê do pico ao GlassLine resolvido.
    public const string CardEdge = "#33FFFFFF";
    public const string CardEdgeLight = "#26000000";
    // Sombra suave do cartão elevado (Theme.xaml: CardShadow):
    // efeito congelado consumido pela silhueta do
    // ElevatedCardFrame — nunca sobre o conteúdo (ClearType).
    public const double CardShadowBlur = 16;
    public const double CardShadowDepth = 3;
    public const double CardShadowOpacity = 0.35;

    /// <summary>Alfa (0–255) de um hex #AARRGGBB; -1 se o formato não for esse.</summary>
    public static int AlphaOf(string hex)
    {
        if (hex is null || hex.Length != 9 || hex[0] != '#')
            return -1;
        return int.TryParse(hex.AsSpan(1, 2),
            System.Globalization.NumberStyles.HexNumber,
            System.Globalization.CultureInfo.InvariantCulture, out int alfa)
            ? alfa
            : -1;
    }
}
