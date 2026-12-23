using System.Xml.Linq;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Refação da Biblioteca (spec executável PARTE B do batedor de
/// Portas/Biblioteca/Stress): nasce o cartão de detalhe vazio
/// LDetailEmpty (GlassCard) na coluna do detalhe, o LEmpty vira cartão
/// curto LEmptyCard sob a lista com régua de visibilidade de ponto
/// único em ApplyGameFilter (constante nomeada DefaultEmptyText), a
/// alternância de LGameList_Changed sai do LEmpty e o item da lista
/// ganha monograma determinístico (iniciais + degradê por FNV-1a).
/// EMENDA S9 (2026-12-21, especificacao-s9-biblioteca.md #19/#20/#23):
/// o cartão do vazio passa a ocupar a coluna (Padding 32, Stretch)
/// com título de herói e 1 primário — as asserções de desenho abaixo
/// acompanham o desenho novo; o restante da guarda não muda.
///
/// BLOQUEIO REGISTRADO: capas/arte oficial das lojas estão FORA por
/// decisão pendente de Gabriel (capas oficiais × monogramas). Esta PR
/// implementa só o caminho dos monogramas, que é o desenho da spec;
/// nenhuma capa é baixada ou buscada e nenhum gancho para capas é
/// deixado. Se Gabriel aprovar capas depois, a troca é futura.
/// </summary>
public sealed class BibliotecaRefacaoGuardTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2006/xaml";

    private const string TextoDetalheVazio =
        "Escolha um jogo na lista para ver desempenho, gráficos e programas auxiliares dele aqui.";

    private static XElement Pagina()
    {
        var janela = XDocument.Load(Path.Combine(Raiz, "MainWindow.xaml"));
        return janela.Descendants(Xaml + "Grid")
            .Single(e => e.Attribute(X + "Name")?.Value == "PageLauncher");
    }

    private static XElement Nomeado(XElement raiz, string nome) =>
        raiz.Descendants()
            .Single(e => e.Attribute(X + "Name")?.Value == nome);

    private static string Fonte(string rel) =>
        File.ReadAllText(Path.Combine(Raiz, rel)).Replace("\r\n", "\n");

    private static string Corpo(string fonte, string assinatura)
    {
        int i = fonte.IndexOf(assinatura, StringComparison.Ordinal);
        Assert.True(i >= 0, assinatura);
        int abre = fonte.IndexOf('{', i);
        int profundidade = 0;
        for (int j = abre; j < fonte.Length; j++)
        {
            if (fonte[j] == '{') profundidade++;
            else if (fonte[j] == '}' && --profundidade == 0)
                return fonte[abre..(j + 1)];
        }
        throw new InvalidOperationException(assinatura);
    }

    // ---------- B.1: cartão de detalhe vazio ----------

    [Fact]
    public void CartaoDetalheVazio_DesenhoDaSpec()
    {
        var pagina = Pagina();
        var cartao = Nomeado(pagina, "LDetailEmpty");
        Assert.Equal("Border", cartao.Name.LocalName);
        Assert.Equal("{StaticResource GlassCard}", (string?)cartao.Attribute("Style"));
        Assert.Equal("32", (string?)cartao.Attribute("Padding"));
        Assert.Equal("2", (string?)cartao.Attribute("Grid.Column"));
        Assert.Equal("Stretch", (string?)cartao.Attribute("VerticalAlignment"));
        Assert.Equal("Nenhum jogo selecionado",
            (string?)cartao.Attribute("AutomationProperties.Name"));
        // Nasce VISÍVEL (estado inicial da página é "nada selecionado"),
        // espelhando o LEmpty antigo: sem Visibility declarado ou Visible.
        string? vis = (string?)cartao.Attribute("Visibility");
        Assert.True(vis is null || vis == "Visible", vis);

        // Ladrilho 40×40 raio 10 com o degradê roxo da Biblioteca
        // (o mesmo do NavTileLauncher: #BF5AF2 → #8E2DE2).
        var ladrilho = cartao.Descendants(Xaml + "Border").Single();
        Assert.Equal("40", (string?)ladrilho.Attribute("Width"));
        Assert.Equal("40", (string?)ladrilho.Attribute("Height"));
        Assert.Equal("10", (string?)ladrilho.Attribute("CornerRadius"));
        var cores = ladrilho.Descendants(Xaml + "GradientStop")
            .Select(s => (string?)s.Attribute("Color")).ToList();
        Assert.Equal(new string?[] { "#BF5AF2", "#8E2DE2" }, cores);
        // Glifo do mockup (Biblioteca) em branco, 20px.
        var glifo = ladrilho.Descendants(Xaml + "Path").Single();
        Assert.Equal("White", (string?)glifo.Attribute("Stroke"));
        Assert.Equal("20", (string?)glifo.Attribute("Width"));

        // Título H2 e texto literal do §4.
        Assert.Contains(cartao.Descendants(Xaml + "TextBlock"),
            e => (string?)e.Attribute("Text") == "Nenhum jogo selecionado"
                 && (string?)e.Attribute("Style") == "{StaticResource H2}");
        Assert.Contains(cartao.Descendants(Xaml + "TextBlock"),
            e => (string?)e.Attribute("Text") == TextoDetalheVazio
                 && (string?)e.Attribute("Style") == "{StaticResource Sub}");
    }

    [Fact]
    public void Alternancia_SemJogoMostraCartao_ComJogoMostraDetalhe()
    {
        string fonte = Fonte("MainWindow.Launcher.cs");
        string corpo = Corpo(fonte, "private async void LGameList_Changed");
        Assert.Contains("LDetailEmpty.Visibility = Visibility.Visible", corpo);
        Assert.Contains("LDetailEmpty.Visibility = Visibility.Collapsed", corpo);
        Assert.Contains("LDetail.Visibility", corpo);
        // O LEmpty SAIU da alternância por completo (B.3): quem manda
        // nele agora é só a régua de ApplyGameFilter.
        Assert.DoesNotContain("LEmpty.Visibility", fonte);
    }

    // ---------- B.2: LEmpty como cartão curto da lista ----------

    [Fact]
    public void LEmpty_CartaoCurtoSobALista()
    {
        var pagina = Pagina();
        var cartao = Nomeado(pagina, "LEmptyCard");
        Assert.Equal("{StaticResource GlassCard}", (string?)cartao.Attribute("Style"));
        // MF-PELE-CONSUMO-ESPACOS: o respiro do cartao e o token
        // SpaceCard (14) consumido como Thickness nomeado.
        Assert.Equal("{StaticResource SpaceCardThickness}", (string?)cartao.Attribute("Padding"));
        Assert.Equal("3", (string?)cartao.Attribute("Grid.Row"));
        Assert.Equal("Collapsed", (string?)cartao.Attribute("Visibility"));
        // Nome e fiação do texto intactos dentro do cartão.
        var texto = Nomeado(cartao, "LEmpty");
        Assert.Equal("TextBlock", texto.Name.LocalName);
        // E ele não mora mais na coluna do detalhe.
        Assert.Null(texto.Attribute("Grid.Column"));
        Assert.Null(cartao.Attribute("Grid.Column"));
    }

    [Fact]
    public void ReguaDoCartao_PontoUnicoEConstanteNomeada()
    {
        string launcher = Fonte("MainWindow.Launcher.cs");
        string corpo = Corpo(launcher, "private void ApplyGameFilter()");
        Assert.Contains("LEmptyCard.Visibility", corpo);
        Assert.Contains("LauncherPresentation.DefaultEmptyText", corpo);
        string fora = launcher.Replace(corpo, "", StringComparison.Ordinal);
        Assert.DoesNotContain("LEmptyCard.Visibility", fora);

        string pres = Fonte("LauncherPresentation.cs");
        Assert.Contains("DefaultEmptyText", pres);
        string corpoTexto = Corpo(pres, "internal static string EmptyListText");
        Assert.Contains("return DefaultEmptyText", corpoTexto);
    }

    // ---------- B.4: monograma do item ----------

    [Fact]
    public void ItemDaLista_MonogramaLigado()
    {
        var pagina = Pagina();
        var lista = Nomeado(pagina, "LGameList");
        var modelo = lista.Descendants(Xaml + "DataTemplate").Single();
        // EMENDA S9: o modelo ganhou a hairline da lista em cartão
        // (#11) — o ladrilho é o Border do monograma, identificado
        // pelo fundo ligado, não mais o único Border do modelo.
        var ladrilho = modelo.Descendants(Xaml + "Border")
            .Single(b => (string?)b.Attribute("Background") == "{Binding MonogramBrush}");
        Assert.Equal("40", (string?)ladrilho.Attribute("Width"));
        Assert.Equal("40", (string?)ladrilho.Attribute("Height"));
        Assert.Equal("10", (string?)ladrilho.Attribute("CornerRadius"));
        Assert.Equal("{Binding MonogramBrush}", (string?)ladrilho.Attribute("Background"));
        Assert.Contains(modelo.Descendants(Xaml + "TextBlock"),
            e => (string?)e.Attribute("Text") == "{Binding Initials}");
        Assert.Contains(modelo.Descendants(Xaml + "TextBlock"),
            e => (string?)e.Attribute("Text") == "{Binding Name}");
        Assert.Contains(modelo.Descendants(Xaml + "TextBlock"),
            e => (string?)e.Attribute("Text") == "{Binding Subtitle}");
    }

    [Fact]
    public void Monograma_HashFnvNuncaGetHashCode()
    {
        string pres = Fonte("LauncherPresentation.cs");
        // FNV-1a 32 bits: base e primo nomeados no código.
        Assert.Contains("2166136261", pres);
        Assert.Contains("16777619", pres);
        // GetHashCode() de string é randomizado por processo no .NET:
        // o mesmo jogo mudaria de cor a cada abertura. Proibido aqui.
        Assert.DoesNotContain("GetHashCode()", pres);
        string jogos = Fonte("GameLibrary.cs");
        Assert.DoesNotContain("GetHashCode()", jogos);
        // LibGame expõe as duas propriedades calculadas do monograma.
        Assert.Contains("Initials => LauncherPresentation.Initials(Name)", jogos);
        Assert.Contains("MonogramBrush => LauncherPresentation.MonogramBrush(Name)", jogos);
    }

    [Fact]
    public void CapasOficiais_ForaSemGancho()
    {
        // Decisão capas × monogramas pendente de Gabriel: nenhum
        // caminho de capa/arte entra nesta PR.
        string pres = Fonte("LauncherPresentation.cs");
        Assert.DoesNotContain("Cover", pres);
        string jogos = Fonte("GameLibrary.cs");
        Assert.DoesNotContain("Cover", jogos);
    }
}
