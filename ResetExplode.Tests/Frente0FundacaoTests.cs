using System.Globalization;
using System.Xml.Linq;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Guarda da FRENTE 0 da Onda Excelência Visual (fila D4 consolidada
/// §4, 2026-12-21): a fundação do Theme.xaml — tipografia, pílula de
/// estado única, botões, segmentado em trilho, barras, interruptor,
/// campos e cartão. Quase toda falha transversal das 15 fichas nasce
/// nestes tokens globais; esta guarda amarra cada item da frente ao
/// valor da spec, estilo por estilo (nunca por varredura genérica —
/// lição F1 do veto da PR #1257: exceção é exata e nomeada).
///
/// Fatos que já passavam na base nascem nomeados como anti-regressão
/// ou já-conforme (geometria da pílula, SettingsSwitch, layout 1280
/// da casca D3c); os demais nascem VERMELHOS na base afac8b5/e3671b7
/// e só verdeiam com a mudança correspondente no Theme.xaml.
///
/// Divergências nomeadas da frente (não escondidas em guarda):
/// - Peso 550 do primário: o WPF nomeia SemiBold=600/Bold=700; o 550
///   entra como valor OpenType numérico no setter, e esta guarda o
///   amarra como texto exato "550" — gravar 600 afirmando 550 seria
///   o padrão F5 do veto da #1257.
/// - Fontes de 13,5 (primário e campos) e de 12,5 (SegItem) são
///   exceções EXATAS da gramática da referência, registradas também
///   na tabela de pisos do DesignV2GuardTests e no
///   TypographyScaleTests — o piso genérico de leitura (14) e o
///   mínimo (12) não mudam.
/// - O filete inset do cartão (branco .05) não cabe num Style de
///   Border (Border não tem Template): a fundação entrega o elemento
///   estrutural CardFrame com o filete desenhado (§4b da pesquisa de
///   vidro premium: filete é elemento sobreposto, não borda), e a
///   adoção pelos cartões das páginas é das frentes S — como o
///   trilho SegTrack/SegItem, que as páginas adotam nas frentes S.
/// NÃO verificado aqui: o efeito visual real — segue "aguardando
/// captura" no rodízio de Gabriel com o pacote fechado da onda.
/// </summary>
public sealed class Frente0FundacaoTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static readonly XNamespace Xaml =
        "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace X =
        "http://schemas.microsoft.com/winfx/2006/xaml";
    private static readonly XNamespace Po =
        "http://schemas.microsoft.com/winfx/2006/xaml/presentation/options";

    private static string Tema() =>
        File.ReadAllText(Path.Combine(Raiz, "Theme.xaml"));

    private static XDocument TemaXml() =>
        XDocument.Load(Path.Combine(Raiz, "Theme.xaml"));

    /// <summary>Bloco textual de um estilo com chave: da abertura da
    /// tag ao primeiro &lt;/Style&gt;.</summary>
    private static string Bloco(string tema, string chave)
    {
        int ini = tema.IndexOf($"x:Key=\"{chave}\"", StringComparison.Ordinal);
        Assert.True(ini >= 0, $"estilo {chave} não encontrado no Theme.xaml");
        int fim = tema.IndexOf("</Style>", ini, StringComparison.Ordinal);
        Assert.True(fim > ini, $"fim do estilo {chave} não encontrado");
        return tema[ini..(fim + "</Style>".Length)];
    }

    private static string Setter(XElement estilo, string propriedade) =>
        estilo.Elements(Xaml + "Setter")
            .Single(e => e.Attribute("Property")?.Value == propriedade)
            .Attribute("Value")!.Value;

    private static XElement EstiloXml(XDocument doc, string chave) =>
        doc.Descendants(Xaml + "Style")
            .Single(e => e.Attribute(X + "Key")?.Value == chave);

    // ---------- Item 1: tipografia ----------

    private static bool H1Confere(string bloco)
    {
        if (!bloco.Contains("<Setter Property=\"FontFamily\" Value=\"{StaticResource Text}\"/>"))
            return false;
        var m = System.Text.RegularExpressions.Regex.Match(
            bloco, "Property=\"FontSize\" Value=\"([0-9.]+)\"");
        if (!m.Success) return false;
        double tamanho = double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
        if (tamanho < 28 || tamanho > 30) return false;
        return bloco.Contains("<Setter Property=\"FontWeight\" Value=\"Bold\"/>");
    }

    [Fact]
    public void H1_FamiliaDoCorpo_TamanhoNaFaixa28a30_Peso700()
    {
        // Spec §4.1: H1 fora da Sora/Display — mesma família do corpo
        // (Text/Inter), 28–30, peso 700 (Bold). A base traz Display,
        // 26, SemiBold: nasce vermelho nos três termos.
        Assert.True(H1Confere(Bloco(Tema(), "H1")),
            "H1 precisa de FontFamily=Text, FontSize em [28,30] e FontWeight=Bold");
    }

    [Fact]
    public void H1_GuardaReprovaPlantadoDaBase()
    {
        // Plantado: o bloco ANTIGO (Display/26/SemiBold) tem que
        // reprovar na mesma função que aprova o arquivo real.
        const string plantado =
            "<Setter Property=\"FontFamily\" Value=\"{StaticResource Display}\"/>" +
            "<Setter Property=\"FontSize\" Value=\"26\"/>" +
            "<Setter Property=\"FontWeight\" Value=\"SemiBold\"/>";
        Assert.False(H1Confere(plantado));
        Assert.True(H1Confere(Bloco(Tema(), "H1")));
    }

    [Fact]
    public void H2_TituloDeCartao_15_SemiBold()
    {
        // Spec §4.1: H2/título de cartão 15/600. O peso já passava
        // (SemiBold); o tamanho nasce vermelho (18 na base). A
        // família do H2 segue Display — a spec só fixa a família do
        // H1 (divergência D-A declarada no corpo da PR).
        var h2 = EstiloXml(TemaXml(), "H2");
        Assert.Equal("15", Setter(h2, "FontSize"));
        Assert.Equal("SemiBold", Setter(h2, "FontWeight"));
    }

    // ---------- Item 2: pílula de estado única ----------

    [Fact]
    public void PilulaUnica_VariantesDeEstado_TingidasPelosTokens()
    {
        string tema = Tema();
        // Token de erro: fundo suave da pilula de erro.
        // MF-CONTRASTE-PERIGO-CARTAO (E2-06): o fundo suave da pilula de
        // erro foi recalibrado junto do DangerText (#FF7166) para o texto
        // de perigo passar no AA sobre a pilula composta (~4,57:1).
        Assert.Contains("x:Key=\"PillErrorSoft\" Color=\"#1AFF7166\"", tema);
        Assert.Contains("x:Key=\"DangerText\" Color=\"#FF7166\"", tema);
        // Espelho no ThemeManager (mecanismo especial das pílulas):
        // sem ele, claro/alto contraste divergem do XAML.
        string gerente = File.ReadAllText(Path.Combine(Raiz, "ThemeManager.cs"));
        Assert.Contains("PillErrorSoft", gerente);
        Assert.Contains("DangerText", gerente);

        (string Variante, string Fundo, string Texto)[] esperadas =
        {
            ("StatePillOk", "PillOkSoft", "SuccessText"),
            ("StatePillWarn", "PillWarnSoft", "Warning"),
            ("StatePillError", "PillErrorSoft", "DangerText"),
            ("StatePillNeutral", "PillNeutralSoft", "PillNeutralText"),
        };
        foreach (var (variante, fundo, texto) in esperadas)
        {
            string bloco = Bloco(tema, variante);
            Assert.Contains($"BasedOn=\"{{StaticResource StatePill}}\"", bloco);
            Assert.Contains(
                $"<Setter Property=\"Background\" Value=\"{{DynamicResource {fundo}}}\"/>", bloco);
            Assert.Contains(
                $"<Setter Property=\"TextElement.Foreground\" Value=\"{{DynamicResource {texto}}}\"/>", bloco);
        }
        // Pontos por estado: a cor de estado, nunca um cinza solto.
        (string Ponto, string Cor)[] pontos =
        {
            ("StatePillDotOk", "Success"),
            ("StatePillDotWarn", "Warning"),
            ("StatePillDotError", "DangerText"),
            ("StatePillDotNeutral", "Muted"),
        };
        foreach (var (ponto, cor) in pontos)
        {
            string bloco = Bloco(tema, ponto);
            Assert.Contains($"BasedOn=\"{{StaticResource StatePillDot}}\"", bloco);
            Assert.Contains(
                $"<Setter Property=\"Background\" Value=\"{{DynamicResource {cor}}}\"/>", bloco);
        }
    }

    [Fact]
    public void PilulaUnica_Geometria_RaioDaPilula_Ponto6_Texto12SemiBold()
    {
        // ANTI-REGRESSÃO (já passava na base): a geometria da pílula
        // da D3b não pode regredir enquanto as variantes nascem.
        // Rodízio defeito 6b (2026-12-23): a base StatePill trocou o
        // RadiusPill (999, a "lente" do defeito 1) pelo RadiusStatePill
        // (11, metade da altura real da pílula); o RadiusPill segue
        // existindo para os círculos de verdade.
        var doc = TemaXml();
        Assert.Equal("{StaticResource RadiusStatePill}", Setter(EstiloXml(doc, "StatePill"), "CornerRadius"));
        Assert.Equal("11", doc.Descendants(Xaml + "CornerRadius")
            .Single(e => e.Attribute(X + "Key")?.Value == "RadiusStatePill").Value);
        Assert.Equal("999", doc.Descendants(Xaml + "CornerRadius")
            .Single(e => e.Attribute(X + "Key")?.Value == "RadiusPill").Value);
        var ponto = EstiloXml(doc, "StatePillDot");
        Assert.Equal("6", Setter(ponto, "Width"));
        Assert.Equal("6", Setter(ponto, "Height"));
        var texto = EstiloXml(doc, "StatePillText");
        Assert.Equal("12", Setter(texto, "FontSize"));
        Assert.Equal("SemiBold", Setter(texto, "FontWeight"));
    }

    [Fact]
    public void CardTemplate_Alerta_UsaPillWarnSoft_NaoWarningSolido()
    {
        // O único consumidor interno da pílula montava o alerta com o
        // Warning SÓLIDO e texto Ink — fora da gramática tingida.
        string tema = Tema();
        int ini = tema.IndexOf("x:Key=\"CardTemplate\"", StringComparison.Ordinal);
        Assert.True(ini >= 0, "CardTemplate não encontrado");
        int fim = tema.IndexOf("</DataTemplate>", ini, StringComparison.Ordinal);
        string bloco = tema[ini..fim];
        Assert.Contains(
            "<Setter Property=\"Background\" Value=\"{DynamicResource PillWarnSoft}\"/>", bloco);
        Assert.Contains(
            "<Setter Property=\"TextElement.Foreground\" Value=\"{DynamicResource Warning}\"/>", bloco);
        Assert.Contains(
            "<Setter Property=\"Background\" Value=\"{DynamicResource Warning}\"/>", bloco); // ponto
        // Ink era a cor do par sólido antigo (fundo Warning sólido +
        // texto/ponto Ink): some do template inteiro.
        Assert.DoesNotContain("Value=\"{DynamicResource Ink}\"", bloco);
    }

    // ---------- Item 3: botão primário ----------

    [Fact]
    public void Primario_Tipografia_13e5_Peso550_Padding16x8()
    {
        // 13,5px e peso OpenType 550 (exceção exata nomeada — ver o
        // cabeçalho); Padding 16,8 é o "8/16" da spec na notação WPF
        // (horizontal, vertical) e já passava.
        var primario = EstiloXml(TemaXml(), "PrimaryButton");
        Assert.Equal("13.5", Setter(primario, "FontSize"));
        Assert.Equal("550", Setter(primario, "FontWeight"));
        Assert.Equal("16,8", Setter(primario, "Padding"));
    }

    [Fact]
    public void Primario_FileteInset_Branco35_NosDoisTemplates()
    {
        // Filete inset branco .35 (#59FFFFFF, alfa 0x59) de 1px no
        // topo nos DOIS templates de primário — um primário sem
        // filete e outro com = dois primários.
        // Forma corrigida pela MF-RODIZIO-LINHA-BOTAO (rodízio de
        // 2026-12-22): o filete era uma borda superior DENTRO da
        // grade do conteúdo e cruzava o botão na altura do topo do
        // texto; agora é o Border nomeado "filete", irmão da borda
        // "b", com Background #59FFFFFF e Height 1 no topo do botão
        // (a posição é amarrada por ButtonSpecularGuardTests).
        string tema = Tema();
        foreach (string chave in new[] { "PrimaryButton", "DashHeroPrimary" })
        {
            string bloco = Bloco(tema, chave);
            Assert.Contains("x:Name=\"filete\"", bloco);
            Assert.Contains("Background=\"#59FFFFFF\"", bloco);
            Assert.Contains("Height=\"1\"", bloco);
        }
    }

    [Fact]
    public void Primario_SombraAzul35_SilhuetaIrmaComEfeitoCongelado()
    {
        // Receita §4c da pesquisa de vidro premium + padrão D3a da
        // casa (NitidezGuardTests): a sombra vive num Border IRMÃO
        // sem conteúdo, com DropShadowEffect azul a .35 — nunca um
        // Effect sobre o contêiner do texto (mataria o ClearType).
        // Efeito dentro de template é compartilhado entre instâncias:
        // nasce congelado (Freeze), a regra do §5.1 da pesquisa.
        var doc = TemaXml();
        foreach (string chave in new[] { "PrimaryButton", "DashHeroPrimary" })
        {
            var estilo = EstiloXml(doc, chave);
            var comEfeito = estilo.Descendants(Xaml + "Border")
                .Where(b => b.Descendants(Xaml + "DropShadowEffect").Any())
                .ToList();
            Assert.True(comEfeito.Count == 1,
                $"{chave}: esperado exatamente um Border de sombra, achei {comEfeito.Count}");
            var sombra = comEfeito[0];
            Assert.False(sombra.Descendants(Xaml + "ContentPresenter").Any(),
                $"{chave}: a silhueta da sombra não pode carregar o texto");
            Assert.Equal("False", sombra.Attribute("IsHitTestVisible")?.Value);
            var efeito = sombra.Descendants(Xaml + "DropShadowEffect").Single();
            Assert.Equal("#1F5FD6", efeito.Attribute("Color")?.Value); // sombra do acento Direção A
            Assert.Equal("0.35", efeito.Attribute("Opacity")?.Value);
            Assert.Equal("True", efeito.Attribute(Po + "Freeze")?.Value);
        }
    }

    // ---------- Item 4: botão secundário ----------

    [Fact]
    public void Secundario_RepousoEmVidro13_OutlineButton()
    {
        string tema = Tema();
        string bloco = Bloco(tema, "OutlineButton");
        Assert.Contains(
            "<Setter Property=\"Background\" Value=\"{DynamicResource SecondaryGlass}\"/>", bloco);
        Assert.DoesNotContain(
            "<Setter Property=\"Background\" Value=\"Transparent\"/>", bloco);
        // Hierarquia preservada: hover e pressionado sobem um degrau
        // junto com o repouso (senão ficariam MAIS fracos que ele) —
        // GlassEdge #29FFFFFF (16%) e ThumbBrush #33FFFFFF (20%).
        Assert.Contains("Value=\"{DynamicResource GlassEdge}\"", bloco);
        Assert.Contains("Value=\"{DynamicResource ThumbBrush}\"", bloco);
        // O token é branco a .13 no escuro, espelhado nos três
        // lugares da casa (XAML, DesignTokens, ThemeManager.Palette).
        Assert.Contains("x:Key=\"SecondaryGlass\" Color=\"#21FFFFFF\"", tema);
        Assert.Equal(0x21, DesignTokens.AlphaOf(DesignTokens.SecondaryGlass));
        var entrada = ThemeManager.Palette.Single(p => p.Key as string == "SecondaryGlass");
        Assert.Equal("#21FFFFFF", entrada.Dark);
    }

    // ---------- Item 5: segmentado em trilho único ----------

    [Fact]
    public void Segmentado_TrilhoUnico_Padding3_Gap2()
    {
        string tema = Tema();
        string trilho = Bloco(tema, "SegTrack");
        Assert.Contains("<Setter Property=\"Padding\" Value=\"3\"/>", trilho);
        Assert.Contains(
            "<Setter Property=\"Background\" Value=\"{DynamicResource SegTrackBrush}\"/>", trilho);
        Assert.Contains("{StaticResource RadiusSegTrack}", trilho); // Rodízio 2026-12-23 (defeito 1): raio do trilho é metade da altura, não a pílula total

        string item = Bloco(tema, "SegItem");
        Assert.Contains("<Setter Property=\"Margin\" Value=\"0,0,2,0\"/>", item);
        // O item NÃO pinta o fundo do trilho (era o chip solto);
        // quem pinta é o trilho, uma vez só.
        Assert.DoesNotContain("SegTrackBrush", item);
        Assert.Contains("{StaticResource SegSelectedBrush}", item);
        Assert.Contains("<Setter Property=\"FontSize\" Value=\"12.5\"/>", item);

        // NÃO-REGRESSÃO: o Chip de filtro segue como está (fundo por
        // chip, margem 0,0,6,6) — trilho é gramática nova aditiva,
        // não repurpose do filtro.
        string chip = Bloco(tema, "Chip");
        Assert.Contains("<Setter Property=\"Margin\" Value=\"0,0,6,6\"/>", chip);
        Assert.Contains("{DynamicResource SegTrackBrush}", chip);
    }

    // ---------- Item 6: barras ----------

    [Fact]
    public void BarraDaCasa_6px_Raio999_PreenchimentoAccent()
    {
        string bloco = Bloco(Tema(), "ThinProgress");
        Assert.Contains("<Setter Property=\"Height\" Value=\"6\"/>", bloco);
        Assert.Contains(
            "<Setter Property=\"Foreground\" Value=\"{DynamicResource Accent}\"/>", bloco);
        int raios = bloco.Split("CornerRadius=\"999\"").Length - 1;
        Assert.True(raios == 2,
            $"trilha e indicador precisam de CornerRadius=999 (achei {raios})");
        Assert.DoesNotContain("CornerRadius=\"3\"", bloco);
        Assert.Contains("x:Key=\"Accent\" Color=\"#4F8CFF\"", Tema());
    }

    // ---------- Item 7: interruptor padrão + caixa de marcação ----------

    [Fact]
    public void SwitchImplicito_Trilho51x31_Polegar27_ComRotulo()
    {
        // O implícito é o que as páginas recebem sem estilo nomeado:
        // ele sobe para a geometria do SettingsSwitch (51×31/27)
        // MANTENDO o ContentPresenter — promover o SettingsSwitch a
        // implícito apagaria os rótulos (ele não tem apresentador).
        string tema = Tema();
        int ini = tema.IndexOf("<Style TargetType=\"CheckBox\">", StringComparison.Ordinal);
        Assert.True(ini >= 0, "estilo implícito de CheckBox não encontrado");
        int fim = tema.IndexOf("</Style>", ini, StringComparison.Ordinal);
        string bloco = tema[ini..(fim + "</Style>".Length)];
        Assert.Contains("Width=\"51\" Height=\"31\"", bloco);
        Assert.Contains("Width=\"27\" Height=\"27\"", bloco);
        Assert.Contains("ContentPresenter", bloco);
    }

    [Fact]
    public void SettingsSwitch_Intacto_51x31_Polegar27()
    {
        // ANTI-REGRESSÃO (já passava na base): o interruptor de
        // Ajustes não muda enquanto o implícito sobe de geometria.
        string bloco = Bloco(Tema(), "SettingsSwitch");
        Assert.Contains("<Setter Property=\"Width\" Value=\"51\"/>", bloco);
        Assert.Contains("<Setter Property=\"Height\" Value=\"31\"/>", bloco);
        Assert.Contains("Width=\"51\" Height=\"31\"", bloco);
        Assert.Contains("Width=\"27\" Height=\"27\"", bloco);
    }

    [Fact]
    public void SquareCheckBox_Existe_QuadradoComMarca()
    {
        // Onde o gesto é MARCAR (não ligar/desligar), a peça é a
        // caixa quadrada com marca — estilo aditivo; a troca por
        // página é das frentes S (DDU, Instalar apps, Portas).
        string bloco = Bloco(Tema(), "SquareCheckBox");
        Assert.Contains("Width=\"20\" Height=\"20\"", bloco);
        Assert.Contains("Path", bloco);
        Assert.Contains("Property=\"IsChecked\" Value=\"True\"", bloco);
        Assert.Contains("TargetName=\"mark\" Property=\"Visibility\" Value=\"Visible\"", bloco);
    }

    // ---------- Item 8: campo de busca/input ----------

    [Theory]
    [InlineData("TextBox")]
    [InlineData("PasswordBox")]
    public void InputImplicito_Superficie13_Raio10_Fonte13e5(string alvo)
    {
        // Superfície branca .13 (SearchFieldBg, o token de campo da
        // casa — NÃO se sobe o GlassSurface2, compartilhado com
        // botões e listas), raio pelo recurso RadiusInput=10 (a
        // forma de recurso que o CamposDeTextoTests sempre exigiu)
        // e fonte 13,5, exceção exata da gramática de campo.
        string tema = Tema();
        int ini = tema.IndexOf($"<Style TargetType=\"{alvo}\">", StringComparison.Ordinal);
        Assert.True(ini >= 0, $"estilo implícito de {alvo} não encontrado");
        int fim = tema.IndexOf("</Style>", ini, StringComparison.Ordinal);
        string bloco = tema[ini..(fim + "</Style>".Length)];
        Assert.Contains(
            "<Setter Property=\"Background\" Value=\"{DynamicResource SearchFieldBg}\"/>", bloco);
        Assert.Contains("<Setter Property=\"FontSize\" Value=\"13.5\"/>", bloco);
        Assert.Contains("CornerRadius=\"{StaticResource RadiusInput}\"", bloco);
        Assert.Equal("10", TemaXml().Descendants(Xaml + "CornerRadius")
            .Single(e => e.Attribute(X + "Key")?.Value == "RadiusInput").Value);
        Assert.Equal(10, DesignTokens.RadiusInput);
    }

    [Fact]
    public void SearchBox_Fonte13e5_SuperficieERaioMantidos()
    {
        // A busca do topo já passava em superfície (.13) e raio
        // (10); só a fonte muda — e o raio passa a ser pelo recurso
        // RadiusInput, mesmo valor, forma mais forte.
        string bloco = Bloco(Tema(), "SearchBox");
        Assert.Contains("<Setter Property=\"FontSize\" Value=\"13.5\"/>", bloco);
        Assert.Contains(
            "<Setter Property=\"Background\" Value=\"{DynamicResource SearchFieldBg}\"/>", bloco);
        Assert.Contains("CornerRadius=\"{StaticResource RadiusInput}\"", bloco);
    }

    // ---------- Item 9: cartão + layout-base ----------

    [Fact]
    public void CardBorder_Padding24_Raio14()
    {
        // Padding 20 → 24 (o CardTemplate da Energia já usava 24 por
        // override local: o defeito era do estilo-base). O raio 14
        // já passava e fica amarrado contra regressão.
        var cartao = EstiloXml(TemaXml(), "CardBorder");
        Assert.Equal("24", Setter(cartao, "Padding"));
        Assert.Equal("{StaticResource RadiusCard}", Setter(cartao, "CornerRadius"));
        Assert.Equal(14, DesignTokens.RadiusCard);
    }

    [Fact]
    public void CardTitle_Existe_15SemiBold_FamiliaDoCorpo()
    {
        // Título de cartão dedicado (15/600, família do corpo),
        // aditivo: as páginas o adotam nas frentes S.
        var titulo = EstiloXml(TemaXml(), "CardTitle");
        Assert.Equal("15", Setter(titulo, "FontSize"));
        Assert.Equal("SemiBold", Setter(titulo, "FontWeight"));
        Assert.Equal("{StaticResource Text}", Setter(titulo, "FontFamily"));
    }

    [Fact]
    public void CardFrame_FileteInset_Branco05_NoTopo()
    {
        // Filete de luz inset no topo, branco .05: gradiente
        // horizontal com pico #0DFFFFFF (alfa 0x0D ≈ 5,1%) no centro
        // e 0 nas pontas (receita §4b), congelado, desenhado como
        // elemento sobreposto no template do CardFrame — a forma
        // estrutural honesta do filete (Border não tem Template).
        string tema = Tema();
        Assert.Contains("x:Key=\"CardSpecular\"", tema);
        Assert.Contains("Color=\"#0DFFFFFF\"", tema);
        string bloco = Bloco(tema, "CardFrame");
        // Correção B1 da PR #1259: o consumo passa a
        // DynamicResource — com StaticResource o filete não
        // acompanhava a troca de tema (o token não tinha espelho);
        // o espelho completo é amarrado pela guarda nova
        // CardSpecularEspelhoTests.
        Assert.Contains("{DynamicResource CardSpecular}", bloco);
        Assert.Contains("{StaticResource RadiusCard}", bloco);
        Assert.Contains("<Setter Property=\"Padding\" Value=\"24\"/>", bloco);
        Assert.Contains("VerticalAlignment=\"Top\"", bloco);
    }

    [Fact]
    public void LayoutBase_MaxWidth1280_JaConformeNaCasca()
    {
        // JÁ-CONFORME (registrado com evidência, não refeito): o
        // layout-base de 1280 centrado foi integrado na casca D3c e
        // vive no MainWindow.xaml, fora do Theme.xaml desta frente.
        string janela = File.ReadAllText(Path.Combine(Raiz, "MainWindow.xaml"));
        Assert.Contains("MaxWidth=\"1280\"", janela);
        Assert.Contains("HorizontalAlignment=\"Center\"", janela);
    }
}
