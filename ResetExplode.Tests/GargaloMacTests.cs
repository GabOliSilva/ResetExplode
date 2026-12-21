using System.Xml.Linq;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Recomposição de FPS e gargalo na pele Mac (composição aprovada por
/// Gabriel em 2026-12-19 — files/design-do-zero/mockups/
/// 06-gargalo.html — sobre a fundação da pele congelada às 19:03):
/// cabeçalho com eyebrow do grupo, fim da rolagem dupla da grade de
/// jogos (inventário da onda Interface do Zero, item 3 das sobras do
/// Gargalo), veredito ao vivo e sessão como cartões de destaque com
/// raio de modal, e o resultado da sessão em blocos agrupados com
/// divisórias — quem limitou o tempo e o assistente de upgrade como
/// blocos próprios, com a nota honesta do desenho. A fiação é a de
/// sempre: mesmos nomes, mesmos handlers, mesmos bindings; o cartão
/// da chave de API fica exatamente como estava (o destino dele é
/// decisão pendente de Gabriel). Cada guarda de composição aqui
/// nasce vermelha na main anterior a esta frente; as de preservação
/// nascem verdes e não podem ficar vermelhas.
/// </summary>
public sealed class GargaloMacTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2006/xaml";

    private static XDocument Janela() =>
        XDocument.Load(Path.Combine(Raiz, "MainWindow.xaml"));

    private static XElement Pagina(XDocument janela) =>
        janela.Descendants(Xaml + "ScrollViewer")
            .Single(e => e.Attribute(X + "Name")?.Value == "PageGames");

    private static XElement PorNome(XElement raiz, string nome) =>
        raiz.Descendants()
            .Single(e => e.Attribute(X + "Name")?.Value == nome);

    [Fact]
    public void Cabecalho_TemEyebrowDoGrupoTituloEResumoVivo()
    {
        var pagina = Pagina(Janela());
        var textos = pagina.Descendants(Xaml + "TextBlock").ToList();
        Assert.Contains(textos, e =>
            e.Attribute("Text")?.Value == "JOGOS" &&
            (e.Attribute("Style")?.Value.Contains("Eyebrow") ?? false));
        var titulo = textos.Single(e => e.Attribute("Text")?.Value == "FPS e gargalo");
        Assert.Contains("H1", titulo.Attribute("Style")?.Value ?? "");
        // O resumo continua sendo o texto vivo da apresentação
        // (GamesSub, alimentado por GamePresentation.Subtitle).
        Assert.Contains("GamesSub", pagina.ToString());
        Assert.Contains("GameSearch", pagina.ToString());
    }

    [Fact]
    public void Pagina_TemRolagemUnica_SemGradeInterna()
    {
        var pagina = Pagina(Janela());
        // A grade de jogos crescia dentro de um ScrollViewer próprio
        // de 560 px: a rodinha travava na grade e a página não rolava
        // (família GAB-6). Agora a lista cresce a página.
        Assert.Empty(pagina.Descendants(Xaml + "ScrollViewer"));
        Assert.DoesNotContain("MaxHeight=\"560\"", pagina.ToString());
        Assert.Contains("GameList", pagina.ToString());
    }

    [Fact]
    public void VereditoAoVivo_RaioUnicoDeCartao_SemRadiusModal()
    {
        // Supersessão nomeada (frente S2, ficha-fps-e-gargalo item 10):
        // esta guarda exigia RadiusModal como "destaque"; a ficha D4
        // mais recente mede raios misturados 14 x 20 na mesma página
        // como NÃO PASSA visível — um raio de cartão por página vence.
        // A guarda não afrouxa: passa a exigir a AUSÊNCIA do raio
        // divergente (o cartão herda o RadiusCard do GlassCard).
        var pagina = Pagina(Janela());
        var aoVivo = PorNome(pagina, "BnLiveCard");
        Assert.DoesNotContain("RadiusModal",
            aoVivo.Attribute("CornerRadius")?.Value ?? "");
        // O estado de nascença continua em palavra: sem jogo, o
        // cartão abre "Aguardando jogo" — nunca um zero inventado.
        var titulo = PorNome(pagina, "BnLiveTitle");
        Assert.Equal("Aguardando jogo", titulo.Attribute("Text")?.Value);
    }

    [Fact]
    public void Sessao_RaioUnicoDeCartao_SemRadiusModal()
    {
        // Supersessão nomeada (frente S2, ficha-fps-e-gargalo item 10):
        // ver VereditoAoVivo_RaioUnicoDeCartao_SemRadiusModal.
        var pagina = Pagina(Janela());
        var sessao = PorNome(pagina, "BnSessionCard");
        Assert.DoesNotContain("RadiusModal",
            sessao.Attribute("CornerRadius")?.Value ?? "");
        string texto = sessao.ToString();
        Assert.Contains("BtnBnSession", texto);
        Assert.Contains("BnSessionStatus", texto);
        Assert.Contains("BnResult", texto);
        // O equilíbrio teórico e as leituras moram em cartões
        // nomeados próprios, ao lado do destaque.
        Assert.Contains("BnBalanceText",
            PorNome(pagina, "BnBalanceCard").ToString());
        Assert.Contains("BnMeters",
            PorNome(pagina, "BnMetersCard").ToString());
        Assert.Contains("GameResPanel",
            PorNome(pagina, "GamesConfigCard").ToString());
    }

    [Fact]
    public void ResultadoDaSessao_EmBlocosAgrupadosComDivisorias()
    {
        var pagina = Pagina(Janela());
        var resultado = PorNome(pagina, "BnResult");
        string texto = resultado.ToString();
        // O desenho aprovado separa o veredito, a distribuição e o
        // assistente: cada assunto no seu bloco, com divisória.
        Assert.Contains("QUEM LIMITOU O TEMPO", texto);
        Assert.Contains("BnDistribution", texto);
        Assert.Contains("ASSISTENTE DE UPGRADE", texto);
        Assert.Contains("BnUpgradeText", texto);
        var divisorias = resultado.Descendants(Xaml + "Border")
            .Where(e => e.Attribute("BorderThickness")?.Value == "0,1,0,0")
            .ToList();
        Assert.True(divisorias.Count >= 2,
            "resultado da sessão sem os blocos separados por divisória");
        // A nota honesta do desenho: ordem técnica sem comércio.
        Assert.Contains("sem preço e sem loja", texto);
    }

    [Fact]
    public void CartaoDaChaveDeApi_PreservadoComoEstava()
    {
        var pagina = Pagina(Janela());
        // Decisão pendente de Gabriel: o campo não sai, não se
        // esconde e não muda de fiação nesta frente.
        var caixa = PorNome(pagina, "ApiKeyBox");
        Assert.Equal("PasswordBox", caixa.Name.LocalName);
        Assert.Equal("ApiKeyBox_Changed",
            caixa.Attribute("PasswordChanged")?.Value);
        var botao = PorNome(pagina, "BtnApiKey");
        Assert.Equal("BtnApiKey_Click", botao.Attribute("Click")?.Value);
    }

    [Fact]
    public void NomesCongeladosDaPagina_ExistemUmaUnicaVez()
    {
        var pagina = Pagina(Janela());
        foreach (string nome in new[]
                 {
                     "GamesSub", "GameSearch", "GameSearchEmpty",
                     "GamesConfigCard", "GameResPanel", "GamePresetPanel",
                     "GameUpscalePanel", "GameSourceTitle", "GameSourceText",
                     "ApiKeyBox", "BtnApiKey", "GameList",
                     "BnBalanceCard", "BnCpuName", "BnGpuName",
                     "BnBalanceCanvas", "BnBalanceDot", "BnBalanceText",
                     "BnLiveCard", "BnLiveLabel", "BnLiveTitle",
                     "BnLiveGame", "BnLiveAdvice", "BnMetersCard",
                     "BnMeters", "BnSessionCard", "BnDurationPanel",
                     "BtnBnSession", "BnSessionStatus", "BnResult",
                     "BnResultTitle", "BnResultSummary", "BnDistribution",
                     "BnResultAdvice", "BnUpgradeText",
                 })
        {
            int vezes = pagina.Descendants()
                .Count(e => e.Attribute(X + "Name")?.Value == nome);
            Assert.True(vezes == 1, $"{nome}: {vezes} ocorrências na página");
        }
        string texto = pagina.ToString();
        foreach (string tratador in new[]
                 {
                     "GameSearch_Changed", "GameOption_Changed",
                     "ApiKeyBox_Changed", "BtnApiKey_Click",
                     "BtnBnSession_Click", "BtnBnExportCsv_Click",
                     "BnBalanceCanvas_SizeChanged",
                 })
            Assert.Contains(tratador, texto);
    }

    [Fact]
    public void SeloDoJogo_PesoDentroDaEscalaDaPele()
    {
        var pagina = Pagina(Janela());
        // A escala da casa admite 400/500/600: o selo de avaliação do
        // tile era o único Bold (700) da página.
        Assert.DoesNotContain("FontWeight=\"Bold\"", pagina.ToString());
    }

    [Fact]
    public void Pagina_NenhumBotaoOuChipSemEstiloExplicito()
    {
        var pagina = Pagina(Janela());
        var semEstilo = pagina.Descendants()
            .Where(e => e.Name.LocalName is "Button" or "RadioButton")
            .Where(e => e.Attribute("Style") is null)
            .Select(e => e.ToString())
            .ToList();
        Assert.True(semEstilo.Count == 0,
            "controle sem Style na PageGames: " + string.Join(" | ", semEstilo));
    }
}

