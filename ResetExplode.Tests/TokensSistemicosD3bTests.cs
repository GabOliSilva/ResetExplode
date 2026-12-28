using System.Text.RegularExpressions;
using System.Xml.Linq;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Guarda da frente D3b da Onda Excelência Visual (2026-12-20):
/// fundação de TOKENS SISTÊMICOS — matiz grafite neutro, aurora
/// calibrada de 4 manchas, painel de conteúdo flutuante, vidro da
/// lateral, PrimaryButton, Chip em gramática de segmentado, eyebrow,
/// raio de cartão 14, largura máxima de conteúdo e pílulas de estado.
///
/// Régua: Pesquisa C (pesquisa-c-tokens-profundidade.md, §4) e as
/// fichas 1/3/5. Valores alvo medidos nos mockups aprovados:
///   fundo #101012 · cartão #2A2A2E · Fg #F5F5F7 · Faint #98989F
///   aurora azul .55 / roxo .30 / verde .22 / ciano .20 (4 manchas)
///   vidro da lateral ~50% com borda .16 (filete especular .38 é
///   token separado) · primário em degradê #2F8CFF→#0A74E8 com
///   texto branco e raio 9 · chip selecionado em degradê cinza
///   sobre o trilho SegTrackBrush .24 · eyebrow cinza #98989F ·
///   RadiusCard 14 · conteúdo com MaxWidth 1280.
///
/// ATUALIZAÇÃO Onda 0 Direção A "Instrumento" (2026-12-28, virada
/// de 2026-12-24): os valores-alvo abaixo são os da Direção A —
/// canvas #0A0C10, cartão #161B24, Fg #F2F5F9, Faint #7C8DA3,
/// acento #4F8CFF, OK #35C48D, atenção #E8B33C. A régua D3b de
/// matiz grafite fica supersedida; a estrutura da guarda segue.
///
/// A sombra do painel de conteúdo mora no Border IRMÃO sem filhos
/// ContentPanelShadow — NUNCA Effect sobre o ContentPanel, que tem
/// texto (causa provada da Pesquisa B / guarda D3a de nitidez).
/// </summary>
public sealed class TokensSistemicosD3bTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static readonly XNamespace Xaml =
        "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace X =
        "http://schemas.microsoft.com/winfx/2006/xaml";

    private static string Tema() =>
        File.ReadAllText(Path.Combine(Raiz, "Theme.xaml"));

    private static string JanelaTexto() =>
        File.ReadAllText(Path.Combine(Raiz, "MainWindow.xaml"));

    private static XDocument Janela() =>
        XDocument.Load(Path.Combine(Raiz, "MainWindow.xaml"));

    private static string Gerente() =>
        File.ReadAllText(Path.Combine(Raiz, "ThemeManager.cs"));

    /// <summary>Trecho do Theme.xaml entre dois marcadores (estilo).</summary>
    private static string Trecho(string texto, string inicio, string fim)
    {
        int a = texto.IndexOf(inicio, StringComparison.Ordinal);
        Assert.True(a >= 0, $"marcador inicial não encontrado: {inicio}");
        int b = texto.IndexOf(fim, a + inicio.Length, StringComparison.Ordinal);
        Assert.True(b > a, $"marcador final não encontrado: {fim}");
        return texto[a..b];
    }

    private static XElement PorNome(XDocument doc, string nome) =>
        doc.Descendants().Single(e => (string?)e.Attribute(X + "Name") == nome);

    // ---------- 1. Matiz grafite neutro ----------

    [Theory]
    [InlineData("Bg", "#0A0C10")]
    [InlineData("Panel", "#10131A")]
    [InlineData("Card", "#161B24")]
    [InlineData("Hover", "#1D2431")]
    [InlineData("Fg", "#F2F5F9")]
    [InlineData("Faint", "#7C8DA3")]
    public void MatizGrafite_TokensDaReferencia(string chave, string valor)
    {
        Assert.Contains($"x:Key=\"{chave}\" Color=\"{valor}\"", Tema());
        // O espelho do modo escuro no ThemeManager acompanha o token.
        Assert.Contains($"\"{chave}\", \"{valor}\"", Gerente());
    }

    [Fact]
    public void MatizAzulado_MutedDaDirecaoA()
    {
        // Onda 0 Direção A (2026-12-28): o Muted volta a ser
        // azul-cinza por desenho — Texto 2 da escada azulada
        // (#9AA7B8); o grafite neutro da D3b fica supersedido.
        Assert.Contains("x:Key=\"Muted\" Color=\"#9AA7B8\"", Tema());
        Assert.DoesNotContain("#B8B8BC", Tema());
        Assert.DoesNotContain("#B8C0CC", Tema());
        Assert.DoesNotContain("#8A94A3", Tema());
        Assert.DoesNotContain("#0B0E14", Tema());
        Assert.DoesNotContain("#181B21", Tema());
    }

    // ---------- 2. Aurora calibrada: 4 manchas ----------

    [Theory]
    [InlineData("AuroraAzul", "#8C0A84FF")]
    [InlineData("AuroraRoxo", "#4DBF5AF2")]
    [InlineData("AuroraVerde", "#3830D158")]
    [InlineData("AuroraCiano", "#3364D2FF")]
    public void Aurora_QuatroManchasComAlfasDaReferencia(string chave, string valor)
    {
        Assert.Contains($"x:Key=\"{chave}\">{valor}<", Tema());
        Assert.Contains($"ConvertFromString(\"{valor}\")", Gerente());
        Assert.Contains($"res[\"{chave}\"]", Gerente());
    }

    [Fact]
    public void Aurora_CascaTemQuatroRadiaisNasPosicoesMedidas()
    {
        string janela = JanelaTexto();
        string aurora = Trecho(janela, "Aurora de cor", "Barra de título");
        foreach (string chave in new[] { "AuroraAzul", "AuroraRoxo", "AuroraVerde", "AuroraCiano" })
            Assert.Contains($"{{DynamicResource {chave}}}", aurora);
        // Posições medidas (centro = origem) da referência.
        foreach (string centro in new[] { "0.06,-0.08", "0.34,0.38", "0.22,1.12", "0,0.62" })
            Assert.Contains($"Center=\"{centro}\"", aurora);
        // Queda a transparente em ~63% nas 4 manchas.
        Assert.Equal(4, Regex.Matches(aurora,
            "Offset=\"0.63\" Color=\"#00000000\"").Count);
    }

    // ---------- 3. ContentPanel flutuante ----------

    [Fact]
    public void ContentPanel_SemEffect_SombraNoIrmaoSemFilhos()
    {
        XDocument doc = Janela();
        XElement painel = PorNome(doc, "ContentPanel");
        // O Effect proibido é o do PRÓPRIO ContentPanel (filho direto
        // Border.Effect): dentro das páginas há irmãos de sombra
        // legítimos do padrão D3a (ex. DashVerdictCardShadow), que
        // não são Effect do painel.
        Assert.False(painel.Elements(Xaml + "Border.Effect").Any(),
            "ContentPanel com Effect desliga o ClearType (Pesquisa B)");
        Assert.Null(painel.Attribute("Effect"));

        XElement sombra = PorNome(doc, "ContentPanelShadow");
        Assert.Equal("Border", sombra.Name.LocalName);
        Assert.Equal("False", (string?)sombra.Attribute("IsHitTestVisible"));
        XElement[] filhos = sombra.Elements().ToArray();
        Assert.Single(filhos);
        Assert.Equal("Border.Effect", filhos[0].Name.LocalName);
        XElement efeito = filhos[0].Elements(Xaml + "DropShadowEffect").Single();
        // Referência: 0 24px 60px rgba(0,0,0,.45) → Blur 52/Depth 20.
        Assert.Equal("52", (string?)efeito.Attribute("BlurRadius"));
        Assert.Equal("20", (string?)efeito.Attribute("ShadowDepth"));
        Assert.Equal("0.45", (string?)efeito.Attribute("Opacity"));
    }

    [Fact]
    public void ContentPanel_ConteudoLimitadoA1280Centrado()
    {
        XElement painel = PorNome(Janela(), "ContentPanel");
        XElement grade = painel.Elements(Xaml + "Grid").Single();
        Assert.Equal("1280", (string?)grade.Attribute("MaxWidth"));
        Assert.Equal("Center", (string?)grade.Attribute("HorizontalAlignment"));
    }

    // ---------- 4. Vidro da lateral ----------

    [Fact]
    public void Vidro_TintaCinquentaPorCentoEBordaDezesseis()
    {
        Assert.Contains("x:Key=\"GlassWarm\" Color=\"#80161B24\"", Tema());
        Assert.Contains("\"GlassWarm\", \"#80161B24\"", Gerente());
        // Borda do vidro .16; o .38 vira token próprio do filete.
        Assert.Contains("x:Key=\"GlassEdge\" Color=\"#1AFFFFFF\"", Tema());
        Assert.Contains("x:Key=\"GlassSpecular\" Color=\"#33FFFFFF\"", Tema());
        XElement lateral = PorNome(Janela(), "Sidebar");
        Assert.Equal("{DynamicResource GlassEdge}",
            (string?)lateral.Attribute("BorderBrush"));
    }

    // ---------- 5. PrimaryButton ----------

    [Fact]
    public void PrimaryButton_DegradeTextoBrancoRaio9SemBorda()
    {
        string estilo = Trecho(Tema(),
            "x:Key=\"PrimaryButton\"", "x:Key=\"OutlineButton\"");
        Assert.Contains("{StaticResource DashHeroPrimaryBrush}", estilo);
        Assert.Contains("{DynamicResource DashOnPrimary}", estilo);
        Assert.Contains("CornerRadius=\"{StaticResource RadiusPeca9}\"", estilo); // MF-PELE-CONSUMO-TOKENS: mesmo raio 9, pelo recurso RadiusPeca9
        Assert.Contains("Property=\"BorderThickness\" Value=\"0\"", estilo);
        Assert.DoesNotContain("AccentInk", estilo);
    }

    // ---------- 6. Chip em gramática de segmentado ----------

    [Fact]
    public void Chip_SobreOTrilhoSelecaoEmDegradeCinza()
    {
        string estilo = Trecho(Tema(),
            "x:Key=\"Chip\"", "x:Key=\"DashHeroPrimary\"");
        Assert.Contains("{DynamicResource SegTrackBrush}", estilo);
        Assert.Contains("{StaticResource SegSelectedBrush}", estilo);
        Assert.Contains("Property=\"FontSize\" Value=\"12.5\"", estilo);
        // Seleção NÃO é mais o Accent cheio com texto escuro.
        Assert.DoesNotContain("Property=\"Background\" Value=\"{DynamicResource Accent}\"", estilo);
        Assert.DoesNotContain("AccentInk", estilo);
    }

    // ---------- 7. Eyebrow ----------

    [Fact]
    public void Eyebrow_CinzaDaReferenciaSemiBold()
    {
        string estilo = Trecho(Tema(),
            "x:Key=\"Eyebrow\"", "x:Key=\"Body\"");
        Assert.Contains("{DynamicResource Faint}", estilo);
        Assert.Contains("Property=\"FontWeight\" Value=\"SemiBold\"", estilo);
        Assert.DoesNotContain("{DynamicResource Accent}", estilo);
    }

    // ---------- 8. Raio de cartão ----------

    [Fact]
    public void RaioDeCartao_Eh14NoTemaENoEspelho()
    {
        Assert.Contains("x:Key=\"RadiusCard\">14<", Tema());
        Assert.Equal(14, DesignTokens.RadiusCard);
    }

    // ---------- 9. Pílulas de estado ----------

    [Theory]
    [InlineData("PillOkSoft", "#2935C48D")]
    [InlineData("PillWarnSoft", "#26E8B33C")]
    [InlineData("PillNeutralSoft", "#1AFFFFFF")]
    [InlineData("SuccessText", "#35C48D")]
    [InlineData("Success", "#35C48D")]
    [InlineData("PillNeutralText", "#C9D4E2")]
    public void Pilulas_TokensDaGramaticaMedida(string chave, string valor)
    {
        Assert.Contains($"x:Key=\"{chave}\" Color=\"{valor}\"", Tema());
    }

    [Fact]
    public void Pilula_EstiloDaCasaComPontoFormaEPadding()
    {
        string estilo = Trecho(Tema(),
            "x:Key=\"StatePill\"", "x:Key=\"StatePillDot\"");
        Assert.Contains("Property=\"Padding\" Value=\"10,3\"", estilo);
        // Rodízio defeito 6b (2026-12-23): raio da base é o
        // RadiusStatePill (11), não mais o RadiusPill (999).
        Assert.Contains("{StaticResource RadiusStatePill}", estilo);
        string ponto = Trecho(Tema(),
            "x:Key=\"StatePillDot\"", "x:Key=\"StatePillText\"");
        Assert.Contains("Property=\"Width\" Value=\"6\"", ponto);
        Assert.Contains("Property=\"Height\" Value=\"6\"", ponto);
        string texto = Trecho(Tema(),
            "x:Key=\"StatePillText\"", "</ResourceDictionary>");
        Assert.Contains("Property=\"FontSize\" Value=\"12\"", texto);
        Assert.Contains("Property=\"FontWeight\" Value=\"SemiBold\"", texto);
    }
    // ---------- 10. Verde de estado: dois papéis (devolução da PR #1254, achado A1) ----------

    [Fact]
    public void VerdeDeEstado_DoisPapeis_StatusOkUsaSuccessTextComoTexto()
    {
        // Régua (Pesquisa C §4.2/§4.9): Success é PONTO/fundo de
        // estado; SuccessText é a cor de TEXTO OK. Na Direção A
        // (Onda 0) os dois papéis usam o mesmo verde #35C48D; a
        // separação de papéis segue travada abaixo.
        Assert.Contains("x:Key=\"Success\" Color=\"#35C48D\"", Tema());
        Assert.Contains("x:Key=\"SuccessText\" Color=\"#35C48D\"", Tema());
        Assert.Contains("\"Success\", \"#35C48D\"", Gerente());
        Assert.Contains("\"SuccessText\", \"#35C48D\"", Gerente());

        // O estilo StatusOk é TEXTO (14 SemiBold, consumido via
        // DataTrigger na lista de verificações da Visão geral): o
        // Foreground dele é SuccessText, nunca o Success de ponto.
        string statusOk = Trecho(Tema(),
            "x:Key=\"StatusOk\"", "x:Key=\"StatusWarning\"");
        Assert.Contains(
            "Property=\"Foreground\" Value=\"{DynamicResource SuccessText}\"",
            statusOk);
        Assert.DoesNotContain("{DynamicResource Success}", statusOk);

        // Separação de papéis no arquivo inteiro: nenhum estilo do
        // Theme.xaml usa Success como Foreground de texto, e
        // SuccessText nunca é ponto/preenchimento (Fill) nem no tema
        // nem na casca.
        Assert.DoesNotContain(
            "Property=\"Foreground\" Value=\"{DynamicResource Success}\"",
            Tema());
        Assert.DoesNotContain("Fill=\"{DynamicResource SuccessText}\"", Tema());
        Assert.DoesNotContain("Fill=\"{DynamicResource SuccessText}\"", JanelaTexto());
    }
    // ---------- 11. Vidro e seleção sincronizados (devolução da PR #1254, achado B3/B4) ----------

    [Fact]
    public void VidroTopoBaseESelecao_SeguemOsDegrausNovos()
    {
        // GlassTop/GlassBottom nasceram como os antigos Hover/Panel;
        // com a régua D3b acompanham os degraus novos: topo = Hover
        // #1D2431, base = Panel #10131A — no tema (pincel + Color) e
        // no espelho escuro do ThemeManager.
        Assert.Contains("x:Key=\"GlassTop\" Color=\"#1D2431\"", Tema());
        Assert.Contains("x:Key=\"GlassBottom\" Color=\"#10131A\"", Tema());
        Assert.Contains("x:Key=\"GlassTopColor\">#1D2431<", Tema());
        Assert.Contains("x:Key=\"GlassBottomColor\">#10131A<", Tema());
        Assert.Contains("\"GlassTop\", \"#1D2431\"", Gerente());
        Assert.Contains("\"GlassBottom\", \"#10131A\"", Gerente());
        Assert.DoesNotContain("#1F2127", Tema());
        Assert.DoesNotContain("#12151B", Tema());

        // HighlightBrushKey escuro sincronizado com o novo Hover,
        // no tema e na Palette (B4 da revisão).
        Assert.Contains("SystemColors.HighlightBrushKey}\" Color=\"#1D2431\"", Tema());
        Assert.Contains("SystemColors.InactiveSelectionHighlightBrushKey}\" Color=\"#1D2431\"", Tema());
        Assert.Contains("(SystemColors.HighlightBrushKey, \"#1D2431\"", Gerente());
        Assert.Contains("(SystemColors.InactiveSelectionHighlightBrushKey, \"#1D2431\"", Gerente());
    }
}
