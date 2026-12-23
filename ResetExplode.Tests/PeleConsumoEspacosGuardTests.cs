using System.Text.RegularExpressions;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// MF-PELE-CONSUMO-ESPACOS (filha da MF-PELE-CONSUMO-TOKENS,
/// reanalise fina de 2026-12-23): os respiros de pagina SpaceCard
/// (14) e SpaceRow (18) existiam so como sys:Double no Theme.xaml —
/// e sys:Double NAO converte para Thickness em XAML, entao nenhum
/// Margin/Padding podia consumir o token. Esta frente declara o
/// Thickness uniforme nomeado por uso de cada respiro
/// (SpaceCardThickness / SpaceRowThickness, mesmo valor, nenhum
/// pixel muda) e consome os dois nos unicos Margin/Padding
/// uniformes de mesmo valor da raiz: o Padding do cartao vazio da
/// biblioteca (14, MainWindow.xaml) e o Padding do cartao da
/// MyHomePage (18). Margin/Padding compostos (ex.: "18,9",
/// "0,14,0,0") NAO sao uniformes e ficam fora: trocar um componente
/// solto por recurso nao e possivel em atributo e nao e o que esta
/// frente promete.
/// A guarda trava o consumo:
/// 1) nenhum Margin/Padding uniforme literal 14 ou 18 resta em
///    nenhum *.xaml da raiz, nem atributo nem Value de Setter;
/// 2) cada Thickness nomeado tem ao menos um consumo como recurso;
/// 3) o Theme.xaml declara os dois Thickness com o valor exato,
///    DEPOIS das declaracoes sys:Double (nenhuma referencia para
///    frente — a classe do P0 da Energia nao se repete).
/// </summary>
public sealed class PeleConsumoEspacosGuardTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static readonly Regex AtributoLiteral = new(
        @"\b(?:Margin|Padding)\s*=\s*""(14|18)""", RegexOptions.Compiled);

    private static readonly Regex SetterLiteral = new(
        @"Property\s*=\s*""(?:Margin|Padding)""\s+Value\s*=\s*""(14|18)""",
        RegexOptions.Compiled);

    private static IEnumerable<string> TextosXaml()
    {
        foreach (string arquivo in Directory.EnumerateFiles(Raiz, "*.xaml"))
            yield return File.ReadAllText(arquivo);
    }

    [Fact]
    public void NenhumRespiroDePaginaUniformeLiteralResta()
    {
        var ofensas = new List<string>();
        foreach (string arquivo in Directory.EnumerateFiles(Raiz, "*.xaml"))
        {
            string nome = Path.GetFileName(arquivo);
            string texto = File.ReadAllText(arquivo);
            foreach (Match m in AtributoLiteral.Matches(texto))
                ofensas.Add(nome + ": atributo " + m.Value);
            foreach (Match m in SetterLiteral.Matches(texto))
                ofensas.Add(nome + ": setter " + m.Value);
        }
        Assert.True(ofensas.Count == 0,
            "respiro de pagina uniforme literal fora do recurso Thickness: "
            + string.Join(" | ", ofensas.Take(20)));
    }

    [Fact]
    public void CadaThicknessDeRespiro_TemConsumoComoRecurso()
    {
        string tudo = string.Join("\n", TextosXaml());
        Assert.Contains("{StaticResource SpaceCardThickness}", tudo);
        Assert.Contains("{StaticResource SpaceRowThickness}", tudo);
    }

    [Fact]
    public void ThemeDeclaraThickness_DepoisDosDoublesComValorExato()
    {
        string tema = File.ReadAllText(Path.Combine(Raiz, "Theme.xaml"));
        Assert.Contains(
            "<Thickness x:Key=\"SpaceCardThickness\">14</Thickness>", tema);
        Assert.Contains(
            "<Thickness x:Key=\"SpaceRowThickness\">18</Thickness>", tema);
        int doubles = tema.IndexOf(
            "<sys:Double x:Key=\"SpaceRow\">", StringComparison.Ordinal);
        int thickness = tema.IndexOf(
            "<Thickness x:Key=\"SpaceCardThickness\">", StringComparison.Ordinal);
        Assert.True(doubles >= 0 && thickness > doubles,
            "Thickness de respiro deve nascer depois dos sys:Double Space*");
    }
}
