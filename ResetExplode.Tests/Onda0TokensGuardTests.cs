using System.Windows.Media;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Onda 0 — Fundação da Direção A "Instrumento" (estudo de design
/// 2026-12-24, síntese §§2/3/5; ordem de Gabriel de 2026-12-24 e
/// retomada de 2026-12-27): os TOKENS novos nos três espelhos da
/// casa (Theme.xaml, Palette do ThemeManager e DesignTokens), sem
/// mudar chave existente — nenhuma tela quebra; moldura DWM/Mica,
/// navegação/foco e telas-herói são PRs seguintes da Onda 0/1.
/// Escada de superfícies: canvas #0A0C10 (Bg), S1 #10131A
/// (Panel/PanelWarm), S2 #161B24 (Card/CardWarm), S3 #1D2431
/// (Hover/CardHero/CardSurfaceTop), S4 #262F40 (flutuantes, via
/// OverlayGlass/SegSelected); hairline branco a 7% (#12FFFFFF em
/// Line/GlassLine) e luz de topo branco a 5% (#0DFFFFFF, pico do
/// CardSpecular, já vigente). Textos #F2F5F9/#9AA7B8 e o Texto 3
/// AJUSTADO: o #5F6E82 da especificação reprova WCAG AA em todas
/// as superfícies (3,32:1 no cartão S2), então o Faint sobe o
/// mínimo na mesma família para #7C8DA3 (5,09:1 no S2, 4,59:1 no
/// S3); em S4 (flyout) metadado não é corpo — quem lê ali é o
/// Texto 2 (5,50:1). Acento #4F8CFF (preenchimento) com o par de
/// texto #82B4FF em chave nova AccentText; OK #35C48D, atenção
/// #E8B33C e o perigo #FF7166 já aprovado, sem mudança. Raios
/// 6/10/14/20 (controle novo, painel interno, cartão, modal/casca),
/// grade de 4px com degraus novos 20/40, escala tipográfica
/// 11/12/13/14/16/20/25/32/44–56 como tokens (consumo nas
/// telas-herói; o piso de corpo 14 e o mínimo 12 não regridem) e
/// sombra de flutuante 0 12 32 a 45% como token novo (a sombra do
/// cartão elevado segue até a migração de consumo). O modo claro
/// não muda nesta PR: a Direção A especifica o escuro, que é o
/// principal; o claro segue a paleta vigente.
/// </summary>
public sealed class Onda0TokensGuardTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static string Tema() =>
        File.ReadAllText(Path.Combine(Raiz, "Theme.xaml"));

    private static string Gerenciador() =>
        File.ReadAllText(Path.Combine(Raiz, "ThemeManager.cs"));

    private static string Tokens() =>
        File.ReadAllText(Path.Combine(Raiz, "DesignTokens.cs"));

    private static Dictionary<string, (string Dark, string Light)> Paleta() =>
        ThemeManager.Palette
            .Where(p => p.Key is string)
            .ToDictionary(p => (string)p.Key, p => (p.Dark, p.Light));

    private static Color Parse(string hex) =>
        (Color)ColorConverter.ConvertFromString(hex);

    private static double Luminance(Color c)
    {
        static double Channel(byte v)
        {
            double s = v / 255.0;
            return s <= 0.03928 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4);
        }
        return 0.2126 * Channel(c.R) + 0.7152 * Channel(c.G) + 0.0722 * Channel(c.B);
    }

    private static double Contrast(string a, string b)
    {
        double la = Luminance(Parse(a)), lb = Luminance(Parse(b));
        return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);
    }

    [Theory]
    [InlineData("Bg", "#0A0C10")]
    [InlineData("Panel", "#10131A")]
    [InlineData("PanelWarm", "#10131A")]
    [InlineData("Card", "#161B24")]
    [InlineData("CardWarm", "#161B24")]
    [InlineData("Hover", "#1D2431")]
    [InlineData("CardHero", "#1D2431")]
    [InlineData("CardSurfaceTop", "#1D2431")]
    [InlineData("CardSurfaceBottom", "#161B24")]
    [InlineData("GlassTop", "#1D2431")]
    [InlineData("GlassBottom", "#10131A")]
    [InlineData("GlassWarm", "#80161B24")]
    [InlineData("Line", "#12FFFFFF")]
    [InlineData("GlassLine", "#12FFFFFF")]
    [InlineData("CardEdge", "#1AFFFFFF")]
    [InlineData("Fg", "#F2F5F9")]
    [InlineData("Muted", "#9AA7B8")]
    [InlineData("Faint", "#7C8DA3")]
    [InlineData("Accent", "#4F8CFF")]
    [InlineData("AccentText", "#82B4FF")]
    [InlineData("ThumbDrag", "#4F8CFF")]
    [InlineData("RingRam", "#4F8CFF")]
    [InlineData("ChartCpu", "#4F8CFF")]
    [InlineData("Success", "#35C48D")]
    [InlineData("SuccessText", "#35C48D")]
    [InlineData("SwitchOn", "#35C48D")]
    [InlineData("RingDisk", "#35C48D")]
    [InlineData("ChartGpu", "#35C48D")]
    [InlineData("Warning", "#E8B33C")]
    [InlineData("DangerText", "#FF7166")]
    [InlineData("AccentSoft", "#294F8CFF")]
    [InlineData("WarnEdge", "#8CE8B33C")]
    [InlineData("WarnSoft", "#0FE8B33C")]
    [InlineData("OverlayBg", "#E60A0C10")]
    [InlineData("OverlayFg", "#F2F5F9")]
    [InlineData("OverlayMuted", "#9AA7B8")]
    [InlineData("OverlayFaint", "#7C8DA3")]
    public void PaletaEscura_EhADirecaoA(string chave, string esperado)
    {
        Assert.Equal(esperado, Paleta()[chave].Dark, ignoreCase: true);
        // O XAML carrega o mesmo valor do escuro (espelho da casa);
        // o CardEdge é o pico de degradê, conferido pelo stop.
        if (chave != "CardEdge")
            Assert.Contains($"x:Key=\"{chave}\" Color=\"{esperado}\"", Tema());
    }

    [Fact]
    public void Degrades_SeguemAFamiliaDoAcentoEDaEscada()
    {
        string tema = Tema();
        string gerenciador = Gerenciador();
        // Primário/nav ativo: família do acento, mais escuro que o
        // preenchimento para o texto branco ler (3,97:1 no topo).
        foreach (string hex in new[] { "#3D7BF0", "#1F5FD6" })
        {
            Assert.Contains(hex, tema);
            Assert.Contains(hex, gerenciador);
        }
        // Flutuante S4 no vidro do overlay e no chip segmentado.
        Assert.Contains("#94262F40", tema);
        Assert.Contains("#75262F40", tema);
        Assert.Contains("#262F40", tema);
        // Tintas de estado/acento acompanham os tokens novos.
        foreach (string hex in new[]
                 { "#1A4F8CFF", "#144F8CFF", "#2935C48D", "#26E8B33C" })
        {
            Assert.Contains(hex, tema);
            Assert.Contains(hex, gerenciador);
        }
    }

    [Fact]
    public void PeleMacAntiga_NaoViveMaisNosEspelhos()
    {
        // Ausência provada: os hexes da pele anterior (grafite
        // quente, acento e estados antigos) saem dos três
        // espelhos — comentário histórico que cite o valor velho
        // também reprova, para o espelho não carregar duas peles.
        string[] antigos =
        {
            "#101012", "#1B1B1E", "#2A2A2E", "#242428", "#35353A",
            "#27272B", "#2C2C30", "#5EA8FF", "\"#30D158\"", "#E3B341",
            "#F5F5F7", "#B8B8BC", "#98989F", "#4ADE80", "#6FCF97",
            "#2F8CFF", "#0A74E8",
        };
        foreach (string antigo in antigos)
        {
            Assert.DoesNotContain(antigo, Tema());
            Assert.DoesNotContain(antigo, Gerenciador());
            Assert.DoesNotContain(antigo, Tokens());
        }
    }

    [Fact]
    public void Contraste_TextoECorpoPassamAAnaEscada()
    {
        var paleta = Paleta();
        // Corpo e metadado sobre canvas, S1, cartão S2 e S3.
        foreach (string texto in new[] { "Fg", "Muted", "Faint" })
        foreach (string superficie in new[] { "Bg", "Panel", "Card", "Hover" })
            Assert.True(
                Contrast(paleta[texto].Dark, paleta[superficie].Dark) >= 4.5,
                $"{texto} sobre {superficie}");
        // Acento-texto, estados e perigo sobre o cartão.
        foreach (string texto in new[]
                 { "AccentText", "Success", "Warning", "DangerText" })
            Assert.True(Contrast(paleta[texto].Dark, paleta["Card"].Dark) >= 4.5,
                $"{texto} sobre Card");
        // Texto 2 também lê no flutuante S4; tinta sobre o acento idem.
        Assert.True(Contrast(paleta["Muted"].Dark, "#262F40") >= 4.5);
        Assert.True(Contrast(paleta["AccentInk"].Dark, paleta["Accent"].Dark) >= 4.5);
    }

    [Theory]
    [InlineData("RadiusControl", "6")]
    [InlineData("RadiusPanel", "10")]
    [InlineData("RadiusInput", "10")]
    [InlineData("RadiusCard", "14")]
    [InlineData("RadiusModal", "20")]
    [InlineData("RadiusShell", "20")]
    public void Raios_EscadaDaDirecaoA(string chave, string valor)
    {
        Assert.Contains($"<CornerRadius x:Key=\"{chave}\">{valor}</CornerRadius>", Tema());
        Assert.Contains($"public const double {chave} = {valor};", Tokens());
    }

    [Theory]
    [InlineData("FontMeta", "11")]
    [InlineData("FontCaption", "12")]
    [InlineData("FontSecondary", "13")]
    [InlineData("FontBody", "14")]
    [InlineData("FontLead", "16")]
    [InlineData("FontSection", "20")]
    [InlineData("FontPageTitle", "25")]
    [InlineData("FontSubHero", "32")]
    [InlineData("FontHero", "44")]
    [InlineData("FontHeroMax", "56")]
    [InlineData("SpaceCardPadding", "20")]
    [InlineData("SpaceXxxl", "40")]
    public void EscalaDeTipoEEspaco_TokensNosEspelhos(string chave, string valor)
    {
        Assert.Contains($"<sys:Double x:Key=\"{chave}\">{valor}</sys:Double>", Tema());
        Assert.Contains($"public const double {chave} = {valor};", Tokens());
    }

    [Fact]
    public void SombraDeFlutuante_TokenDaEspecificacao()
    {
        // 0 12px 32px rgba(0,0,0,0.45): só flutuantes ganham sombra
        // na Direção A; o token nasce aqui, o consumo migra depois.
        string tema = Tema();
        Assert.Contains("x:Key=\"FloatingShadow\"", tema);
        Assert.Contains("BlurRadius=\"32\"", tema);
        Assert.Contains("ShadowDepth=\"12\"", tema);
        Assert.Contains("Opacity=\"0.45\"", tema);
        string tokens = Tokens();
        Assert.Contains("public const double FloatingShadowBlur = 32;", tokens);
        Assert.Contains("public const double FloatingShadowDepth = 12;", tokens);
        Assert.Contains("public const double FloatingShadowOpacity = 0.45;", tokens);
        // Pisos que não regridem.
        Assert.Equal(14, DesignTokens.FontBody);
        Assert.Equal(12, DesignTokens.FontMinimum);
    }
}
