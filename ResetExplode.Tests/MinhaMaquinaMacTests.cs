using System.Xml.Linq;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Recomposição de Minha máquina na pele Mac (composição aprovada —
/// files/design-do-zero/mockups/08-minha-maquina.html e o mapa de
/// recomposição 05, §2.2/§2.5 — sobre a fundação da pele congelada
/// por Gabriel em 2026-12-19 19:03): cabeçalho com o eyebrow do
/// grupo MEU PC, a ficha da máquina como cartão-herói no grafite
/// quente que a fundação já lhe dá, e os Detalhes do sistema sem a
/// caixa fixa de 540 px nem a rolagem interna — categorias e
/// detalhes crescem com a página, numa rolagem só (inventário da
/// onda, item 3.2/B2). O cartão de unidade converge com o resto da
/// casa: fundo e borda dinâmicos (acompanham a troca de tema) e o
/// percentual do anel no degrau técnico de 14 px. A fiação é a de
/// sempre: mesmos nomes, mesmos handlers, mesmos bindings, mesma
/// coleta — a visibilidade das unidades segue dirigida pela
/// categoria em InfoCategories_Changed e o formato (gabinete,
/// notebook ou não confirmado) segue dito na ficha, nas três
/// variantes de texto de sempre. Cada guarda de composição aqui
/// nasce vermelha na main anterior a esta frente; as de preservação
/// nascem verdes e não podem ficar vermelhas.
/// </summary>
public sealed class MinhaMaquinaMacTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2006/xaml";

    private static XDocument Janela() =>
        XDocument.Load(Path.Combine(Raiz, "MainWindow.xaml"));

    private static XElement Pagina(XDocument janela) =>
        janela.Descendants(Xaml + "ScrollViewer")
            .Single(e => e.Attribute(X + "Name")?.Value == "PageSystem");

    private static XElement PorNome(XElement raiz, string nome) =>
        raiz.Descendants()
            .Single(e => e.Attribute(X + "Name")?.Value == nome);

    [Fact]
    public void Cabecalho_TemEyebrowDoGrupoTituloESubtitulo()
    {
        var pagina = Pagina(Janela());
        var textos = pagina.Descendants(Xaml + "TextBlock").ToList();
        Assert.Contains(textos, e =>
            e.Attribute("Text")?.Value == "MEU PC" &&
            (e.Attribute("Style")?.Value.Contains("Eyebrow") ?? false));
        var titulo = textos.Single(e => e.Attribute("Text")?.Value == "Minha máquina");
        Assert.Contains("H1", titulo.Attribute("Style")?.Value ?? "");
        // O subtítulo vivo da leitura continua no cabeçalho.
        PorNome(pagina, "SystemSub");
    }

    [Fact]
    public void Detalhes_SemAlturaFixaNemRolagemInterna_UmaRolagemSo()
    {
        var pagina = Pagina(Janela());
        // A raiz da página é o ScrollViewer dela; rolagem interna no
        // painel de detalhes é a aninhada que a composição nova
        // remove (inventário da onda, item 3.2/B2).
        Assert.Empty(pagina.Descendants(Xaml + "ScrollViewer"));
        // E some a caixa fixa de 540 px que cortava em janela baixa
        // e sobrava vazia em janela alta.
        Assert.False(pagina.Descendants()
                .Any(e => e.Attribute("Height")?.Value == "540"),
            "altura fixa de 540 px ainda presente na página");
        var grade = pagina.Descendants(Xaml + "Grid")
            .Single(g => g.Descendants()
                .Any(e => e.Attribute(X + "Name")?.Value == "InfoCategories"));
        Assert.Null(grade.Attribute("Height"));
    }

    [Fact]
    public void Detalhes_CartaoNomeadoConcentraOsDetalhes()
    {
        var pagina = Pagina(Janela());
        var cartao = PorNome(pagina, "SysDetailsCard");
        // Camada de sofisticação (rodízio de 2026-12-23): o cartão
        // nomeado dos detalhes é um dos cartões principais da
        // página e virou o cartão ELEVADO (ContentControl no
        // ElevatedCardFrame) — o fato vigiado é o cartão nomeado
        // concentrar os detalhes, não o tipo do elemento.
        Assert.Equal("ContentControl", cartao.Name.LocalName);
        Assert.Contains("ElevatedCardFrame", cartao.Attribute("Style")?.Value ?? "");
        // Título, estado vazio, unidades e a lista de detalhes moram
        // dentro do cartão, sem rolagem própria.
        foreach (string nome in new[]
                 { "InfoTitle", "InfoEmpty", "DrivesPanel", "InfoDetails" })
            PorNome(cartao, nome);
        Assert.Empty(cartao.Descendants(Xaml + "ScrollViewer"));
    }

    [Fact]
    public void Unidades_CartaoSegueOTemaEPercentualNoDegrauTecnico()
    {
        var pagina = Pagina(Janela());
        var unidades = PorNome(pagina, "DriveCards");
        // O cartão de unidade era o único das três páginas de
        // máquina com fundo por StaticResource: não acompanhava a
        // troca de tema em tempo de execução (sobras, item 14).
        var cartao = unidades.Descendants(Xaml + "Border").Single();
        Assert.Contains("DynamicResource GlassSurface2",
            cartao.Attribute("Background")?.Value ?? "");
        Assert.Contains("DynamicResource GlassLine",
            cartao.Attribute("BorderBrush")?.Value ?? "");
        // O percentual do anel é a leitura em destaque do cartão:
        // 20 px em mono (ficha 2 §1.1 da Onda Excelência Visual;
        // antes, 14 herdado do degrau técnico da recomposição Mac).
        var percentual = unidades.Descendants(Xaml + "TextBlock")
            .Single(e => e.Attribute("Text")?.Value == "{Binding UsedPercent}");
        Assert.Equal("20", percentual.Attribute("FontSize")?.Value);
        Assert.Contains("Mono",
            percentual.Attribute("FontFamily")?.Value ?? "");
    }

    [Fact]
    public void Ficha_CartaoHeroiNoGrafiteQuenteDaFundacao()
    {
        var pagina = Pagina(Janela());
        // A ficha segue o cartão-herói da casa: GlassCard, que a
        // fundação da pele Mac (#1213) assenta no grafite quente
        // (CardWarm, raio de cartão) — nada de cartão fosco de volta.
        var ficha = PorNome(pagina, "NotebookCard");
        Assert.Contains("GlassCard", ficha.Attribute("Style")?.Value ?? "");
        Assert.DoesNotContain("CardBorder", pagina.ToString());
    }

    [Fact]
    public void NomesCongeladosDaPagina_ExistemUmaUnicaVez()
    {
        var pagina = Pagina(Janela());
        foreach (string nome in new[]
                 {
                     "SystemSub", "BtnReport", "BtnNotebookRefresh",
                     "NotebookStatus", "NotebookCard", "NotebookModel",
                     "NotebookKindText", "NotebookConfig", "NotebookHeadline",
                     "NotebookCapacitiesPanel", "NotebookCapacities",
                     "NotebookLimitsPanel", "NotebookLimits",
                     "NotebookMeasurementsPanel", "NotebookMeasurements",
                     "NotebookUsbPanel", "NotebookUsb", "NotebookUsbEmpty",
                     "BtnNotebookCopy", "BtnNotebookPng",
                     "NotebookStoresPanel", "BtnStore0", "BtnStore1",
                     "BtnStore2", "BtnStore3", "NotebookNoModelText",
                     "InfoCategories", "InfoTitle", "InfoEmpty",
                     "DrivesPanel", "DrivesSummary", "DriveCards",
                     "InfoDetails",
                 })
        {
            int vezes = pagina.Descendants()
                .Count(e => e.Attribute(X + "Name")?.Value == nome);
            Assert.True(vezes == 1, $"{nome}: {vezes} ocorrências na página");
        }
    }

    [Fact]
    public void CoberturaN2_NenhumBotaoSemEstilo()
    {
        var pagina = Pagina(Janela());
        // Botão sem Style na página: nenhum (era a origem dos
        // cartões brancos dos prints de 2026-12-19).
        var botoesSemEstilo = pagina.Descendants(Xaml + "Button")
            .Where(e => e.Attribute("Style") is null)
            .ToList();
        Assert.True(botoesSemEstilo.Count == 0,
            "botão sem Style na PageSystem");
    }

    [Fact]
    public void OrdemDaPagina_FichaAntesDosDetalhes()
    {
        // Estrutura aprovada da fusão: a ficha da máquina primeiro e
        // os detalhes do sistema abaixo, na mesma página.
        string texto = Pagina(Janela()).ToString();
        int ficha = texto.IndexOf("x:Name=\"NotebookCard\"", StringComparison.Ordinal);
        int detalhes = texto.IndexOf("x:Name=\"InfoCategories\"", StringComparison.Ordinal);
        Assert.True(ficha >= 0 && detalhes > ficha,
            "ficha da máquina e detalhes do sistema na mesma página, ficha primeiro");
    }
}
