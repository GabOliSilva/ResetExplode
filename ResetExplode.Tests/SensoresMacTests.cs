using System.Xml.Linq;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Recomposição de Sensores na pele Mac (desenho aprovado —
/// files/design-do-zero/mockups/08-minha-maquina.html, grade de
/// mini-cartões de sensor — sobre a fundação da pele congelada por
/// Gabriel em 2026-12-19 19:03): cabeçalho com eyebrow do grupo,
/// leituras agrupadas por peça (hardware) em mini-cartões no grafite
/// quente com valor grande em mono, e a ausência honesta em palavra
/// (pílula SEM LEITURA quando o valor é o "—" da casa — nunca zero
/// nem valor congelado). Sai o DataGrid legado (sobras da onda
/// Interface do Zero, itens 3.1/3.13 do relatório 03). A fiação é a
/// de sempre: mesmos nomes, mesmos handlers, mesma vista agrupada;
/// o cartão de gravação de sessão fica byte a byte, só com o status
/// no piso de fonte. A faixa de estado e o mini-gráfico NÃO entram:
/// a escolha entre eles é decisão pendente de Gabriel, e o modelo da
/// linha (SensorRow) não expõe estado por leitura — pílula de
/// ok/atenção por linha inventaria uma segunda régua de limiar fora
/// das regras de alerta da casa. Cada guarda de composição aqui
/// nasce vermelha na main anterior a esta frente; as de preservação
/// nascem verdes e não podem ficar vermelhas.
///
/// Atualização da frente de Sensores do zero (spec aprovada em
/// 2026-12-20): o cartão virou o recurso único SensorCardTemplate
/// em grade uniforme, a sessão virou o expansor SessionCard no fim
/// da página e o título em caixa alta saiu — as guardas desta classe
/// foram apontadas para a composição nova, e a cobertura binária
/// completa da spec mora em SensoresDoZeroTests.
/// </summary>
public sealed class SensoresMacTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2006/xaml";

    private static XDocument Janela() =>
        XDocument.Load(Path.Combine(Raiz, "MainWindow.xaml"));

    private static XDocument Tema() =>
        XDocument.Load(Path.Combine(Raiz, "Theme.xaml"));

    private static XElement Pagina(XDocument janela) =>
        janela.Descendants(Xaml + "Grid")
            .Single(e => e.Attribute(X + "Name")?.Value == "PageSensors");

    private static XElement PorNome(XElement raiz, string nome) =>
        raiz.Descendants()
            .Single(e => e.Attribute(X + "Name")?.Value == nome);

    [Fact]
    public void Cabecalho_TemEyebrowDoGrupoTituloEStatusVivo()
    {
        var pagina = Pagina(Janela());
        var textos = pagina.Descendants(Xaml + "TextBlock").ToList();
        Assert.Contains(textos, e =>
            e.Attribute("Text")?.Value == "MEU PC" &&
            (e.Attribute("Style")?.Value.Contains("Eyebrow") ?? false));
        var titulo = textos.Single(e => e.Attribute("Text")?.Value == "Sensores");
        Assert.Contains("H1", titulo.Attribute("Style")?.Value ?? "");
        // O status continua sendo o texto vivo da página e a busca
        // continua com o mesmo tratador.
        Assert.Contains("StatusText", pagina.ToString());
        var busca = PorNome(pagina, "SensorSearch");
        Assert.Equal("SensorSearch_Changed",
            busca.Attribute("TextChanged")?.Value);
    }

    [Fact]
    public void Leituras_EmMiniCartoesAgrupadosPorPeca()
    {
        var janela = Janela();
        var pagina = Pagina(janela);
        var grade = PorNome(pagina, "SensorGrid");
        // A grade nova é a lista de cartões; a vista agrupada por
        // hardware continua sendo a do code-behind (ItemsSource).
        Assert.Equal("ItemsControl", grade.Name.LocalName);
        string texto = grade.ToString();
        // Agrupamento por peça com o nome de exibição do grupo.
        Assert.Contains("GroupStyle", texto);
        Assert.Contains("Binding Name", texto);
        // Desde a frente de Sensores do zero o cartão é o recurso
        // ÚNICO SensorCardTemplate (spec §3) e a grade por grupo é a
        // uniforme (UniformGrid), não mais o painel de quebra com o
        // modelo duplicado dentro da página.
        Assert.Contains("SensorCardTemplate",
            grade.Attribute("ItemTemplate")?.Value ?? "");
        Assert.Contains("UniformGrid", texto);
        Assert.DoesNotContain("WrapPanel", texto);
        // O cartão mora nos recursos da janela: vidro da pele, altura
        // única, nome, valor grande, categoria e a faixa
        // compacta mín./máx. (MinText/MaxText).
        var cartao = janela.Descendants(Xaml + "DataTemplate")
            .Single(e => e.Attribute(X + "Key")?.Value == "SensorCardTemplate");
        string modelo = cartao.ToString();
        Assert.Contains("GlassCard", modelo);
        Assert.Contains("Height=\"164\"", modelo);
        Assert.Contains("Binding DisplayName", modelo);
        Assert.Contains("Binding Value", modelo);
        Assert.Contains("Binding Category", modelo);
        Assert.Contains("Binding MinText", modelo);
        Assert.Contains("Binding MaxText", modelo);
        var valor = cartao.Descendants(Xaml + "TextBlock")
            .Single(e => e.Attribute("Text")?.Value == "{Binding Value}");
        Assert.Equal("28", valor.Attribute("FontSize")?.Value);
        // Rodízio de 2026-12-23, defeito 2: valor-herói em Inter
        // (Text), não mais em JetBrains Mono — na fonte mono a
        // vírgula decimal flutua na célula e lê-se "7 ,9%".
        // Guarda dedicada: RodizioFonteValorGuardTests.
        Assert.Contains("Text",
            valor.Attribute("FontFamily")?.Value ?? "");
        Assert.DoesNotContain("Mono",
            valor.Attribute("FontFamily")?.Value ?? "");
        // Nome acessível congelado da lista (contrato de acessibilidade).
        Assert.Equal("Tabela de sensores",
            grade.Attribute("AutomationProperties.Name")?.Value);
    }

    [Fact]
    public void SemLeitura_ViraPilulaEmPalavra_NuncaNumero()
    {
        var janela = Janela();
        var pagina = Pagina(janela);
        var grade = PorNome(pagina, "SensorGrid");
        // A pílula mora no modelo único do cartão: nasce escondida e
        // só aparece quando o valor exibido é a ausência da casa ("—",
        // o Format de SensorRow para leitura nula/implausível):
        // leitura que some vira SEM LEITURA em palavra.
        var cartao = janela.Descendants(Xaml + "DataTemplate")
            .Single(e => e.Attribute(X + "Key")?.Value == "SensorCardTemplate");
        string modelo = cartao.ToString();
        Assert.Contains("SEM LEITURA", modelo);
        var gatilhos = cartao.Descendants(Xaml + "DataTrigger")
            .Where(e => e.Attribute("Binding")?.Value == "{Binding Value}"
                     && e.Attribute("Value")?.Value == "—")
            .ToList();
        Assert.True(gatilhos.Count >= 1,
            "cartão sem o gatilho de ausência (pílula e faixa)");
        // E a decisão pendente continua pendente: nada de faixa de
        // estado nem de mini-gráfico desenhados nesta frente.
        string texto = grade.ToString();
        Assert.DoesNotContain("Polyline", texto);
        Assert.DoesNotContain("SensorSpark", texto);
    }

    [Fact]
    public void TabelaLegada_SaiuDaPagina()
    {
        var pagina = Pagina(Janela());
        Assert.Empty(pagina.Descendants(Xaml + "DataGrid"));
        Assert.DoesNotContain("DataGridTextColumn", pagina.ToString());
    }

    [Fact]
    public void SessaoDeSensores_PreservadaIntegral()
    {
        var pagina = Pagina(Janela());
        string texto = pagina.ToString();
        // Desde a frente de Sensores do zero a sessão é o expansor no
        // fim da página (spec §6): título em padrão de seção no
        // cabeçalho e o nome de automação de sempre no alternador —
        // o corpo (rádios, botões, status) é o mesmo de antes.
        Assert.Contains("Gravação de sessão", texto);
        var expansor = PorNome(pagina, "SessionExpander");
        Assert.Equal("Gravação de sessão de sensores",
            expansor.Attribute("AutomationProperties.Name")?.Value);
        var marcadores = pagina.Descendants(Xaml + "RadioButton")
            .Where(e => e.Attribute("GroupName")?.Value == "SessionMarkerKind")
            .ToList();
        Assert.Equal(5, marcadores.Count);
        foreach (string tratador in new[]
                 {
                     "BtnSessionStart_Click", "BtnSessionMark_Click",
                     "BtnSessionStop_Click", "BtnSessionExport_Click",
                     "BtnSessionCompare_Click",
                 })
            Assert.Contains(tratador, texto);
        // O status da sessão sobe ao piso de fonte do corpo.
        var status = PorNome(pagina, "SessionStatus");
        Assert.Equal("14", status.Attribute("FontSize")?.Value);
    }

    [Fact]
    public void NomesCongeladosDaPagina_ExistemUmaUnicaVez()
    {
        var pagina = Pagina(Janela());
        foreach (string nome in new[]
                 {
                     "StatusText", "SensorSearch", "CategoryChips",
                     "SessionCard", "SessionExpander", "SessionShortStatus",
                     "SessionBody", "BtnSensorExpandAll", "BtnSensorCollapseAll",
                     "SessionStatus", "SessionMarkerKindPanel",
                     "RdoMarkerGeral", "RdoMarkerInicioCarga",
                     "RdoMarkerTravamento", "RdoMarkerTelaApagou",
                     "RdoMarkerClique", "BtnSessionStart", "BtnSessionMark",
                     "BtnSessionStop", "BtnSessionExport",
                     "BtnSessionCompare", "SensorGrid", "SensorEmpty",
                 })
        {
            int vezes = pagina.Descendants()
                .Count(e => e.Attribute(X + "Name")?.Value == nome);
            Assert.True(vezes == 1, $"{nome}: {vezes} ocorrências na página");
        }
    }

    [Fact]
    public void CoberturaN2_BotoesComEstiloERadiosNoImplicitoDaFundacao()
    {
        var pagina = Pagina(Janela());
        // Botão sem Style na página: nenhum (era a origem dos cartões
        // brancos dos prints de 2026-12-19).
        var botoesSemEstilo = pagina.Descendants(Xaml + "Button")
            .Where(e => e.Attribute("Style") is null)
            .ToList();
        Assert.True(botoesSemEstilo.Count == 0,
            "botão sem Style na PageSensors");
        // Os RadioButton de marcador não têm Style próprio de
        // propósito: quem os cobre é o estilo implícito da fundação
        // (#1213) — a guarda N2 mora no tema, e ela continua de pé.
        bool implicito = Tema().Descendants(Xaml + "Style").Any(e =>
            e.Attribute("TargetType")?.Value == "RadioButton"
            && e.Attribute(X + "Key") is null);
        Assert.True(implicito,
            "tema sem o estilo implícito de RadioButton da guarda N2");
    }

    [Fact]
    public void Pagina_NoVidroQuente_SemCartaoFosco()
    {
        // Espelho da guarda de acessibilidade: a página fica no vidro
        // da pele (GlassCard — o cartão de sessão e, pelo recurso
        // único, os cartões de sensor), sem o cartão fosco. O grafite
        // quente (CardWarm) saiu dos cartões de sensor na frente de
        // Sensores do zero: a spec §3 manda o cartão no GlassCard.
        string texto = Pagina(Janela()).ToString();
        // Camada de sofisticação (rodízio de 2026-12-23): os
        // cartões principais da página (grupo e sessão) viraram o
        // cartão ELEVADO da casa (ElevatedCardFrame) e os de item
        // seguem no GlassCard pelo recurso único — as duas formas
        // são o vidro da casa; o que a guarda proíbe é o cartão
        // fosco (CardBorder).
        Assert.True(texto.Contains("GlassCard") || texto.Contains("ElevatedCardFrame"),
            "página fora do vidro da casa");
        Assert.DoesNotContain("CardBorder", texto);
    }
}
