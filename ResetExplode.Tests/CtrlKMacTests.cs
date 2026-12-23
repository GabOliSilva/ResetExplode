using System.Xml.Linq;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Paleta Ctrl+K na pele Mac (composição aprovada por Gabriel em
/// 2026-12-19 18:20, pele congelada às 19:03 —
/// files/design-do-zero/mockups-mac-verdadeiro/ctrlk-mac.html):
/// véu sobre o conteúdo, vidro quente flutuante de 680 com filete de
/// luz, itens com o ladrilho colorido e o glifo do destino (os mesmos
/// da lateral da casca), caminho do grupo à direita, selecionado em
/// azul suave com barra de acento e rodapé com o destino selecionado
/// e as teclas em chips de vidro. O comportamento é o de sempre —
/// PageSearch (GAB-5) e o fechamento por foco (C-31) intocados; o que
/// estas guardas vigiam é a pele, e cada uma nasce vermelha na main
/// anterior a esta frente (painel de 560 em GlassFloating, item só
/// com o título, sem véu, sem chips, sem tokens novos).
/// </summary>
public sealed class CtrlKMacTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static readonly XNamespace Xaml =
        "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace X =
        "http://schemas.microsoft.com/winfx/2006/xaml";

    private static XDocument Janela() =>
        XDocument.Load(Path.Combine(Raiz, "MainWindow.xaml"));

    private static string TemaTexto() =>
        File.ReadAllText(Path.Combine(Raiz, "Theme.xaml"));

    private static string Codigo(string arquivo) =>
        File.ReadAllText(Path.Combine(Raiz, arquivo));

    private static XElement PorNome(XContainer raiz, string nome) =>
        raiz.Descendants()
            .Single(e => e.Attribute(X + "Name")?.Value == nome);

    private static string BlocoDoEstilo(string tema, string marcador)
    {
        int inicio = tema.IndexOf(marcador, StringComparison.Ordinal);
        Assert.True(inicio >= 0, $"estilo não encontrado: {marcador}");
        int fim = tema.IndexOf("</Style>", inicio, StringComparison.Ordinal);
        Assert.True(fim > inicio, $"fecho do estilo não encontrado: {marcador}");
        return tema[inicio..fim];
    }

    [Fact]
    public void Catalogo_TodoDestinoTemGlifoLadrilhoEGrupo()
    {
        // O caminho do item é o grupo real da lateral; Visão geral e
        // Ajustes moram no topo, sem grupo — caminho vazio, sem grupo
        // inventado para casar com o desenho.
        var grupos = new Dictionary<string, string>
        {
            ["NavDash"] = "",
            ["NavSettings"] = "",
            ["NavMyHome"] = "Meu PC",
            ["NavSystem"] = "Meu PC",
            ["NavSensors"] = "Meu PC",
            ["NavComponents"] = "Meu PC",
            ["NavEnergy"] = "Meu PC",
            ["NavLauncher"] = "Jogos",
            ["NavGames"] = "Jogos",
            ["NavOverlay"] = "Jogos",
            ["NavBench"] = "Desempenho",
            ["NavStress"] = "Desempenho",
            ["NavOc"] = "Desempenho",
            ["NavOptimize"] = "Desempenho",
            ["NavStartup"] = "Desempenho",
            ["NavReport"] = "Cuidados",
            ["NavHistory"] = "Cuidados",
            ["NavDriver"] = "Cuidados",
            ["NavApps"] = "Cuidados",
            ["NavInteg"] = "Avançado",
            ["NavMakerPorts"] = "Avançado",
        };
        Assert.Equal(21, PageSearch.Catalog.Count);
        foreach (PageSearchEntry entry in PageSearch.Catalog)
        {
            // Emenda MF-MYHOME-LIGACAO (declarada): destino Lucide
            // (hoje so o NavMyHome) nao tem caractere de fonte — o
            // glifo dele e a geometria LucideHouseGeometry, vigiada
            // na guarda da paleta abaixo. Os demais seguem a regra
            // original: 1 caractere na area privada de icones.
            if (entry.IsLucide)
            {
                Assert.Equal("", entry.Glyph);
            }
            else
            {
                Assert.True(entry.Glyph.Length == 1,
                    $"{entry.NavName}: glifo ausente ou inválido");
                char glifo = entry.Glyph[0];
                Assert.True(glifo >= '\uE000' && glifo <= '\uF8FF',
                    $"{entry.NavName}: glifo fora da área privada de ícones");
            }
            Assert.StartsWith("NavTile", entry.TileStyleKey);
            Assert.Equal(grupos[entry.NavName], entry.GroupLabel);
        }
    }

    [Fact]
    public void Paleta_GlifoELadrilhoSaoOsMesmosDaLateral()
    {
        // A paleta não ganha identidade própria: glifo e cor de cada
        // destino são os da casca. Se um dos lados mudar sem o outro,
        // esta guarda é quem acusa.
        var janela = Janela();
        var itens = janela.Descendants(Xaml + "RadioButton")
            .Where(e => e.Attribute("Style")?.Value.Contains("NavItem") == true)
            .ToList();
        Assert.Equal(21, itens.Count);
        foreach (XElement item in itens)
        {
            string nav = item.Attribute(X + "Name")!.Value;
            PageSearchEntry entry = PageSearch.Catalog.Single(e => e.NavName == nav);
            XElement ladrilho = item.Descendants(Xaml + "Border").Single(b =>
                b.Attribute("Style")?.Value.Contains("NavTile") == true);
            string estilo = ladrilho.Attribute("Style")!.Value;
            string chave = estilo.Replace("{StaticResource ", "").Replace("}", "");
            Assert.Equal(chave, entry.TileStyleKey);
            if (entry.IsLucide)
            {
                // Emenda MF-MYHOME-LIGACAO (declarada): o ladrilho do
                // destino Lucide desenha a geometria dele em Path,
                // nao um TextBlock de fonte.
                string path = ladrilho.Descendants(Xaml + "Path")
                    .Single().Attribute("Data")!.Value;
                Assert.Contains("LucideHouseGeometry", path);
                continue;
            }
            string glifo = ladrilho.Descendants(Xaml + "TextBlock")
                .Single().Attribute("Text")!.Value;
            Assert.Equal(glifo, entry.Glyph);
        }
    }

    [Fact]
    public void Painel_EhVidroQuenteDe680ComFileteDeLuz()
    {
        var painel = PorNome(Janela(), "PageSearchPanel");
        Assert.Contains("GlassWarm", painel.Attribute("Background")?.Value ?? "");
        Assert.Contains("GlassEdge", painel.Attribute("BorderBrush")?.Value ?? "");
        Assert.Equal("680", painel.Attribute("Width")?.Value);
        // O filete de luz especular no topo, como na lateral.
        Assert.Contains(painel.Descendants(Xaml + "Border"),
            b => (b.Attribute("Background")?.Value.Contains("GlassSpecular") ?? false)
                 && b.Attribute("Height")?.Value == "1");
        // A região ao vivo do status segue dentro do painel: é o
        // canal do leitor de tela (contagem + selecionada).
        Assert.Contains("PageSearchStatus", painel.ToString());
    }

    [Fact]
    public void Veu_CobreLateralEConteudoSemRoubarClique()
    {
        var veu = PorNome(Janela(), "PageSearchVeil");
        Assert.Contains("Veil", veu.Attribute("Background")?.Value ?? "");
        Assert.Equal("2", veu.Attribute("Grid.ColumnSpan")?.Value);
        Assert.Equal("Collapsed", veu.Attribute("Visibility")?.Value);
        // Sem hit test: o clique chega ao conteúdo e o fechamento
        // continua sendo o de sempre, por perda de foco (C-31).
        Assert.Equal("False", veu.Attribute("IsHitTestVisible")?.Value);
    }

    [Fact]
    public void Itens_TemLadrilhoGlifoECaminhoDoGrupo()
    {
        var painel = PorNome(Janela(), "PageSearchPanel");
        string texto = painel.ToString();
        Assert.Contains(
            "{Binding TileStyleKey, Converter={StaticResource PaletteTileStyle}}", texto);
        Assert.Contains("{Binding Glyph}", texto);
        Assert.Contains("{Binding GroupLabel}", texto);
        Assert.Contains("{Binding Title}", texto);
        // O grupo único da lista, como no desenho.
        Assert.Contains(painel.Descendants(Xaml + "TextBlock"),
            t => t.Attribute("Text")?.Value == "PÁGINAS");
    }

    [Fact]
    public void Rodape_TemDestinoSelecionadoEChipsDeTecla()
    {
        var painel = PorNome(Janela(), "PageSearchPanel");
        Assert.Contains("PageSearchOpenHint", painel.ToString());
        var nome = PorNome(painel, "PageSearchOpenName");
        Assert.Equal("Run", nome.Name.LocalName);
        string texto = painel.ToString();
        foreach (string trecho in new[]
                 { "Abrir ", " — Enter", "↑↓", "navegar", "Enter", "abrir", "Esc", "fechar" })
            Assert.Contains(trecho, texto);
    }

    [Fact]
    public void Selecionado_EhAzulSuaveComBarraDeAcento()
    {
        string tema = TemaTexto();
        Assert.Contains("x:Key=\"AccentSoft\"", tema);
        Assert.Contains("x:Key=\"Veil\"", tema);
        Assert.Contains("x:Key=\"PaletteTileStyle\"", tema);
        string item = BlocoDoEstilo(tema, "x:Key=\"SearchItem\"");
        Assert.Contains("AccentSoft", item);
        Assert.Contains("x:Name=\"accentEdge\"", item);
        Assert.Contains(
            "TargetName=\"accentEdge\" Property=\"Visibility\" Value=\"Visible\"", item);
        // O anel de foco do item não sai na troca de pele.
        Assert.Contains("FocusRing", item);
    }

    [Fact]
    public void Tema_TokensDaPaletaTemValoresDaPele()
    {
        var paleta = ThemeManager.Palette
            .Where(p => p.Key is string)
            .ToDictionary(p => (string)p.Key);
        Assert.Equal("#295EA8FF", paleta["AccentSoft"].Dark, ignoreCase: true);
        Assert.Equal("#6B08080C", paleta["Veil"].Dark, ignoreCase: true);
    }

    [Fact]
    public void Codigo_PainelEVeuAbremEFechamJuntos()
    {
        string busca = Codigo("MainWindow.Search.cs");
        Assert.Contains("SetSearchPanelOpen", busca);
        Assert.Contains("PageSearchVeil", busca);
        Assert.Contains("UpdateSearchOpenHint", busca);
        // Nenhum caminho mexe na visibilidade do painel fora do
        // ajudante: véu órfão (aceso com o painel fechado) nasce de
        // atribuição direta esquecida num dos fechamentos.
        Assert.Equal(1, busca.Split("PageSearchPanel.Visibility =").Length - 1);
    }
}
