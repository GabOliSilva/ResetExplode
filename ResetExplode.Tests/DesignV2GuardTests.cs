using System.Globalization;
using System.Text.RegularExpressions;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Guardas do design system v2 (Linear x Raycast, 2026-12-19) sobre o
/// Theme.xaml: os recursos v2 (vidros, raios, espaçamentos e durações) e
/// os estilos dos componentes-chave precisam continuar declarados, e o
/// piso tipográfico de 12 não pode regredir no tema. O espelho em C#
/// (DesignTokens) já é coberto por DesignTokensTests; aqui a guarda é de
/// presença no XAML e de piso de fonte, para recurso apagado ou letra
/// pequena nova não passarem em silêncio.
///
/// Escopo do piso de fonte (passo 2, parte 2 da ordem de 2026-12-19
/// 16:29): TODOS os XAML da janela (Theme, MainWindow, OverlayWindow e
/// ToastWindow) e todo o C# da raiz do app. O saneamento entrou no
/// mesmo PR dos valores: MainWindow.xaml tinha 72 FontSize abaixo de
/// 12 (9,5 a 11,5) e o C# tinha 4 (Dash x2, Launcher, xaml.cs), todos
/// elevados ao piso de 12; o corpo padrão da janela subiu de 13 para
/// 14. Guarda futura, ainda sem teste: MainWindow.xaml referenciar
/// direto um pincel de vidro v2 (GlassSurface1/GlassSurface2/
/// GlassFloating/GlassLine) — hoje as telas só consomem o estilo
/// GlassCard, então o teste nasceria falhando e foi omitido de
/// propósito.
/// </summary>
public sealed class DesignV2GuardTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static string Tema() =>
        File.ReadAllText(Path.Combine(Raiz, "Theme.xaml"));

    [Theory]
    [InlineData("GlassSurface1")]
    [InlineData("GlassSurface2")]
    [InlineData("GlassFloating")]
    [InlineData("GlassLine")]
    [InlineData("RadiusCard")]
    [InlineData("RadiusPanel")]
    [InlineData("RadiusModal")]
    [InlineData("RadiusPill")]
    [InlineData("SpaceXs")]
    [InlineData("SpaceS")]
    [InlineData("SpaceM")]
    [InlineData("SpaceL")]
    [InlineData("SpaceXl")]
    [InlineData("SpaceXxl")]
    [InlineData("MotionFast")]
    [InlineData("MotionBase")]
    [InlineData("MotionSlow")]
    public void Tema_ExpoeRecursoV2(string chave)
    {
        Assert.Contains($"x:Key=\"{chave}\"", Tema());
    }

    [Theory]
    [InlineData("NavItem")]
    [InlineData("PrimaryButton")]
    [InlineData("OutlineButton")]
    [InlineData("Chip")]
    [InlineData("CardBorder")]
    [InlineData("GlassCard")]
    [InlineData("SearchItem")]
    public void Tema_ExpoeEstiloDeComponenteChave(string chave)
    {
        Assert.Contains($"<Style x:Key=\"{chave}\"", Tema());
    }

    // Varredura por linha com a regex FontSize="([0-9.]+)": cada valor
    // abaixo de 12 precisa estar numa linha de glifo da fonte de ícones
    // (FontFamily Icons), onde o número é tamanho de desenho, não de
    // texto legível. Hoje só o chevron do NavGroup se enquadra; texto
    // novo abaixo do piso falha aqui com o valor no relatório.
    private static (int Total, List<string> Ofensores) FontSizeAbaixoDoMinimo(
        string? texto = null)
    {
        int total = 0;
        var ofensores = new List<string>();
        foreach (string linha in (texto ?? Tema()).Split('\n'))
        {
            foreach (Match m in Regex.Matches(linha, @"FontSize=""([0-9.]+)"""))
            {
                double valor = double.Parse(
                    m.Groups[1].Value, CultureInfo.InvariantCulture);
                if (valor >= 12)
                    continue;
                total++;
                if (!linha.Contains("Icons", StringComparison.Ordinal))
                    ofensores.Add(m.Value);
            }
        }
        return (total, ofensores);
    }

    [Fact]
    public void Tema_FontSizeDeTexto_NuncaAbaixoDoMinimo12()
    {
        var (_, ofensores) = FontSizeAbaixoDoMinimo();
        Assert.True(ofensores.Count == 0,
            "FontSize de texto abaixo de 12 no Theme.xaml: " +
            string.Join(", ", ofensores));
    }

    // Passo 2, parte 2: a guarda do piso deixa de vigiar só o arquivo
    // menor (Theme.xaml, 5 FontSize) e passa a vigiar onde o texto
    // realmente vive. Sem exceção de glifo fora do Theme: no
    // MainWindow.xaml nenhum FontSize abaixo de 12 é desenho de ícone
    // (varredura conferida no PR que saneou os 72 casos).
    [Theory]
    [InlineData("MainWindow.xaml")]
    [InlineData("OverlayWindow.xaml")]
    [InlineData("ToastWindow.xaml")]
    public void Janela_FontSizeDeTexto_NuncaAbaixoDoMinimo12(string arquivo)
    {
        string texto = File.ReadAllText(Path.Combine(Raiz, arquivo));
        var (_, ofensores) = FontSizeAbaixoDoMinimo(texto);
        Assert.True(ofensores.Count == 0,
            $"FontSize de texto abaixo de 12 em {arquivo}: " +
            string.Join(", ", ofensores));
    }

    [Fact]
    public void Janela_CorpoPadraoEh14()
    {
        // Corpo padrão da janela na escala da especificação (14px);
        // era 13px, o corpo efetivo que a revisão adversarial apontou.
        string texto = File.ReadAllText(Path.Combine(Raiz, "MainWindow.xaml"));
        Match raiz = Regex.Match(texto, "<Window[^>]*FontSize=\"([0-9.]+)\"",
            RegexOptions.Singleline);
        Assert.True(raiz.Success, "janela sem FontSize declarado");
        Assert.Equal("14", raiz.Groups[1].Value);
    }

    [Fact]
    public void Codigo_FontSize_NuncaAbaixoDoMinimo12()
    {
        // Texto gerado em código não passa por XAML nenhum: sem esta
        // varredura, os 4 casos saneados neste PR (Dash, Launcher e
        // xaml.cs) voltariam em silêncio com a CI verde.
        var ofensores = new List<string>();
        foreach (string arquivo in Directory.GetFiles(Raiz, "*.cs"))
        {
            string texto = File.ReadAllText(arquivo);
            foreach (Match m in Regex.Matches(texto, @"FontSize\s*=\s*([0-9.]+)"))
            {
                double valor = double.Parse(
                    m.Groups[1].Value, CultureInfo.InvariantCulture);
                if (valor < 12)
                    ofensores.Add($"{Path.GetFileName(arquivo)}: {m.Value}");
            }
        }
        Assert.True(ofensores.Count == 0,
            "FontSize abaixo de 12 no C#: " + string.Join(", ", ofensores));
    }

    [Fact]
    public void Tema_FontSizeAbaixoDoMinimo_NaoCresceAlemDoGlifoConhecido()
    {
        // Teto que só pode diminuir, no padrão das guardas da casa: o
        // único FontSize abaixo de 12 tolerado no tema é o glifo chevron
        // do NavGroup (fonte de ícones). Glifo novo abaixo do piso
        // precisa de justificativa registrada, não de silêncio.
        var (total, _) = FontSizeAbaixoDoMinimo();
        Assert.True(total <= 1,
            $"FontSize abaixo de 12 no Theme.xaml cresceu para {total} (teto 1)");
    }
}
