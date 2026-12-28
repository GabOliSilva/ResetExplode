using System.Windows;
using System.Windows.Media;

namespace ResetExplode;

/// <summary>
/// Troca entre modo escuro e claro substituindo os pincéis da paleta (Theme.xaml). O XAML os referencia com DynamicResource,
/// então a troca vale na hora, sem recarregar janelas. Overlay e aviso de dispositivo ficam sempre escuros (aparecem sobre jogos).
/// </summary>
public static class ThemeManager
{
    public static bool IsLight { get; private set; }

    /// <summary>Alto contraste do Windows ativo na última aplicação do tema.</summary>
    public static bool IsHighContrast { get; private set; }

    /// <summary>Cores do sistema usadas no alto contraste (hex), injetáveis para teste.</summary>
    internal sealed record SystemPalette(
        string Window, string WindowText, string Highlight, string HighlightText,
        string GrayText, string HotTrack);

    // Interna para teste: a paleta precisa ter chaves únicas, hex válidos e
    // contraste de leitura nos dois modos (ver ThemeManagerTests).
    internal static readonly (object Key, string Dark, string Light)[] Palette =
    {
        ("Bg", "#0A0C10", "#FFFFFF"),
        ("Panel", "#10131A", "#F2F2F2"),
        ("Card", "#161B24", "#FFFFFF"),
        ("Hover", "#1D2431", "#E4E4E4"),
        ("Line", "#12FFFFFF", "#CFCFCF"),
        ("LineStrong", "#24FFFFFF", "#8A8A8A"),
        ("Fg", "#F2F5F9", "#111111"),
        ("Muted", "#9AA7B8", "#3F3F3F"),
        ("Faint", "#7C8DA3", "#5C5C5C"),
        ("Ink", "#000000", "#FFFFFF"),
        ("ThumbBrush", "#33FFFFFF", "#CFCFCF"),
        ("ThumbHover", "#59FFFFFF", "#A5A5A5"),
        ("ThumbDrag", "#4F8CFF", "#7A7A7A"),
        ("Accent", "#4F8CFF", "#005FCC"),
        ("AccentText", "#82B4FF", "#005FCC"),
        // Anéis da Visão geral e do disco (Minha máquina): cor de
        // dado, não de texto — claro acompanha o parente de cada um
        // (Accent, roxo de sistema e SwitchOn).
        ("RingRam", "#4F8CFF", "#005FCC"),
        ("RingVram", "#BF5AF2", "#8944AB"),
        ("RingDisk", "#35C48D", "#1E8E3E"),
        // Visão geral, refação Mac (fatia PageDash): o tom do
        // cartão-herói (claro segue o parente CardWarm), as cores
        // de dado do gráfico (claro acompanha Accent e Success,
        // como os anéis) e os textos das pílulas (o verde de texto
        // acompanha o Success; o neutro, o Muted).
        ("CardHero", "#1D2431", "#F7F7F7"),
        ("ChartCpu", "#4F8CFF", "#005FCC"),
        ("ChartGpu", "#35C48D", "#067647"),
        ("SuccessText", "#35C48D", "#067647"),
        // Perigo (MF-CONTRASTE-PERIGO-CARTAO, E2-06): o #FF453A original
        // passava sobre o fundo (5,58:1) mas reprovava sobre o cartao
        // (4,20:1) e a pilula de erro (~3,57:1). O tom #FF7166 passa nos
        // tres (7,06 / 5,31 / ~4,57:1) com a pilula um pouco mais
        // discreta (#1AFF7166 no PillErrorSoft, espelhado no Apply).
        ("DangerText", "#FF7166", "#C81E1E"),
        ("PillNeutralText", "#C9D4E2", "#3F3F3F"),
        // Texto SOBRE o primário do herói e sobre o chip
        // selecionado: branco nos modos normais; no alto
        // contraste vira o HighlightText do sistema, par do
        // Highlight que esses dois fundos ganham no Apply
        // (correção do ALTO 1 da revisão da PR #1233: branco
        // literal sobre fundo Window era branco sobre branco).
        ("DashOnPrimary", "#FFFFFF", "#FFFFFF"),
        ("AccentInk", "#0A1526", "#FFFFFF"),
        ("Success", "#35C48D", "#067647"),
        ("Warning", "#E8B33C", "#8A5A00"),
        // Overlay/aviso sobre o jogo: escuros nos dois modos normais;
        // no alto contraste seguem o sistema (ver Resolve).
        ("OverlayBg", "#E60A0C10", "#E60A0C10"),
        ("OverlayFg", "#F2F5F9", "#F2F5F9"),
        ("OverlayMuted", "#9AA7B8", "#9AA7B8"),
        ("OverlayLine", "#33FFFFFF", "#33FFFFFF"),
        ("OverlayFaint", "#7C8DA3", "#7C8DA3"),
        ("GlassTop", "#1D2431", "#FFFFFF"),
        ("GlassBottom", "#10131A", "#F4F7FC"),
        // Vidro v2 (Linear x Raycast): translúcido nos dois modos normais
        // (escuro sobre fundo escuro; branco sobre fundo claro); no alto
        // contraste vira superfície opaca do sistema (ver Resolve).
        ("GlassSurface1", "#08FFFFFF", "#A6FFFFFF"),
        ("GlassSurface2", "#0EFFFFFF", "#B8F4F7FC"),
        ("GlassFloating", "#12FFFFFF", "#D9FFFFFF"),
        // Busca do topo (D3c, ficha 1 §1): branco a 13% no escuro;
        // no claro, preto translúcido sobre o painel claro.
        ("SearchFieldBg", "#21FFFFFF", "#1A000000"),
        ("SecondaryGlass", "#21FFFFFF", "#1A000000"),
        ("GlassLine", "#12FFFFFF", "#33000000"),
        // Pele Mac (acabamento oficial, 2026-12-19 19:03): cartão
        // agrupado no grafite quente, vidro da lateral sobre a aurora,
        // filete de luz, interruptor verde/cinza e o aviso do rodapé
        // em atenção translúcida. Vidro, filete e aviso são
        // translúcidos de propósito (ver ThemeManagerTests).
        ("CardWarm", "#161B24", "#F2F2F2"),
        // Painel de conteúdo da casca (D6): #10131A do mockup
        // no escuro; no claro segue o parente Panel (#F2F2F2).
        ("PanelWarm", "#10131A", "#F2F2F2"),
        ("GlassWarm", "#80161B24", "#D9FFFFFF"),
        ("GlassEdge", "#1AFFFFFF", "#26000000"),
        ("GlassSpecular", "#33FFFFFF", "#26000000"),
        ("PanelSpecular", "#0FFFFFFF", "#26000000"),
        // Filete de luz do cartão (Frente 0; correção B1 da PR
        // #1259, que mergeou sem este espelho): a paleta carrega o
        // PICO do gradiente CardSpecular, como os especulares
        // irmãos acima — escuro preserva o valor visual vigente
        // (#0DFFFFFF, o pico do gradiente do Theme.xaml) e claro
        // segue os irmãos (#26000000). O gradiente em si é
        // reconstruído no Apply a partir do pico resolvido, porque
        // o laço da paleta injeta pincéis sólidos.
        ("CardSpecular", "#0DFFFFFF", "#26000000"),
        // Superfície do cartão elevado (camada de sofisticação do
        // rodízio de 2026-12-23): os dois stops do degradê
        // CardSurfaceBrush como sólidos da paleta — escuro em
        // torno do CardWarm (#1D2431 no topo, #161B24 na base),
        // claro do branco ao degrau do CardWarm claro. O degradê
        // em si é reconstruído no Apply, como o CardSpecular.
        ("CardSurfaceTop", "#1D2431", "#FFFFFF"),
        ("CardSurfaceBottom", "#161B24", "#EBECEE"),
        // Borda luminosa do cartão elevado: a paleta carrega o
        // PICO do degradê CardEdgeBrush (translúcido de propósito,
        // como os especulares irmãos): branco a 20% no escuro e o
        // preto translúcido dos irmãos no claro; o Apply reconstrói
        // o degradê do pico ao GlassLine resolvido.
        ("CardEdge", "#1AFFFFFF", "#26000000"),
        ("SwitchOn", "#35C48D", "#1E8E3E"),
        ("SwitchOff", "#3A465C", "#D1D1D6"),
        ("WarnEdge", "#8CE8B33C", "#8C8A5A00"),
        ("WarnSoft", "#0FE8B33C", "#0F8A5A00"),
        // Paleta Ctrl+K na pele Mac: selecionado em acento suave e o
        // véu sobre o conteúdo — translúcidos de propósito, como o
        // vidro (ver ThemeManagerTests).
        ("AccentSoft", "#294F8CFF", "#29005FCC"),
        ("Veil", "#6B0A0C10", "#6B0A0C10"),
        (SystemColors.ControlBrushKey, "#0A0C10", "#FFFFFF"),
        (SystemColors.HighlightBrushKey, "#1D2431", "#E4E4E4"),
        (SystemColors.InactiveSelectionHighlightBrushKey, "#1D2431", "#E4E4E4"),
        // Texto sobre a seleção do sistema acompanha o fundo acima: sem
        // isto, item selecionado sumia no modo claro (texto claro sobre
        // fundo claro).
        (SystemColors.HighlightTextBrushKey, "#F2F5F9", "#111111"),
        (SystemColors.InactiveSelectionHighlightTextBrushKey, "#F2F5F9", "#111111"),
    };

    /// <summary>
    /// Resolve a paleta final: sem alto contraste, escuro/claro da tabela;
    /// com alto contraste, as cores do sistema do usuário mandam (superfície
    /// = Window, texto = WindowText, hierarquia por peso/tamanho, sem
    /// brilho). Pura para teste com paletas fictícias.
    /// </summary>
    internal static (object Key, string Hex)[] Resolve(
        bool light, bool highContrast, SystemPalette system)
    {
        if (!highContrast)
            return Palette.Select(p => (p.Key, light ? p.Light : p.Dark)).ToArray();

        string surface = system.Window, text = system.WindowText;
        return new (object, string)[]
        {
            ("Bg", surface), ("Panel", surface), ("Card", surface),
            ("Hover", surface), ("Line", system.GrayText), ("LineStrong", text),
            ("Fg", text), ("Muted", text), ("Faint", text), ("Ink", surface),
            ("ThumbBrush", text), ("ThumbHover", text), ("ThumbDrag", text),
            ("Accent", text), ("AccentText", text), ("AccentInk", surface),
            ("Success", text), ("Warning", text),
            ("RingRam", text), ("RingVram", text), ("RingDisk", text),
            ("CardHero", surface), ("ChartCpu", text), ("ChartGpu", text),
            ("SuccessText", text), ("DangerText", text), ("PillNeutralText", text),
            ("DashOnPrimary", system.HighlightText),
            ("GlassTop", surface), ("GlassBottom", surface),
            ("GlassSurface1", surface), ("GlassSurface2", surface),
            ("GlassFloating", surface), ("GlassLine", system.GrayText),
            ("SearchFieldBg", surface), ("SecondaryGlass", surface),
            ("CardWarm", surface), ("PanelWarm", surface), ("GlassWarm", surface),
            ("GlassEdge", system.GrayText),
            ("GlassSpecular", system.GrayText), ("PanelSpecular", system.GrayText),
            ("CardSpecular", system.GrayText),
            ("CardSurfaceTop", surface), ("CardSurfaceBottom", surface),
            ("CardEdge", system.GrayText),
            ("SwitchOn", text), ("SwitchOff", system.GrayText),
            ("WarnEdge", text), ("WarnSoft", surface),
            // No alto contraste a seleção da paleta é o realce do
            // sistema (papel dele) e o véu some: quem separa a paleta
            // do conteúdo é a borda do sistema, sem escurecer nada.
            ("AccentSoft", system.Highlight), ("Veil", "#00000000"),
            ("OverlayBg", surface), ("OverlayFg", text),
            ("OverlayMuted", text), ("OverlayLine", text),
            ("OverlayFaint", text),
            (SystemColors.ControlBrushKey, surface),
            (SystemColors.HighlightBrushKey, system.Highlight),
            (SystemColors.InactiveSelectionHighlightBrushKey, system.Highlight),
            (SystemColors.HighlightTextBrushKey, system.HighlightText),
            (SystemColors.InactiveSelectionHighlightTextBrushKey, system.HighlightText),
        };
    }

    public static void Apply(bool light)
    {
        IsLight = light;
        IsHighContrast = SystemParameters.HighContrast;
        var system = new SystemPalette(
            Hex(SystemColors.WindowColor), Hex(SystemColors.WindowTextColor),
            Hex(SystemColors.HighlightColor), Hex(SystemColors.HighlightTextColor),
            Hex(SystemColors.GrayTextColor), Hex(SystemColors.HotTrackColor));
        var res = Application.Current.Resources;
        var resolved = Resolve(light, IsHighContrast, system);
        foreach (var (key, hex) in resolved)
        {
            var color = (Color)ColorConverter.ConvertFromString(hex);
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            res[key] = brush; // o XAML usa DynamicResource: trocar o pincel atualiza todos os controles na hora
            if (key is "GlassTop" or "GlassBottom")
                res[key + "Color"] = color;
        }
        // Filete de luz do cartão (correção B1 da PR #1259): a
        // paleta carrega só o PICO do gradiente CardSpecular (como
        // os especulares irmãos), e o laço acima deixou um pincel
        // sólido na chave — o gradiente é reconstruído aqui, pelo
        // mecanismo especial dos degradês (precedente do
        // NavActiveBrush/DashHeroPrimaryBrush abaixo), a partir do
        // pico resolvido para o tema vigente: pontas transparentes
        // da mesma cor-base, pico no centro (0,5), congelado como
        // o recurso original do XAML. No escuro o resultado é
        // idêntico ao desenho vigente (#00FFFFFF → #0DFFFFFF →
        // #00FFFFFF); no claro, o pico é o preto translúcido dos
        // irmãos (#26000000, pontas #00000000); no alto contraste,
        // o GrayText do sistema, com as pontas transparentes dele.
        var picoCard = (Color)ColorConverter.ConvertFromString(
            resolved.Single(p => p.Key as string == "CardSpecular").Hex);
        var pontaCard = Color.FromArgb(0, picoCard.R, picoCard.G, picoCard.B);
        var gradienteCard = new LinearGradientBrush
        {
            StartPoint = new Point(0, 0),
            EndPoint = new Point(1, 0),
        };
        gradienteCard.GradientStops.Add(new GradientStop(pontaCard, 0));
        gradienteCard.GradientStops.Add(new GradientStop(picoCard, 0.5));
        gradienteCard.GradientStops.Add(new GradientStop(pontaCard, 1));
        gradienteCard.Freeze();
        res["CardSpecular"] = gradienteCard;
        // Superfície e borda do cartão elevado (camada de
        // sofisticação): mesmo mecanismo especial dos degradês —
        // a paleta carrega os sólidos e os degradês são
        // reconstruídos aqui dos valores resolvidos. No alto
        // contraste, topo e base da superfície são a superfície
        // do sistema (o degradê some, plano) e o pico da borda e
        // o GlassLine são o GrayText (a borda vira a linha do
        // sistema, sem luz inventada).
        var supTopo = (Color)ColorConverter.ConvertFromString(
            resolved.Single(p => p.Key as string == "CardSurfaceTop").Hex);
        var supBase = (Color)ColorConverter.ConvertFromString(
            resolved.Single(p => p.Key as string == "CardSurfaceBottom").Hex);
        var gradienteSuperficie = new LinearGradientBrush
        {
            StartPoint = new Point(0, 0),
            EndPoint = new Point(0, 1),
        };
        gradienteSuperficie.GradientStops.Add(new GradientStop(supTopo, 0));
        gradienteSuperficie.GradientStops.Add(new GradientStop(supBase, 1));
        gradienteSuperficie.Freeze();
        res["CardSurfaceBrush"] = gradienteSuperficie;
        var bordaPico = (Color)ColorConverter.ConvertFromString(
            resolved.Single(p => p.Key as string == "CardEdge").Hex);
        var bordaBase = (Color)ColorConverter.ConvertFromString(
            resolved.Single(p => p.Key as string == "GlassLine").Hex);
        var gradienteBorda = new LinearGradientBrush
        {
            StartPoint = new Point(0, 0),
            EndPoint = new Point(0, 1),
        };
        gradienteBorda.GradientStops.Add(new GradientStop(bordaPico, 0));
        gradienteBorda.GradientStops.Add(new GradientStop(bordaBase, 0.35));
        gradienteBorda.GradientStops.Add(new GradientStop(bordaBase, 1));
        gradienteBorda.Freeze();
        res["CardEdgeBrush"] = gradienteBorda;
        // Vidro da janela do overlay (Frente J): o degradê OverlayGlass
        // não é chave da Palette (que só carrega pincéis sólidos), então
        // é espelhado aqui pelo mecanismo especial dos degradês: nos
        // modos normais, os mesmos stops do Theme.xaml (grafite
        // 58% → 46%); no alto contraste, a superfície do sistema —
        // o vidro some e quem separa a janela do jogo é a borda.
        res["OverlayGlass"] = IsHighContrast
            ? (Brush)new SolidColorBrush((Color)ColorConverter.ConvertFromString(system.Window))
            : new LinearGradientBrush(
                (Color)ColorConverter.ConvertFromString("#94262F40"),
                (Color)ColorConverter.ConvertFromString("#75262F40"),
                new Point(0, 0), new Point(0.7, 1));
        res["GlowColor"] = IsHighContrast
            ? Colors.Transparent
            : (Color)ColorConverter.ConvertFromString(light ? "#1A005FCC" : "#1A4F8CFF");
        // Brilho suave e aurora da lateral (T9): recursos Color do
        // Theme.xaml, espelhados aqui pelo mesmo mecanismo especial
        // do GlowColor (a Palette injeta pincéis; GradientStop
        // consome Color). No alto contraste, brilho decorativo some
        // (Transparente, como o GlowColor). O GlowColorSoft e as
        // três cores da aurora valem o mesmo nos dois modos normais:
        // nasceram literais no XAML, iguais com ou sem modo claro —
        // o espelho preserva esse comportamento, agora nomeado.
        // O ramo claro do GlowColor NÃO muda: o alfa dele já é
        // 0x1A, o alvo do degrau — quem sobe é o ramo escuro.
        res["GlowColorSoft"] = IsHighContrast
            ? Colors.Transparent
            : (Color)ColorConverter.ConvertFromString("#144F8CFF");
        res["AuroraAzul"] = IsHighContrast
            ? Colors.Transparent
            : (Color)ColorConverter.ConvertFromString("#8C0A84FF");
        res["AuroraRoxo"] = IsHighContrast
            ? Colors.Transparent
            : (Color)ColorConverter.ConvertFromString("#4DBF5AF2");
        res["AuroraVerde"] = IsHighContrast
            ? Colors.Transparent
            : (Color)ColorConverter.ConvertFromString("#3830D158");
        res["AuroraCiano"] = IsHighContrast
            ? Colors.Transparent
            : (Color)ColorConverter.ConvertFromString("#3364D2FF");
        // Recursos da Visão geral (fatia PageDash) que a Palette
        // não carrega — fundos tingidos translúcidos das pílulas,
        // a trilha do segmentado e os dois degradês — espelhados
        // pelo mesmo mecanismo especial: no alto contraste, os
        // fundos SEM texto (pílulas e trilha) viram a superfície
        // do sistema (decoração não compete com o sistema); os
        // dois fundos COM texto branco (primário do herói e chip
        // selecionado) viram o realce do sistema (Highlight),
        // cujo texto é o DashOnPrimary da Palette (HighlightText
        // no alto contraste) — fundo e texto seguem o par do
        // sistema, nunca branco sobre branco. Nos modos normais
        // valem o mesmo no claro e no escuro, como nasceram no
        // desenho aprovado.
        res["PillOkSoft"] = IsHighContrast
            ? new SolidColorBrush((Color)ColorConverter.ConvertFromString(system.Window))
            : new SolidColorBrush((Color)ColorConverter.ConvertFromString("#2935C48D"));
        res["PillNeutralSoft"] = IsHighContrast
            ? new SolidColorBrush((Color)ColorConverter.ConvertFromString(system.Window))
            : new SolidColorBrush((Color)ColorConverter.ConvertFromString("#1AFFFFFF"));
        res["PillWarnSoft"] = IsHighContrast
            ? new SolidColorBrush((Color)ColorConverter.ConvertFromString(system.Window))
            : new SolidColorBrush((Color)ColorConverter.ConvertFromString("#26E8B33C"));
        res["PillErrorSoft"] = IsHighContrast
            ? new SolidColorBrush((Color)ColorConverter.ConvertFromString(system.Window))
            : new SolidColorBrush((Color)ColorConverter.ConvertFromString("#1AFF7166"));
        res["SegTrackBrush"] = IsHighContrast
            ? new SolidColorBrush((Color)ColorConverter.ConvertFromString(system.Window))
            : new SolidColorBrush((Color)ColorConverter.ConvertFromString("#3D767680"));
        res["NavActiveBrush"] = IsHighContrast
            ? (Brush)new SolidColorBrush((Color)ColorConverter.ConvertFromString(system.Highlight))
            : new LinearGradientBrush(
                (Color)ColorConverter.ConvertFromString("#3D7BF0"),
                (Color)ColorConverter.ConvertFromString("#1F5FD6"),
                new Point(0, 0), new Point(0, 1));
        res["DashHeroPrimaryBrush"] = IsHighContrast
            ? (Brush)new SolidColorBrush((Color)ColorConverter.ConvertFromString(system.Highlight))
            : new LinearGradientBrush(
                (Color)ColorConverter.ConvertFromString("#3D7BF0"),
                (Color)ColorConverter.ConvertFromString("#1F5FD6"),
                new Point(0, 0), new Point(0, 1));
        res["SegSelectedBrush"] = IsHighContrast
            ? (Brush)new SolidColorBrush((Color)ColorConverter.ConvertFromString(system.Highlight))
            : new LinearGradientBrush(
                (Color)ColorConverter.ConvertFromString("#2E3A4F"),
                (Color)ColorConverter.ConvertFromString("#262F40"),
                new Point(0, 0), new Point(0, 1));
    }

    private static string Hex(Color color) =>
        $"#{color.R:X2}{color.G:X2}{color.B:X2}";
}

