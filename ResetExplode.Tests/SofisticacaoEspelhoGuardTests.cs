using System.Reflection;
using System.Xml.Linq;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Guarda da CAMADA DE SOFISTICAÇÃO VISUAL (rodízio de 2026-12-23):
/// Gabriel aprovou o funcionamento, mas achou a interface "super
/// basicona" — cartões cinza chapados, sem profundidade, cabeçalho
/// sem acento. A direção aprovada eleva o acabamento SEM trocar a
/// pele congelada: sistema de elevação por tokens (gradiente de
/// superfície, borda luminosa no topo e sombra suave), estilo
/// estrutural ElevatedCardFrame aplicado SÓ aos cartões principais
/// das telas de maior uso. (Os cabeçalhos NÃO mudam: família do
/// H1 e cor do Eyebrow são pinos da fundação — ver o fato
/// Cabecalhos_PinosDaFundacaoPreservados.)
/// Esta guarda amarra o sistema inteiro, no padrão do espelho do
/// CardSpecular (CardSpecularEspelhoTests):
/// - os tokens novos existem nos três lugares (Theme.xaml,
///   ThemeManager Palette/Resolve/Apply, DesignTokens), com os
///   valores por tema: superfície em torno do CardWarm no escuro,
///   degrau claro no modo claro, superfície do sistema no alto
///   contraste; borda luminosa translúcida (pico), GrayText no
///   alto contraste, como os especulares irmãos;
/// - o estilo ElevatedCardFrame consome os três tokens, traz o
///   filete CardSpecular e NÃO é controle focável (cartão é
///   contêiner, não controle — sem regressão de tabulação);
/// - o consumo é contado nas cinco páginas (Visão geral, Minha
///   máquina, Sensores, Benchmark e Energia pelo CardTemplate) —
///   token declarado sem consumo reprova, como na
///   PeleConsumoTokensGuardTests;
/// - pinos de regressão: o GlassCard chapado continua existindo
///   (é a camada secundária), o DangerText #FF7166 não muda e os
///   pisos de fonte não se movem.
/// Os campos novos do DesignTokens são lidos por reflexão de
/// propósito: a guarda compila na base e reprova nos FATOS.
/// NÃO verificado aqui: o efeito visual real — segue aguardando
/// a revalidação de Gabriel no pacote único do rodízio.
/// </summary>
public sealed class SofisticacaoEspelhoGuardTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static readonly XNamespace XamlNs =
        "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace XNs =
        "http://schemas.microsoft.com/winfx/2006/xaml";

    // Onda 0 Direção A (2026-12-28): topo/base do cartão elevado
    // viram S3/S2 da escada (eram degraus do grafite quente).
    private const string SupTopoEscuro = "#1D2431";
    private const string SupTopoClaro = "#FFFFFF";
    private const string SupBaseEscuro = "#161B24";
    private const string SupBaseClaro = "#EBECEE";
    private const string BordaEscuro = "#1AFFFFFF";
    private const string BordaClaro = "#26000000";

    private static string Tema() =>
        File.ReadAllText(Path.Combine(Raiz, "Theme.xaml"));

    private static string Janela() =>
        File.ReadAllText(Path.Combine(Raiz, "MainWindow.xaml"));

    private static string Gerente() =>
        File.ReadAllText(Path.Combine(Raiz, "ThemeManager.cs"));

    private static (string? Dark, string? Light) EntradaDaPaleta(string chave)
    {
        var entrada = ThemeManager.Palette
            .FirstOrDefault(p => p.Key as string == chave);
        return entrada.Key is null
            ? (null, null)
            : (entrada.Dark, entrada.Light);
    }

    private static string? ResolveHex(bool light, bool highContrast,
        ThemeManager.SystemPalette system, string chave) =>
        ThemeManager.Resolve(light, highContrast, system)
            .Where(p => p.Key as string == chave)
            .Select(p => p.Hex)
            .FirstOrDefault();

    private static object? TokenDoDesign(string campo) =>
        typeof(DesignTokens)
            .GetField(campo, BindingFlags.Public | BindingFlags.Static)
            ?.GetRawConstantValue();

    private static ThemeManager.SystemPalette SistemaFicticio() => new(
        Window: "#000000", WindowText: "#FFFFFF",
        Highlight: "#000000", HighlightText: "#FFFFFF",
        GrayText: "#112233", HotTrack: "#000000");

    /// <summary>Bloco textual: da chave ao fechamento da tag dada.</summary>
    private static string Bloco(string texto, string chave, string fechamento)
    {
        int ini = texto.IndexOf($"x:Key=\"{chave}\"", StringComparison.Ordinal);
        Assert.True(ini >= 0, $"recurso {chave} não encontrado");
        int fim = texto.IndexOf(fechamento, ini, StringComparison.Ordinal);
        Assert.True(fim > ini, $"fim de {chave} não encontrado");
        return texto[ini..(fim + fechamento.Length)];
    }

    [Fact]
    public void Palette_SuperficieDaElevacao_ValoresNosDoisTemas()
    {
        Assert.Equal((SupTopoEscuro, SupTopoClaro),
            EntradaDaPaleta("CardSurfaceTop"));
        Assert.Equal((SupBaseEscuro, SupBaseClaro),
            EntradaDaPaleta("CardSurfaceBottom"));
        // O pico da borda segue os especulares irmãos no claro.
        Assert.Equal((BordaEscuro, BordaClaro),
            EntradaDaPaleta("CardEdge"));
        var especular = EntradaDaPaleta("GlassSpecular");
        Assert.Equal(especular.Light, BordaClaro);
    }

    [Fact]
    public void Resolve_Elevacao_AltoContrasteSegueOSistema()
    {
        var sistema = SistemaFicticio();
        // Superfície vira a superfície do sistema (o degradê some,
        // quem separa é a borda do sistema); a borda luminosa vira
        // o GrayText, como os especulares irmãos.
        Assert.Equal(sistema.Window,
            ResolveHex(false, true, sistema, "CardSurfaceTop"));
        Assert.Equal(sistema.Window,
            ResolveHex(false, true, sistema, "CardSurfaceBottom"));
        Assert.Equal(sistema.GrayText,
            ResolveHex(false, true, sistema, "CardEdge"));
        // Nos modos normais, a paleta manda.
        Assert.Equal(SupTopoEscuro,
            ResolveHex(false, false, sistema, "CardSurfaceTop"));
        Assert.Equal(SupTopoClaro,
            ResolveHex(true, false, sistema, "CardSurfaceTop"));
        Assert.Equal(BordaEscuro,
            ResolveHex(false, false, sistema, "CardEdge"));
    }

    [Fact]
    public void DesignTokens_EspelhoDaElevacaoConfere()
    {
        Assert.Equal(SupTopoEscuro, TokenDoDesign("CardSurfaceTop"));
        Assert.Equal(SupTopoClaro, TokenDoDesign("CardSurfaceTopLight"));
        Assert.Equal(SupBaseEscuro, TokenDoDesign("CardSurfaceBottom"));
        Assert.Equal(SupBaseClaro, TokenDoDesign("CardSurfaceBottomLight"));
        Assert.Equal(BordaEscuro, TokenDoDesign("CardEdge"));
        Assert.Equal(BordaClaro, TokenDoDesign("CardEdgeLight"));
        Assert.Equal(16.0, TokenDoDesign("CardShadowBlur"));
        Assert.Equal(3.0, TokenDoDesign("CardShadowDepth"));
        Assert.Equal(0.35, TokenDoDesign("CardShadowOpacity"));
    }

    [Fact]
    public void Tema_GradientesESombraDaElevacaoDeclarados()
    {
        var tema = XDocument.Load(Path.Combine(Raiz, "Theme.xaml"));
        // Superfície: degradê vertical com os dois stops do escuro.
        var superficie = tema.Descendants(XamlNs + "LinearGradientBrush")
            .Single(e => e.Attribute(XNs + "Key")?.Value == "CardSurfaceBrush");
        var stopsSup = superficie.Elements(XamlNs + "GradientStop")
            .Select(s => (s.Attribute("Color")?.Value,
                s.Attribute("Offset")?.Value)).ToArray();
        Assert.Equal(2, stopsSup.Length);
        Assert.Equal((SupTopoEscuro, "0"), stopsSup[0]);
        Assert.Equal((SupBaseEscuro, "1"), stopsSup[1]);
        // Borda: topo luminoso que assenta no GlassLine.
        var borda = tema.Descendants(XamlNs + "LinearGradientBrush")
            .Single(e => e.Attribute(XNs + "Key")?.Value == "CardEdgeBrush");
        var stopsBorda = borda.Elements(XamlNs + "GradientStop")
            .Select(s => (s.Attribute("Color")?.Value,
                s.Attribute("Offset")?.Value)).ToArray();
        Assert.True(stopsBorda.Length >= 2);
        Assert.Equal((BordaEscuro, "0"), stopsBorda[0]);
        Assert.Equal("#12FFFFFF", stopsBorda[^1].Item1);
        // Sombra: efeito nomeado, suave, congelado.
        string sombra = Bloco(Tema(), "CardShadow", "</DropShadowEffect>");
        Assert.Contains("BlurRadius=\"16\"", sombra);
        Assert.Contains("ShadowDepth=\"3\"", sombra);
        Assert.Contains("Opacity=\"0.35\"", sombra);
        Assert.Contains("PresentationOptions:Freeze=\"True\"", sombra);
    }

    [Fact]
    public void Tema_EstiloDoCartaoElevadoConsomeOsTokensSemVirarControle()
    {
        string estilo = Bloco(Tema(), "ElevatedCardFrame", "</Style>");
        Assert.Contains("{DynamicResource CardSurfaceBrush}", estilo);
        Assert.Contains("{DynamicResource CardEdgeBrush}", estilo);
        Assert.Contains("{StaticResource CardShadow}", estilo);
        // O filete de luz da casa coroa o cartão elevado.
        Assert.Contains("{DynamicResource CardSpecular}", estilo);
        // Cartão é contêiner: sem foco e fora da tabulação, como o
        // Border que ele substitui nos cartões principais.
        Assert.Contains("Property=\"Focusable\" Value=\"False\"", estilo);
        Assert.Contains("Property=\"IsTabStop\" Value=\"False\"", estilo);
        // A camada chapada continua existindo para os cartões
        // secundários: elevado = principal, plano = secundário.
        Assert.Contains("x:Key=\"GlassCard\"", Tema());
        Assert.Contains("x:Key=\"CardFrame\"", Tema());
    }

    [Fact]
    public void Gerente_ReconstroiOsDoisGradientesNoApply()
    {
        // A paleta injeta pincéis sólidos: sem a reconstrução, a
        // chave do degradê viraria um sólido na troca de tema
        // (a lição da correção B1 do CardSpecular).
        Assert.Contains("res[\"CardSurfaceBrush\"]", Gerente());
        Assert.Contains("res[\"CardEdgeBrush\"]", Gerente());
    }

    [Fact]
    public void Cabecalhos_PinosDaFundacaoPreservados()
    {
        // A primeira versão desta frente trocou a família do H1
        // (Text -> Display) e a cor do Eyebrow (Faint -> Accent)
        // em nome da "presença de marca nos cabeçalhos" — e a CI
        // reprovou nos pinos DELIBERADOS da fundação
        // (Frente0FundacaoTests.H1_FamiliaDoCorpo,
        // TypographyFoundationTests.Titulos e
        // TokensSistemicosD3bTests.Eyebrow_CinzaDaReferencia).
        // Decisão registrada: o pino da fundação fica — a
        // sofisticação não desfaz decisão de especificação; a
        // presença de marca mora na elevação dos cartões e nos
        // filetes de acento das seções densas (PR2). Este fato é
        // o pino de regressão dos dois valores.
        string tema = Tema();
        string h1 = Bloco(tema, "H1", "</Style>");
        Assert.Contains("{StaticResource Text}", h1);
        Assert.Contains("FontSize\" Value=\"28\"", h1);
        string eyebrow = Bloco(tema, "Eyebrow", "</Style>");
        Assert.Contains("{DynamicResource Faint}", eyebrow);
        Assert.Contains("FontSize\" Value=\"12\"", eyebrow);
    }

    private static string Regiao(string janela, string inicio, string fim)
    {
        int a = janela.IndexOf($"x:Name=\"{inicio}\"", StringComparison.Ordinal);
        Assert.True(a >= 0, $"página {inicio} não encontrada");
        int b = janela.IndexOf($"x:Name=\"{fim}\"", a, StringComparison.Ordinal);
        Assert.True(b > a, $"fim da região de {inicio} não encontrado");
        return janela[a..b];
    }

    private static int Contar(string texto, string trecho) =>
        texto.Split(trecho).Length - 1;

    [Fact]
    public void Consumo_CartoesPrincipaisDasCincoPaginas()
    {
        string janela = Janela();
        const string estilo = "{StaticResource ElevatedCardFrame}";
        // Visão geral: os 12 cartões principais (veredito fora — o
        // herói tem tratamento próprio, CardHero/RadiusModal).
        Assert.Equal(12, Contar(
            Regiao(janela, "PageDash", "PageHistory"), estilo));
        // Minha máquina: os 8 cartões de seção (NotebookCard fora —
        // raio próprio e captura por VisualBrush no código).
        Assert.Equal(8, Contar(
            Regiao(janela, "PageSystem", "PageEnergy"), estilo));
        // Sensores: o cartão de grupo e o cartão da sessão.
        Assert.Equal(2, Contar(
            Regiao(janela, "PageSensors", "PageComponents"), estilo));
        // Benchmark: os 25 cartões de painel (configuração,
        // resultados e históricos de primeiro nível).
        Assert.Equal(25, Contar(
            Regiao(janela, "PageBench", "PageOptimize"), estilo));
        // Energia: todos os cartões nascem do CardTemplate do tema.
        string modelo = Bloco(Tema(), "CardTemplate", "</DataTemplate>");
        Assert.Contains(estilo, modelo);
    }

    [Fact]
    public void Regressao_PerigoEPisosIntactos()
    {
        string tema = Tema();
        Assert.Contains("x:Key=\"DangerText\" Color=\"#FF7166\"", tema);
        Assert.Contains("x:Key=\"CardWarm\" Color=\"#161B24\"", tema);
        // O cartão elevado é ADITIVO: o GlassCard não muda de valor.
        string cartao = Bloco(tema, "CardBorder", "</Style>");
        Assert.Contains("{DynamicResource CardWarm}", cartao);
    }
}
