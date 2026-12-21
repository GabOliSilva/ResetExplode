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
    // Raios (Theme.xaml: RadiusPanel/RadiusCard/RadiusModal/RadiusShell/RadiusPill).
    public const double RadiusPanel = 12;
    // Campo de texto (Theme.xaml: RadiusInput): raio 10 da gramática
    // de campo da Frente 0 (fila D4 §4.8).
    public const double RadiusInput = 10;
    public const double RadiusCard = 14;
    public const double RadiusModal = 20;
    public const double RadiusShell = 24;
    public const double RadiusPill = 999;

    // Respiro (Theme.xaml: SpaceXs..SpaceXxl).
    public const double SpaceXs = 4;
    public const double SpaceS = 8;
    public const double SpaceM = 12;
    public const double SpaceL = 16;
    public const double SpaceXl = 24;
    public const double SpaceXxl = 32;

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
    // Pico do filete do cartao (Theme.xaml: CardSpecular): branco
    // .05 no escuro; no claro o especular irmao usa preto a .15
    // (#26000000, precedente de GlassSpecular/PanelSpecular).
    public const string CardSpecularPicoEscuro = "#0DFFFFFF";
    public const string CardSpecularPicoClaro = "#26000000";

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
