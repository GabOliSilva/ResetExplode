using System.Reflection;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Guarda da CORREÇÃO B1 da PR #1259 (Frente 0, Onda Excelência
/// Visual), apontada pelo Auditor 13: o token CardSpecular — o
/// gradiente do filete de luz do cartão — era o ÚNICO token novo
/// da frente sem espelho de tema: existia só no Theme.xaml,
/// consumido via StaticResource, com ZERO ocorrências no
/// ThemeManager.cs (Palette/Resolve/Apply) e no DesignTokens.cs.
/// Os especulares irmãos (GlassSpecular/PanelSpecular) têm os
/// três lugares: paleta escuro/claro, Resolve de alto contraste
/// (GrayText do sistema) e valor nomeado. Esta guarda amarra o
/// CardSpecular ao mesmo espelho, com valores por tema:
/// - escuro: pico #0DFFFFFF (branco .05) — o valor visual vigente
///   da Frente 0, PRESERVADO (a correção não muda o desenho no
///   tema escuro);
/// - claro: pico #26000000 — o preto translúcido que os irmãos
///   GlassSpecular/PanelSpecular usam no claro;
/// - alto contraste: GrayText do sistema, como os irmãos.
/// Como o CardSpecular é um GRADIENTE e a Palette injeta pincéis
/// sólidos, a paleta carrega o PICO do gradiente e o Apply o
/// reconstrói a partir do pico resolvido (precedente dos degradês
/// espelhados pelo mecanismo especial do Apply); o consumo no
/// CardFrame passa a DynamicResource, o mecanismo dinâmico da
/// casa, para a troca de tema valer na hora.
/// A guarda nasce VERMELHA na main 3e693ca (a #1259 foi mergeada
/// com o defeito): ela lê o DesignTokens por reflexão de propósito,
/// para compilar na base e reprovar nos FATOS, não no build.
/// NÃO verificado aqui: o efeito visual real — segue "aguardando
/// captura" no rodízio de Gabriel com o pacote fechado da onda.
/// </summary>
public sealed class CardSpecularEspelhoTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private const string PicoEscuro = "#0DFFFFFF";
    private const string PicoClaro = "#26000000";

    private static string Tema() =>
        File.ReadAllText(Path.Combine(Raiz, "Theme.xaml"));

    private static string Gerente() =>
        File.ReadAllText(Path.Combine(Raiz, "ThemeManager.cs"));

    /// <summary>Bloco textual: da chave ao fechamento da tag dada.</summary>
    private static string Bloco(string texto, string chave, string fechamento)
    {
        int ini = texto.IndexOf($"x:Key=\"{chave}\"", StringComparison.Ordinal);
        Assert.True(ini >= 0, $"recurso {chave} não encontrado");
        int fim = texto.IndexOf(fechamento, ini, StringComparison.Ordinal);
        Assert.True(fim > ini, $"fim de {chave} não encontrado");
        return texto[ini..(fim + fechamento.Length)];
    }

    private static (string? Dark, string? Light) EntradaDaPaleta()
    {
        var entrada = ThemeManager.Palette
            .FirstOrDefault(p => p.Key as string == "CardSpecular");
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

    private static string? TokenDoDesign(string campo) =>
        typeof(DesignTokens)
            .GetField(campo, BindingFlags.Public | BindingFlags.Static)
            ?.GetRawConstantValue() as string;

    /// <summary>Função única de conferência do espelho inteiro —
    /// os fatos sobre os arquivos reais passam por ela, e o
    /// plantado (o estado SEM espelho, o da #1259 mergeada)
    /// reprova nela.</summary>
    private static bool EspelhoConfere(
        string? paletaEscuro, string? paletaClaro, string? altoContraste,
        string? tokensEscuro, string? tokensClaro,
        string tema, string gerente)
    {
        if (paletaEscuro != PicoEscuro || paletaClaro != PicoClaro)
            return false;
        if (altoContraste is null) return false;
        if (tokensEscuro != PicoEscuro || tokensClaro != PicoClaro)
            return false;
        // XAML: o gradiente do escuro segue o desenho vigente —
        // pontas transparentes, pico no centro, congelado.
        string gradiente = Bloco(tema, "CardSpecular", "</LinearGradientBrush>");
        if (!gradiente.Contains("PresentationOptions:Freeze=\"True\"")) return false;
        int ponta1 = gradiente.IndexOf("Color=\"#00FFFFFF\"", StringComparison.Ordinal);
        int pico = gradiente.IndexOf($"Color=\"{PicoEscuro}\"", StringComparison.Ordinal);
        int ponta2 = ponta1 < 0 ? -1
            : gradiente.IndexOf("Color=\"#00FFFFFF\"", ponta1 + 1, StringComparison.Ordinal);
        if (ponta1 < 0 || pico < ponta1 || ponta2 < pico) return false;
        // Consumo pelo mecanismo dinâmico da casa, nunca estático.
        string cartao = Bloco(tema, "CardFrame", "</Style>");
        if (!cartao.Contains("{DynamicResource CardSpecular}")) return false;
        if (tema.Contains("{StaticResource CardSpecular}")) return false;
        // Apply: o gradiente é reconstruído na chave a partir do
        // pico resolvido (a paleta sozinha deixaria um sólido).
        if (!gerente.Contains("res[\"CardSpecular\"]")) return false;
        return true;
    }

    private static ThemeManager.SystemPalette SistemaFicticio() => new(
        Window: "#000000", WindowText: "#FFFFFF",
        Highlight: "#000000", HighlightText: "#FFFFFF",
        GrayText: "#112233", HotTrack: "#000000");

    [Fact]
    public void Palette_CardSpecular_PicoEscuroPreservadoEClaroDosIrmaos()
    {
        var (dark, light) = EntradaDaPaleta();
        Assert.Equal(PicoEscuro, dark);
        Assert.Equal(PicoClaro, light);
        // Os irmãos, no mesmo fato: é o padrão que o CardSpecular
        // passa a seguir (claro idêntico, alto contraste idêntico).
        var vidro = ThemeManager.Palette.Single(p => p.Key as string == "GlassSpecular");
        var painel = ThemeManager.Palette.Single(p => p.Key as string == "PanelSpecular");
        Assert.Equal(vidro.Light, light);
        Assert.Equal(painel.Light, light);
    }

    [Fact]
    public void Resolve_CardSpecular_ModosNormaisDevolvemAPaleta()
    {
        var sistema = SistemaFicticio();
        Assert.Equal(PicoEscuro,
            ResolveHex(light: false, highContrast: false, sistema, "CardSpecular"));
        Assert.Equal(PicoClaro,
            ResolveHex(light: true, highContrast: false, sistema, "CardSpecular"));
    }

    [Fact]
    public void Resolve_CardSpecular_AltoContrasteSegueGrayTextDosIrmaos()
    {
        var sistema = SistemaFicticio();
        Assert.Equal(sistema.GrayText,
            ResolveHex(light: false, highContrast: true, sistema, "CardSpecular"));
        Assert.Equal(sistema.GrayText,
            ResolveHex(light: false, highContrast: true, sistema, "GlassSpecular"));
        Assert.Equal(sistema.GrayText,
            ResolveHex(light: false, highContrast: true, sistema, "PanelSpecular"));
    }

    [Fact]
    public void DesignTokens_CardSpecular_ConfereComPaletaNosDoisTemas()
    {
        Assert.Equal(PicoEscuro, TokenDoDesign("CardSpecular"));
        Assert.Equal(PicoClaro, TokenDoDesign("CardSpecularLight"));
        // O alfa do pico escuro é o .05 do desenho (0x0D), conferido
        // pelo mesmo AlphaOf que amarra os demais vidros da casa.
        Assert.Equal(0x0D, DesignTokens.AlphaOf(TokenDoDesign("CardSpecular")!));
    }

    [Fact]
    public void EspelhoCompleto_NasTresFontesComValoresPorTema()
    {
        var (dark, light) = EntradaDaPaleta();
        Assert.True(EspelhoConfere(
            dark, light,
            ResolveHex(light: false, highContrast: true, SistemaFicticio(), "CardSpecular"),
            TokenDoDesign("CardSpecular"), TokenDoDesign("CardSpecularLight"),
            Tema(), Gerente()),
            "CardSpecular precisa do espelho completo: Palette (escuro/claro), " +
            "Resolve (alto contraste), DesignTokens, gradiente do XAML preservado, " +
            "consumo DynamicResource e reconstrução do gradiente no Apply");
    }

    [Fact]
    public void Guarda_ReprovaPlantadoSemEspelhoDaPr1259()
    {
        // Plantado: o estado mergeado pela #1259 — token só no XAML,
        // sem paleta, sem DesignTokens, consumo estático. A mesma
        // função que aprova o arquivo corrigido reprova o plantado.
        string temaPlantado = Tema().Replace(
            "{StaticResource CardSpecular}", "{StaticResource CardSpecular}");
        Assert.False(EspelhoConfere(
            null, null, null, null, null, temaPlantado, ""));
        // E o estado real da base (sem espelho) também reprovaria:
        // os valores lidos dos arquivos reais são os do fato acima;
        // aqui o plantado é só de consumo estático sobre o tema real.
        string temaEstatico = Tema().Replace(
            "{DynamicResource CardSpecular}", "{StaticResource CardSpecular}");
        var (dark, light) = EntradaDaPaleta();
        Assert.False(EspelhoConfere(
            dark, light,
            ResolveHex(light: false, highContrast: true, SistemaFicticio(), "CardSpecular"),
            TokenDoDesign("CardSpecular"), TokenDoDesign("CardSpecularLight"),
            temaEstatico, Gerente()));
    }
}
