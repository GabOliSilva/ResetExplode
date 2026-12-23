using System.Xml.Linq;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Frente MF-RODIZIO-LINHA-BOTAO (rodízio de 2026-12-22): no print
/// da Visão geral, uma linha clara de ~1px cruzava o botão primário
/// "Elevar e ler os sensores" na altura do topo do texto/ícone e
/// seguia tênue pelo cartão. Causa lida no Theme.xaml: o filete
/// especular branco .35 dos modelos PrimaryButton e DashHeroPrimary
/// vivia DENTRO da grade do conteúdo da borda "b" — com o Padding
/// do botão, ele alinhava ao topo da área de conteúdo (topo do
/// texto), não ao topo do botão. Guarda estrutural: nos dois
/// modelos, o filete nomeado é IRMÃO da borda "b" na grade externa
/// do modelo (padrão do CardFrame), no topo, e nenhum filete
/// #59FFFFFF resta dentro da borda "b".
/// </summary>
public sealed class ButtonSpecularGuardTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2006/xaml";

    private static XElement Modelo(string chave)
    {
        var doc = XDocument.Load(Path.Combine(Raiz, "Theme.xaml"));
        var estilo = doc.Descendants(Xaml + "Style")
            .Single(e => e.Attribute(X + "Key")?.Value == chave);
        return estilo.Descendants(Xaml + "ControlTemplate").Single();
    }

    private static XElement GradeExterna(string chave) =>
        Modelo(chave).Element(Xaml + "Grid")!;

    private static XElement? FilhoNomeado(XElement grade, string nome) =>
        grade.Elements().FirstOrDefault(e => e.Attribute(X + "Name")?.Value == nome);

    [Theory]
    [InlineData("PrimaryButton")]
    [InlineData("DashHeroPrimary")]
    public void Filete_EhIrmaoDaBorda_NoTopoDoBotao(string chave)
    {
        var grade = GradeExterna(chave);
        var filete = FilhoNomeado(grade, "filete");
        Assert.NotNull(filete);
        Assert.Equal("Border", filete!.Name.LocalName);
        Assert.Equal("Top", (string?)filete.Attribute("VerticalAlignment"));
        Assert.Equal("1", (string?)filete.Attribute("Height"));
        Assert.Equal("#59FFFFFF", (string?)filete.Attribute("Background"));
        // Irmão da borda do conteúdo e da sombra, na mesma grade.
        Assert.NotNull(FilhoNomeado(grade, "b"));
        Assert.NotNull(FilhoNomeado(grade, "sombra"));
    }

    [Theory]
    [InlineData("PrimaryButton")]
    [InlineData("DashHeroPrimary")]
    public void Filete_NaoViveMaisDentroDaBordaDoConteudo(string chave)
    {
        var grade = GradeExterna(chave);
        var borda = FilhoNomeado(grade, "b")!;
        bool temFileteDentro = borda.Descendants()
            .Any(e => (string?)e.Attribute("Background") == "#59FFFFFF"
                   || (string?)e.Attribute("BorderBrush") == "#59FFFFFF");
        Assert.False(temFileteDentro,
            $"{chave}: filete especular dentro da borda 'b' volta a cruzar o botão no topo do texto");
    }

    [Theory]
    [InlineData("PrimaryButton")]
    [InlineData("DashHeroPrimary")]
    public void Filete_AcompanhaOsEstadosDoBotao(string chave)
    {
        var modelo = Modelo(chave);
        var setters = modelo.Descendants(Xaml + "Setter")
            .Where(s => s.Attribute("TargetName")?.Value == "filete")
            .Select(s => ((string?)s.Attribute("Property"), (string?)s.Attribute("Value")))
            .ToList();
        // Sobre o mouse e pressionado acompanham a opacidade da
        // borda; desabilitado, o filete some com a sombra.
        Assert.Contains(("Opacity", "0.85"), setters);
        Assert.Contains(("Opacity", "0.7"), setters);
        Assert.Contains(("Visibility", "Collapsed"), setters);
    }
}
