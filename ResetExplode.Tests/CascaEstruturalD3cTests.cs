using System.Xml.Linq;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Guarda da frente D3c da Onda Excelência Visual (2026-12-20):
/// a CASCA ESTRUTURAL contra a ficha 1 (ficha-1-visao-geral-ctrlk-
/// ajustes-casca.md, §1 casca/lateral e §3 Ctrl+K), valores medidos
/// do CSS de visao-geral-mac.html / ctrlk-mac.html:
/// lateral de 262, marca dentro da lateral (tile 32 raio 9, nome
/// 14 Bold, subtítulo), Ajustes no rodapé da lateral ao lado da
/// versão, faixa de sensores em LINHA ÚNICA com CPU/GPU/RAM,
/// busca do topo em retângulo de raio 10 / fundo 13% / largura 420
/// e campo de busca de 52 DENTRO da paleta do Ctrl+K dirigindo a
/// busca (a caixa do topo vira gatilho visual).
/// Divergência nomeada e aprovada pela coordenação: a referência
/// usa 11,5px na faixa de sensores (e no subtítulo/versão), abaixo
/// do piso de fonte da casa (12) — a casca usa 12px nesses pontos.
/// A função do aviso de elevação (CpuSensorWarn + CORRIGIR) é
/// funcional e NÃO some: vira linha/cartão compacto ACIMA da faixa
/// de sensores, com o mesmo binding de visibilidade de sempre.
/// </summary>
public sealed class CascaEstruturalD3cTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static readonly XNamespace Xaml =
        "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace X =
        "http://schemas.microsoft.com/winfx/2006/xaml";

    private static XDocument Janela() =>
        XDocument.Load(Path.Combine(Raiz, "MainWindow.xaml"));

    private static string Texto(string arquivo) =>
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
    public void Lateral_LarguraEfetivaEh262DaReferencia()
    {
        // Referência: .sidebar{width:262px}. Na casca WPF a coluna
        // SideCol inclui a margem esquerda de 16 da lateral:
        // largura efetiva = coluna − margem = 262.
        var janela = Janela();
        var coluna = PorNome(janela, "SideCol");
        int larguraColuna = int.Parse(coluna.Attribute("Width")!.Value);
        var lateral = PorNome(janela, "Sidebar");
        string margem = lateral.Attribute("Margin")!.Value;
        int margemEsquerda = int.Parse(margem.Split(',')[0]);
        Assert.Equal(262, larguraColuna - margemEsquerda);
    }

    [Fact]
    public void Marca_ViveNaLateralComTile32NomeESubtitulo()
    {
        // Referência: .brand tile 32×32 raio 9 gradiente
        // #0A84FF→#5E5CE6 + "RESET EXPLODE" 14 Bold + subtítulo
        // "Windows 11 Pro" (11,5 na referência; 12 pelo piso da casa).
        var janela = Janela();
        var lateral = PorNome(janela, "Sidebar");
        var tile = PorNome(lateral, "SideBrandTile");
        Assert.Equal("32", tile.Attribute("Width")?.Value);
        Assert.Equal("32", tile.Attribute("Height")?.Value);
        Assert.Equal("{StaticResource RadiusPeca9}", tile.Attribute("CornerRadius")?.Value); // MF-PELE-CONSUMO-TOKENS: mesmo raio 9, agora pelo recurso RadiusPeca9 (valor amarrado no Theme/DesignTokens e na PeleTokensGuardTests) — forma mais forte que o literal
        Assert.Contains("#0A84FF", tile.ToString());
        Assert.Contains("#5E5CE6", tile.ToString());
        Assert.Contains(lateral.Descendants(Xaml + "TextBlock"),
            t => t.Attribute("Text")?.Value == "RESET EXPLODE"
                 && t.Attribute("FontSize")?.Value == "14"
                 && t.Attribute("FontWeight")?.Value == "Bold");
        Assert.Contains(lateral.Descendants(Xaml + "TextBlock"),
            t => t.Attribute("Text")?.Value == "Windows 11 Pro"
                 && t.Attribute("FontSize")?.Value == "12");
        // A marca miúda de 22px sai da barra de título: na referência
        // o topo do conteúdo só tem o título da página (a marca é da
        // lateral). O TitleLogo (com a troca por tema de
        // UpdateThemeButton) muda de lugar junto: vive dentro do
        // tile da lateral. TitlePage (título da página) permanece.
        _ = PorNome(lateral, "TitleLogo");
        _ = PorNome(janela, "TitlePage");
    }

    [Fact]
    public void Ajustes_EstaNoRodapeDaLateralENaoNoTopoDaNavegacao()
    {
        // Referência: .sidefoot com a linha do Ajustes + versão.
        // Hoje o NavSettings é o 2º item do topo (abaixo da Visão
        // geral, dentro do NavScroll) — a ficha manda para o rodapé.
        var janela = Janela();
        var rodape = PorNome(janela, "SideFooter");
        _ = PorNome(rodape, "NavSettings");
        var navegacao = PorNome(janela, "NavScroll");
        Assert.DoesNotContain(navegacao.Descendants(),
            e => e.Attribute(X + "Name")?.Value == "NavSettings");
        // A versão mora na mesma linha do rodapé, em 12 Mono
        // (11,5 na referência; piso da casa = 12).
        var versao = PorNome(rodape, "SideVersion");
        Assert.Equal("12", versao.Attribute("FontSize")?.Value);
    }

    [Fact]
    public void Sensores_LinhaUnicaCpuGpuRamA12pxSemCartaoEmpilhado()
    {
        // Referência: .mini-reads — UMA linha "CPU 52,9 °C · GPU
        // 44 °C · RAM 35%", gap 14, sobre border-top. Hoje são dois
        // cartões empilhados em 14px com grade CPU/GPU/TESTE e sem
        // RAM. A faixa usa 12px (piso da casa; referência = 11,5).
        var janela = Janela();
        Assert.DoesNotContain(janela.Descendants(),
            e => e.Attribute(X + "Name")?.Value == "SideSensorsCard");
        var faixa = PorNome(janela, "SideSensorsLine");
        string texto = faixa.ToString();
        foreach (string rotulo in new[] { "CPU", "GPU", "RAM" })
            Assert.Contains($"Text=\"{rotulo}\"", texto);
        // Os valores vivos de sempre (CPU/GPU) e a RAM da Visão
        // geral (DashLiveRamValue, atualizada pela mesma leitura).
        Assert.Contains("SideTemp", texto);
        Assert.Contains("SideGpuTemp", texto);
        Assert.Contains("SideRamValue", texto);
        Assert.Contains("DashLiveRamValue", texto);
        Assert.DoesNotContain("TESTE", texto);
        // Piso da casa: nenhum texto da faixa abaixo de 12px.
        foreach (XElement t in faixa.Descendants(Xaml + "TextBlock"))
        {
            string? fonte = t.Attribute("FontSize")?.Value;
            Assert.True(fonte is null || double.Parse(fonte,
                System.Globalization.CultureInfo.InvariantCulture) >= 12,
                $"texto da faixa abaixo do piso: {fonte}");
        }
        Assert.Contains(faixa.Descendants(Xaml + "TextBlock"),
            t => t.Attribute("FontSize")?.Value == "12");
    }

    [Fact]
    public void AvisoDeElevacao_PreservadoAcimaDaFaixaDeSensores()
    {
        // A FUNÇÃO do aviso é funcional e não pode sumir (ficha §1:
        // o cartão sai do rodapé disputando espaço; a frente D3c o
        // mantém compacto ACIMA da faixa, com o binding/visibilidade
        // e o handler do CORRIGIR intactos).
        string xaml = Texto("MainWindow.xaml");
        int aviso = xaml.IndexOf("x:Name=\"CpuSensorWarn\"", StringComparison.Ordinal);
        int faixa = xaml.IndexOf("x:Name=\"SideSensorsLine\"", StringComparison.Ordinal);
        Assert.True(aviso >= 0, "CpuSensorWarn sumiu");
        Assert.True(faixa > aviso, "a faixa de sensores deve vir DEPOIS do aviso");
        var janela = Janela();
        var cartao = PorNome(janela, "CpuSensorWarn");
        Assert.Equal("Collapsed", cartao.Attribute("Visibility")?.Value);
        _ = PorNome(cartao, "CpuSensorWarnText");
        var botao = PorNome(cartao, "BtnFixCpuSensors");
        Assert.Equal("BtnFixCpuSensors_Click", botao.Attribute("Click")?.Value);
        Assert.Equal("CORRIGIR", botao.Attribute("Content")?.Value);
        Assert.Contains("OutlineButton", botao.Attribute("Style")?.Value ?? "");
        // A lógica que liga/desliga o aviso segue no código da janela.
        Assert.Contains("CpuSensorWarn.Visibility", Texto("MainWindow.xaml.cs"));
    }

    [Fact]
    public void BuscaDoTopo_RetanguloRaio10Fundo13Largura420()
    {
        // Referência: .search{width:420px;border-radius:10px;
        // background:rgba(255,255,255,.13)}. Hoje: pílula de raio
        // 999 com fundo de 3% (elipse vazia gigante nos prints).
        var janela = Janela();
        var busca = PorNome(janela, "PageSearchBox");
        Assert.Equal("420", busca.Attribute("Width")?.Value);
        string tema = Texto("Theme.xaml");
        string estilo = BlocoDoEstilo(tema, "x:Key=\"SearchBox\"");
        Assert.Contains("CornerRadius=\"{StaticResource RadiusInput}\"", estilo); // Frente 0: mesmo raio 10, agora pelo recurso RadiusInput (valor amarrado no DesignTokens/Frente0FundacaoTests) — forma mais forte que o literal
        Assert.DoesNotContain("RadiusPill", estilo);
        // Fundo de 13%: token próprio SearchFieldBg (#21FFFFFF =
        // branco a 13%), espelhado na paleta do ThemeManager.
        Assert.Contains("SearchFieldBg", estilo);
        Assert.Contains("x:Key=\"SearchFieldBg\" Color=\"#21FFFFFF\"", tema);
        Assert.Contains("(\"SearchFieldBg\", \"#21FFFFFF\"",
            Texto("ThemeManager.cs"));
    }

    [Fact]
    public void Paleta_CampoDeBuscaDe52DentroDaPaletaComLimpar()
    {
        // Referência (ctrlk-mac.html): .search{height:52px} com
        // lupa 19, texto 16, caret azul e botão limpar 30×30.
        // Hoje digita-se na caixa da barra de título e a paleta
        // abre só com a linha de status no topo.
        var janela = Janela();
        var painel = PorNome(janela, "PageSearchPanel");
        var linha = PorNome(painel, "PaletteSearchRow");
        Assert.Equal("52", linha.Attribute("Height")?.Value);
        var campo = PorNome(linha, "PaletteSearchBox");
        Assert.Equal("16", campo.Attribute("FontSize")?.Value);
        Assert.Contains("Accent", campo.Attribute("CaretBrush")?.Value ?? "");
        Assert.Contains("PaletteSearchBox", campo.Attribute("Style")?.Value ?? "");
        var limpar = PorNome(linha, "PaletteSearchClear");
        Assert.Equal("30", limpar.Attribute("Width")?.Value);
        Assert.Equal("30", limpar.Attribute("Height")?.Value);
        Assert.Equal("PaletteSearchClear_Click", limpar.Attribute("Click")?.Value);
        // O status ao vivo (leitor de tela) segue dentro do painel.
        Assert.Contains("PageSearchStatus", painel.ToString());
        // Estilo próprio do campo da paleta no tema (sem a casca de
        // pílula/cartão do TextBox comum).
        _ = BlocoDoEstilo(Texto("Theme.xaml"), "x:Key=\"PaletteSearchBox\"");
    }

    [Fact]
    public void Busca_EhDirigidaPeloCampoDaPaletaAoAbrir()
    {
        // O comportamento (PageSearch.Filter, status, navegação) é
        // o de sempre; o que muda é ONDE se digita: ao abrir, o
        // foco vai para o campo da paleta e o texto digitado na
        // caixa do topo (gatilho visual) é aproveitado nele.
        string busca = Texto("MainWindow.Search.cs");
        Assert.Contains("PageSearch.Filter(PaletteSearchBox.Text", busca);
        Assert.Contains("PaletteSearchBox.Focus()", busca);
        Assert.Contains("PaletteSearchBox.Text = PageSearchBox.Text", busca);
        Assert.Contains("PaletteSearchBox_TextChanged", busca);
        Assert.Contains("PaletteSearchBox_KeyDown", busca);
        Assert.Contains("PaletteSearchBox_LostKeyboardFocus", busca);
        Assert.Contains("PaletteSearchClear_Click", busca);
        // Painel e véu seguem abrindo/fechando juntos pelo ajudante
        // único (guarda D2/CtrlKMac preservada).
        Assert.Contains("SetSearchPanelOpen", busca);
    }

    private static string CorpoDaAberturaDaPaleta(string busca)
    {
        int inicio = busca.IndexOf("private void OpenSearchPalette()",
            StringComparison.Ordinal);
        Assert.True(inicio >= 0, "OpenSearchPalette não encontrado");
        int fim = busca.IndexOf("private void PageSearchBox_GotFocus", inicio,
            StringComparison.Ordinal);
        Assert.True(fim > inicio, "fim de OpenSearchPalette não encontrado");
        return busca[inicio..fim];
    }

    [Fact]
    public void Busca_ReaberturaComPaletaAbertaNaoSobrescreveODigitado()
    {
        // Devolução da PR #1255 (bloqueante B1): OpenSearchPalette
        // copiava PageSearchBox.Text → PaletteSearchBox.Text SEMPRE.
        // Com a paleta já aberta, a digitação mora na paleta e a
        // caixa do topo guarda texto vazio/antigo — o Ctrl+K
        // repetido e o clique na caixa do topo (que move o foco e
        // dispara o GotFocus dela) apagavam a digitação da sessão.
        // A cópia só pode acontecer na abertura A PARTIR DO FECHADO
        // (transição fechado→aberto): paleta já aberta, a
        // reabertura é no-op quanto ao texto. A guarda vive sobre
        // o corpo da função ÚNICA de abertura, então cobre os
        // dois chamadores (e qualquer chamador futuro).
        string corpo = CorpoDaAberturaDaPaleta(Texto("MainWindow.Search.cs"));
        int copia = corpo.IndexOf("PaletteSearchBox.Text = PageSearchBox.Text",
            StringComparison.Ordinal);
        Assert.True(copia >= 0, "a cópia do gatilho sumiu da abertura");
        // A condição sobre o estado da paleta tem que vir ANTES
        // da cópia no corpo da abertura...
        int condicao = corpo.IndexOf("PageSearchPanelOpen()",
            StringComparison.Ordinal);
        Assert.True(condicao >= 0 && condicao < copia,
            "a cópia não está condicionada ao estado da paleta");
        // ...e tem que de fato desviar dela: retorno cedo quando a
        // paleta já está aberta, ou a cópia dentro do ramo de
        // "paleta não aberta".
        string entre = corpo[condicao..copia];
        bool desvia = entre.Contains("return;", StringComparison.Ordinal)
            || corpo[..copia].Contains("if (!PageSearchPanelOpen())",
                StringComparison.Ordinal);
        Assert.True(desvia,
            "sem desvio, a cópia segue alcançável com a paleta aberta");
    }
}
