using System.Text;
using System.Xml.Linq;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Fundação tipográfica da repaginação "Azul Sinal" (direção de arte
/// aprovada por Gabriel em 2026-12-18, files/design-elite/01-direcao-de-arte.md
/// §4): três famílias SIL OFL 1.1 embutidas — Sora (títulos), Inter (texto) e
/// JetBrains Mono (números tabulares) — para o app ter a mesma cara em
/// qualquer PC, sem depender de fonte instalada e sem custo.
/// Sem esta guarda, um arquivo de fonte trocado, um peso errado ou um
/// recurso removido do csproj passariam em silêncio.
/// </summary>
public sealed class TypographyFoundationTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static Dictionary<string, string> FontFamiliesDoTema()
    {
        XDocument theme = XDocument.Load(Path.Combine(Raiz, "Theme.xaml"));
        XNamespace xaml = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
        XNamespace x = "http://schemas.microsoft.com/winfx/2006/xaml";
        return theme.Descendants(xaml + "FontFamily")
            .Where(e => e.Attribute(x + "Key")?.Value is string)
            .ToDictionary(
                e => e.Attribute(x + "Key")!.Value,
                e => e.Value.Trim());
    }

    [Fact]
    public void RecursosDeFonte_ApontamParaAsFamiliasAprovadasComReserva()
    {
        var fonts = FontFamiliesDoTema();
        Assert.Contains("#Sora", fonts["Display"]);
        Assert.Contains("Segoe UI", fonts["Display"]);       // reserva se o recurso falhar
        Assert.Contains("#Inter", fonts["Text"]);
        Assert.Contains("Segoe UI", fonts["Text"]);
        Assert.Contains("#JetBrains Mono", fonts["Mono"]);
        Assert.Contains("Cascadia Mono", fonts["Mono"]);     // reserva do mono
        Assert.Contains("Consolas", fonts["Mono"]);
    }

    [Fact]
    public void Titulos_UsamAFonteDeTitulos()
    {
        // Frente 0 da Onda Excelência Visual (fila D4 §4.1, 2026-12-21)
        // supersede este ponto da fundação Azul Sinal: o H1 passa à
        // família do CORPO (Text/Inter) — título de página na mesma
        // família do texto, 28/700 pela guarda Frente0FundacaoTests.
        // O H2 segue na Display (a spec só fixa a família do H1;
        // divergência D-A declarada no corpo da PR da Frente 0).
        // A forma da guarda não afrouxa: segue igualdade exata por
        // estilo, agora com o valor vigente de cada um.
        XDocument theme = XDocument.Load(Path.Combine(Raiz, "Theme.xaml"));
        XNamespace xaml = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
        XNamespace x = "http://schemas.microsoft.com/winfx/2006/xaml";
        (string Estilo, string Fonte)[] esperado =
        {
            ("H1", "{StaticResource Text}"),
            ("H2", "{StaticResource Display}"),
        };
        foreach (var (estilo, fonte) in esperado)
        {
            var style = theme.Descendants(xaml + "Style")
                .Single(e => e.Attribute(x + "Key")?.Value == estilo);
            var setter = style.Elements(xaml + "Setter")
                .SingleOrDefault(e => e.Attribute("Property")?.Value == "FontFamily");
            Assert.NotNull(setter);
            Assert.Equal(fonte, setter!.Attribute("Value")?.Value);
        }
    }

    [Theory]
    [InlineData("Sora-SemiBold.ttf", "Sora", 600)]
    [InlineData("Sora-Bold.ttf", "Sora", 700)]
    [InlineData("Inter-Regular.ttf", "Inter", 400)]
    [InlineData("Inter-Medium.ttf", "Inter", 500)]
    [InlineData("Inter-SemiBold.ttf", "Inter", 600)]
    [InlineData("JetBrainsMono-Medium.ttf", "JetBrains Mono", 500)]
    [InlineData("JetBrainsMono-SemiBold.ttf", "JetBrains Mono", 600)]
    public void ArquivoDeFonte_EhAFamiliaEOPesoEsperados(string arquivo, string familia, int peso)
    {
        string caminho = Path.Combine(Raiz, "Fonts", arquivo);
        Assert.True(File.Exists(caminho), arquivo);
        byte[] b = File.ReadAllBytes(caminho);
        Assert.True(b.Length > 10_000, arquivo + " truncado?");

        // Diretório de tabelas TTF: tag -> offset.
        var tabelas = new Dictionary<string, int>();
        int num = U16(b, 4);
        for (int i = 0; i < num; i++)
        {
            int rec = 12 + i * 16;
            string tag = Encoding.ASCII.GetString(b, rec, 4);
            tabelas[tag] = (int)U32(b, rec + 8);
        }

        // OS/2: usWeightClass no deslocamento 4 da tabela.
        Assert.True(tabelas.TryGetValue("OS/2", out int os2), arquivo + " sem OS/2");
        Assert.Equal(peso, U16(b, os2 + 4));

        // name: família tipográfica (ID 16) ou família (ID 1).
        Assert.True(tabelas.TryGetValue("name", out int nome), arquivo + " sem name");
        string? tipografica = Nome(b, nome, 16);
        string? simples = Nome(b, nome, 1);
        Assert.Equal(familia, tipografica ?? simples);
    }

    [Fact]
    public void Projeto_EmbuteAsFontesEAsLicencasEstaoNoRepositorio()
    {
        string csproj = File.ReadAllText(Path.Combine(Raiz, "ResetExplode.csproj"));
        Assert.Contains("Fonts\\*.ttf", csproj);
        foreach (string licenca in new[] { "Sora-OFL.txt", "Inter-OFL.txt", "JetBrainsMono-OFL.txt" })
        {
            string caminho = Path.Combine(Raiz, "Fonts", licenca);
            Assert.True(File.Exists(caminho), licenca);
            Assert.Contains("SIL Open Font License", File.ReadAllText(caminho));
        }
    }

    private static int U16(byte[] b, int o) => (b[o] << 8) | b[o + 1];

    private static uint U32(byte[] b, int o) =>
        (uint)((b[o] << 24) | (b[o + 1] << 16) | (b[o + 2] << 8) | b[o + 3]);

    private static string? Nome(byte[] b, int tabela, int id)
    {
        int count = U16(b, tabela + 2);
        int storage = U16(b, tabela + 4);
        string? achado = null;
        for (int i = 0; i < count; i++)
        {
            int rec = tabela + 6 + i * 12;
            int platform = U16(b, rec);
            if (platform is not (0 or 3)) continue; // UTF-16BE
            if (U16(b, rec + 6) != id) continue;
            int len = U16(b, rec + 8);
            int off = U16(b, rec + 10);
            achado = Encoding.BigEndianUnicode.GetString(b, tabela + storage + off, len);
        }
        return achado;
    }
}
