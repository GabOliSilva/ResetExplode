using System.Globalization;
using System.Xml.Linq;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Frente S8 (fila D4, ficha-integra-o remedida em
/// especificacao-s8-integracao.md): a PageInteg recebe a fundação que
/// as irmãs S1–S7 já ganharam — teto de largura da casa, botões em
/// sentence case, pílulas de estado nas 3 integrações com tom por
/// função pura, estado vazio desenhado no cartão Dispositivos,
/// seletor de dispositivo como caixa de marcação, chips de efeito em
/// trilho único, valores numéricos dos sliders RGB, prévia com raio
/// e o interruptor aprovado no Controle exclusivo. Guardas ancoradas
/// no elemento nomeado (molde do Fiscal 1001 nas S4–S7).
/// BLOQUEIO RESPEITADO: o item 23 (EFEITO/COR sem dispositivo, ramo
/// A×B) é decisão pendente de Gabriel — LightControls NÃO ganha
/// IsEnabled aqui, e uma guarda desta frente vigia exatamente isso.
/// </summary>
public sealed class IntegracaoPaginaGuardTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2006/xaml";

    private static XElement Pagina()
    {
        var janela = XDocument.Load(Path.Combine(Raiz, "MainWindow.xaml"));
        return janela.Descendants(Xaml + "ScrollViewer")
            .Single(e => e.Attribute(X + "Name")?.Value == "PageInteg");
    }

    private static XElement PorNome(XElement raiz, string nome) =>
        raiz.Descendants().Single(e => e.Attribute(X + "Name")?.Value == nome);

    private static string Estilo(XElement e) => e.Attribute("Style")?.Value ?? "";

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

    [Fact]
    public void Pagina_TetoDeLarguraERespiroDaCasa()
    {
        var pagina = Pagina();
        var pilha = pagina.Elements().Single();
        Assert.Equal("32,24,32,40", pilha.Attribute("Margin")?.Value);
        Assert.Equal("1280", pilha.Attribute("MaxWidth")?.Value);
        Assert.Equal("Center", pilha.Attribute("HorizontalAlignment")?.Value);
        // Os 4 cartões da página com o respiro de seção da casa.
        var cartoes = pagina.Descendants(Xaml + "Border")
            .Where(b => Estilo(b).Contains("GlassCard")).ToList();
        Assert.Equal(4, cartoes.Count);
        Assert.All(cartoes, b => Assert.Equal("0,0,0,24", b.Attribute("Margin")?.Value));
    }

    [Fact]
    public void Botoes_SentenceCase_SemGritoNaPagina()
    {
        var pagina = Pagina();
        (string Nome, string Conteudo)[] botoes =
        {
            ("BtnLightConnect", "Conectar tudo"),
            ("BtnLightSdk", "Baixar o SDK da Corsair"),
            ("BtnOrgbOpen", "Abrir o OpenRGB"),
            ("BtnLightRun", "Ativar controle"),
        };
        foreach ((string nome, string conteudo) in botoes)
            Assert.Equal(conteudo, PorNome(pagina, nome).Attribute("Content")?.Value);
        // O primário usa o padding do estilo da casa, sem override local.
        Assert.Null(PorNome(pagina, "BtnLightRun").Attribute("Padding"));
        // Nenhum rótulo visível da página segue em caixa alta.
        foreach (string grito in new[]
                 {
                     "CONECTAR TUDO", "BAIXAR O SDK DA CORSAIR",
                     "ABRIR O OPENRGB", "BAIXAR O OPENRGB",
                     "ATIVAR CONTROLE", "DEVOLVER AO ORIGINAL",
                 })
            Assert.DoesNotContain(pagina.Descendants(),
                e => (e.Attribute("Content")?.Value ?? e.Attribute("Text")?.Value ?? "")
                    .Contains(grito, StringComparison.Ordinal));
    }

    [Fact]
    public void Status_PilulasDaCasaNasTresIntegracoes()
    {
        var pagina = Pagina();
        (string Pilula, string Ponto, string Texto)[] casos =
        {
            ("LightStatusPill", "LightStatusPillDot", "LightStatus"),
            ("OrgbStatusPill", "OrgbStatusPillDot", "OrgbStatus"),
            ("RazerStatusPill", "RazerStatusPillDot", "RazerStatus"),
        };
        foreach ((string pilulaNome, string pontoNome, string textoNome) in casos)
        {
            var pilula = PorNome(pagina, pilulaNome);
            Assert.Contains("StatePillNeutral", Estilo(pilula));
            Assert.Equal("Left", pilula.Attribute("HorizontalAlignment")?.Value);
            var ponto = PorNome(pagina, pontoNome);
            Assert.Contains("StatePillDotNeutral", Estilo(ponto));
            Assert.Equal(pilula, ponto.Parent?.Parent);
            var texto = PorNome(pagina, textoNome);
            Assert.Contains("StatePillText", Estilo(texto));
            Assert.Equal("Aguardando…", texto.Attribute("Text")?.Value);
            Assert.Equal(pilula, texto.Parent?.Parent);
        }
    }

    [Theory]
    [InlineData("Conectado ao iCUE · 2 dispositivos, 30 LEDs.", "Ok")]
    [InlineData("Conectado ao iCUE, mas nenhum dispositivo foi listado. Confira o iCUE.", "Warn")]
    [InlineData("O iCUE desconectou (fechado). Clique em Conectar tudo.", "Error")]
    [InlineData("Conectando ao iCUE…", "Warn")]
    [InlineData("Não consegui conectar ao iCUE (erro). Abra o iCUE.", "Error")]
    [InlineData("Falhou: acesso negado", "Error")]
    // Literais REAIS de LightBackends.cs (correção do veto D1 do
    // Fiscal 1001, rodada 1): os backends OpenRGB/Razer emitem
    // "falha", nunca "falhou" — a teoria anterior testava textos
    // inventados e a guarda ficava verde com o defeito presente.
    // Prefixos "OpenRGB: "/"Razer Chroma: " são os de OpenRgbStatusText
    // e da concatenação em MainWindow.Integ.cs, como o usuário lê.
    [InlineData("OpenRGB: o OpenRGB não está com o servidor SDK ligado em 127.0.0.1:6742.", "Error")]
    [InlineData("OpenRGB: falha na conversa com o OpenRGB: tempo esgotado", "Error")]
    [InlineData("OpenRGB: o OpenRGB não respondeu na porta 6742.", "Error")]
    [InlineData("OpenRGB: o OpenRGB é antigo demais (sem negociação de protocolo). Atualize para a versão 0.9 ou mais nova.", "Warn")]
    [InlineData("OpenRGB: conectado (protocolo 4) · 2 dispositivos com LEDs de 30.", "Ok")]
    [InlineData("Razer Chroma: falha no Razer Chroma: tempo esgotado", "Error")]
    [InlineData("Razer Chroma: o Razer Synapse respondeu, mas não abriu a sessão do Chroma. Ative o Chroma Connect no Synapse.", "Error")]
    [InlineData("Razer Chroma: O Razer Synapse demorou para responder. Confira se ele está aberto e tente conectar de novo.", "Error")]
    [InlineData("Razer Chroma: Razer Chroma não encontrado. Instale o Razer Synapse (com o módulo Chroma) e deixe-o aberto.", "Warn")]
    [InlineData("Razer Chroma: conectado ao Razer Synapse (Chroma). A lista mostra as categorias; as que você não tem simplesmente não reagem.", "Ok")]
    [InlineData("Instalação do SDK cancelada.", "Warn")]
    [InlineData("Não foi possível instalar o SDK: acesso negado", "Error")]
    [InlineData("Aguardando…", "Warn")]
    // Literais REAIS do caminho prob de CorsairSdk.ReadDevices
    // (correção do veto D2 do Fiscal 1001, rodada 2): o prefixo
    // "CorsairGetDevices: " + ErrorText(1..7) e o "SDK não
    // carregado." — incluindo o falso Ok de "não conectado ao iCUE".
    [InlineData("SDK não carregado.", "Error")]
    [InlineData("CorsairGetDevices: não conectado ao iCUE", "Error")]
    [InlineData("CorsairGetDevices: sem controle do dispositivo (outro programa o controla)", "Error")]
    [InlineData("CorsairGetDevices: versão do SDK incompatível com o iCUE", "Error")]
    [InlineData("CorsairGetDevices: argumentos inválidos", "Error")]
    [InlineData("CorsairGetDevices: operação inválida", "Error")]
    [InlineData("CorsairGetDevices: dispositivo não encontrado", "Error")]
    [InlineData("CorsairGetDevices: o iCUE não permitiu (SDK desativado nas configurações?)", "Error")]
    [InlineData("Procurando dispositivos…", "Neutral")]
    [InlineData(null, "Neutral")]
    [InlineData("", "Neutral")]
    public void Status_TomPelaFuncaoPura(string? status, string tom)
    {
        // Tom comparado por nome: o enum é interno e a assinatura
        // pública da teoria não pode expô-lo (CS0051, lição da S7).
        Assert.Equal(tom, IntegPresentation.StatusKindFor(status).ToString());
    }

    [Fact]
    public void Status_TextosReaisDosProdutores_ClassificamCerto()
    {
        Assert.Equal("Warn",
            IntegPresentation.StatusKindFor(IntegPresentation.CorsairDllMissingText).ToString());
        Assert.Equal("Error",
            IntegPresentation.StatusKindFor(IntegPresentation.CorsairDisconnectedText("fechado")).ToString());
        Assert.Equal("Error",
            IntegPresentation.StatusKindFor(IntegPresentation.CorsairConnectFailedText("erro")).ToString());
        Assert.Equal("Ok",
            IntegPresentation.StatusKindFor(IntegPresentation.CorsairConnectedText(2, 30)).ToString());
        Assert.Equal("Warn",
            IntegPresentation.StatusKindFor(IntegPresentation.CorsairConnectedText(0, 0)).ToString());
    }

    [Fact]
    public void Fiacao_StatusPassaPelosHelpersComPareamentoExato()
    {
        string codigo = Fonte("MainWindow.Integ.cs");
        // Helpers únicos pintam texto + pílula pelo tom puro.
        Assert.Contains("private void SetLightStatus(string status)", codigo);
        Assert.Contains("private void SetOrgbStatus(string status)", codigo);
        Assert.Contains("private void SetRazerStatus(string status)", codigo);
        Assert.Contains("LightStatus.Text = status;", codigo);
        Assert.Contains("OrgbStatus.Text = status;", codigo);
        Assert.Contains("RazerStatus.Text = status;", codigo);
        // A única atribuição direta a cada status é a de dentro do
        // helper correspondente: nenhum fluxo volta a pintar só texto.
        Assert.Equal(1, codigo.Split("LightStatus.Text =").Length - 1);
        Assert.Equal(1, codigo.Split("OrgbStatus.Text =").Length - 1);
        Assert.Equal(1, codigo.Split("RazerStatus.Text =").Length - 1);
        // Pareamento literal tom→estilo (trocar ramos reprova).
        Assert.Contains("IntegPresentation.StatusKindFor(status)", codigo);
        Assert.Contains("IntegStatusKind.Error => (\"StatePillError\", \"StatePillDotError\")", codigo);
        Assert.Contains("IntegStatusKind.Ok => (\"StatePillOk\", \"StatePillDotOk\")", codigo);
        Assert.Contains("IntegStatusKind.Warn => (\"StatePillWarn\", \"StatePillDotWarn\")", codigo);
        Assert.Contains("_ => (\"StatePillNeutral\", \"StatePillDotNeutral\")", codigo);
        Assert.Contains("pill.Style = (Style)FindResource(pilula)", codigo);
        Assert.Contains("dot.Style = (Style)FindResource(ponto)", codigo);
    }

    [Fact]
    public void Dispositivos_TemplateComCaixaDeMarcacaoEHierarquia()
    {
        var pagina = Pagina();
        var lista = PorNome(pagina, "LightDevices");
        var modelo = lista.Descendants(Xaml + "DataTemplate").Single();
        var caixa = modelo.Descendants(Xaml + "CheckBox").Single();
        Assert.Contains("SquareCheckBox", Estilo(caixa));
        var nome = modelo.Descendants(Xaml + "TextBlock")
            .Single(e => e.Attribute("Text")?.Value == "{Binding Name}");
        Assert.Equal("14", nome.Attribute("FontSize")?.Value);
        Assert.Equal("SemiBold", nome.Attribute("FontWeight")?.Value);
        var detalhe = modelo.Descendants(Xaml + "TextBlock")
            .Single(e => e.Attribute("Text")?.Value == "{Binding Detail}");
        Assert.Equal("12", detalhe.Attribute("FontSize")?.Value);
        Assert.Contains("Faint", detalhe.Attribute("Foreground")?.Value ?? "");
    }

    [Fact]
    public void Dispositivos_EstadoVazioDesenhadoNoCartao()
    {
        var pagina = Pagina();
        var vazio = PorNome(pagina, "LightEmptyState");
        Assert.Contains("PillNeutralSoft", vazio.Attribute("Background")?.Value ?? "");
        Assert.Equal("10", vazio.Attribute("CornerRadius")?.Value);
        Assert.Equal("Collapsed", vazio.Attribute("Visibility")?.Value);
        var texto = vazio.Descendants(Xaml + "TextBlock").Single();
        Assert.Equal(
            "Nenhum dispositivo por aqui ainda — conecte uma integração acima e os aparelhos aparecem nesta lista.",
            texto.Attribute("Text")?.Value);
        // O bloco vive no cartão Dispositivos: sobe até o cartão e
        // confere que a lista está no mesmo cartão.
        XElement? cartao = vazio;
        while (cartao != null && !Estilo(cartao).Contains("GlassCard"))
            cartao = cartao.Parent;
        Assert.NotNull(cartao);
        _ = PorNome(cartao!, "LightDevices");
        // Fiação: a visibilidade é reavaliada em RebuildLightList
        // pela contagem de dispositivos (a mesma régua da dica).
        string rebuild = Corpo(Fonte("MainWindow.Integ.cs"),
            "private void RebuildLightList()");
        Assert.Contains(
            "LightEmptyState.Visibility = _lightVms.Count == 0", rebuild);
    }

    [Fact]
    public void Efeitos_TrilhoUnicoComIdentidadeDas7Opcoes()
    {
        var pagina = Pagina();
        var painel = PorNome(pagina, "LightFxPanel");
        Assert.Equal("WrapPanel", painel.Name.LocalName); // Rodízio 2026-12-23 (defeito 1): hospedeiro quebrável
        Assert.Equal("Horizontal", painel.Attribute("Orientation")?.Value);
        var trilho = painel.Parent!;
        Assert.Equal("Border", trilho.Name.LocalName);
        Assert.Contains("SegTrack", Estilo(trilho));
        (string Conteudo, string Tag, string Marcado, string Acessivel)[] esperado =
        {
            ("Cor fixa", "static", "True", "Cor fixa (efeito de iluminação)"),
            ("Respiração", "breath", "", "Respiração (efeito de iluminação)"),
            ("Arco-íris", "rainbow", "", "Arco-íris (efeito de iluminação)"),
            ("Temperatura da CPU", "cpu", "", "Temperatura da CPU (efeito de iluminação)"),
            ("Temperatura da GPU", "gpu", "", "Temperatura da GPU (efeito de iluminação)"),
            ("Carga da CPU", "load", "", "Carga da CPU (efeito de iluminação)"),
            ("Apagar", "off", "", "Apagar (efeito de iluminação)"),
        };
        var opcoes = painel.Elements(Xaml + "RadioButton").ToList();
        Assert.Equal(esperado.Length, opcoes.Count);
        for (int i = 0; i < esperado.Length; i++)
        {
            var o = opcoes[i];
            Assert.Contains("SegItem", Estilo(o));
            Assert.Equal("LightFx", o.Attribute("GroupName")?.Value);
            Assert.Equal(esperado[i].Conteudo, o.Attribute("Content")?.Value);
            Assert.Equal(esperado[i].Tag, o.Attribute("Tag")?.Value);
            Assert.Equal(esperado[i].Marcado, o.Attribute("IsChecked")?.Value ?? "");
            Assert.Equal("LightFx_Checked", o.Attribute("Checked")?.Value);
            Assert.Equal(esperado[i].Acessivel,
                o.Attribute("AutomationProperties.Name")?.Value);
        }
        // Nenhum Chip solto resta na página inteira.
        Assert.DoesNotContain(pagina.Descendants(),
            e => Estilo(e).Contains("Chip"));
    }

    [Fact]
    public void Cor_PreviaComRaioEAmostrasComRaioDaGramatica()
    {
        var pagina = Pagina();
        Assert.Equal("10", PorNome(pagina, "LightPreview")
            .Attribute("CornerRadius")?.Value);
        string codigo = Fonte("MainWindow.Integ.cs");
        Assert.Contains("new CornerRadius(10)", codigo);
        Assert.DoesNotContain("new CornerRadius(15)", codigo);
    }

    [Theory]
    [InlineData(255.0, "255")]
    [InlineData(0.0, "0")]
    [InlineData(127.9, "127")]
    public void Canal_TextoNumericoDoSlider(double valor, string texto)
    {
        Assert.Equal(texto, IntegPresentation.ChannelText(
            valor, CultureInfo.InvariantCulture));
    }

    [Fact]
    public void Cor_ValoresNumericosAoLadoDosRotulosRGB()
    {
        var pagina = Pagina();
        (string Rotulo, string Valor)[] canais =
        {
            ("VERMELHO", "LightRText"), ("VERDE", "LightGText"), ("AZUL", "LightBText"),
        };
        foreach ((string rotulo, string valorNome) in canais)
        {
            var valor = PorNome(pagina, valorNome);
            Assert.Contains("Mono", valor.Attribute("FontFamily")?.Value ?? "");
            Assert.Equal("Right", valor.Attribute("HorizontalAlignment")?.Value);
            // Rótulo e valor dividem a mesma grade (a linha do canal).
            var grade = valor.Parent!;
            Assert.Contains(grade.Descendants(Xaml + "TextBlock"),
                e => e.Attribute("Text")?.Value == rotulo);
        }
        string corpo = Corpo(Fonte("MainWindow.Integ.cs"),
            "private void LightColor_Changed(object? sender, RoutedPropertyChangedEventArgs<double> e)");
        Assert.Contains("LightRText.Text = IntegPresentation.ChannelText(LightR.Value, culture)", corpo);
        Assert.Contains("LightGText.Text = IntegPresentation.ChannelText(LightG.Value, culture)", corpo);
        Assert.Contains("LightBText.Text = IntegPresentation.ChannelText(LightB.Value, culture)", corpo);
    }

    [Fact]
    public void Exclusivo_InterruptorAprovadoComRotuloEmTexto()
    {
        var pagina = Pagina();
        var exclusivo = PorNome(pagina, "LightExclusive");
        Assert.Contains("SettingsSwitch", Estilo(exclusivo));
        Assert.Equal("True", exclusivo.Attribute("IsChecked")?.Value);
        Assert.Equal("Controle exclusivo",
            exclusivo.Attribute("AutomationProperties.Name")?.Value);
        // Content presente como nas irmãs de Ajustes (o modelo do
        // SettingsSwitch não o desenha; o rótulo visível é o texto
        // ao lado) — e é ele que tira o controle da varredura de
        // controles de LINHA da guarda de acessibilidade.
        Assert.Equal("Controle exclusivo",
            exclusivo.Attribute("Content")?.Value);
        // O rótulo completo segue visível como texto ao lado.
        Assert.Contains(pagina.Descendants(Xaml + "TextBlock"),
            e => (e.Attribute("Text")?.Value ?? "")
                .StartsWith("Controle exclusivo (Corsair:", StringComparison.Ordinal));
    }

    [Fact]
    public void Bloqueio23_SemPrejulgamentoDoRamoAeB()
    {
        var pagina = Pagina();
        var controles = PorNome(pagina, "LightControls");
        Assert.Null(controles.Attribute("IsEnabled"));
        string codigo = Fonte("MainWindow.Integ.cs");
        Assert.DoesNotContain("LightControls.IsEnabled", codigo);
        // A linha de estado do cartão EFEITO/COR segue intacta.
        var dica = PorNome(pagina, "LightNoDeviceHint");
        Assert.Equal(
            "Nenhum dispositivo de iluminação conectado. Conecte um teclado, mouse ou fita compatível para configurar efeito e cor.",
            dica.Attribute("Text")?.Value);
    }

    [Fact]
    public void TitulosDasIntegracoes_NoEstiloDeTituloDeCartao()
    {
        var pagina = Pagina();
        foreach (string nome in new[]
                 {
                     "Corsair iCUE / iCUE LINK", "Razer Chroma",
                 })
        {
            var titulo = pagina.Descendants(Xaml + "TextBlock")
                .Single(e => e.Attribute("Text")?.Value == nome);
            Assert.Contains("CardTitle", Estilo(titulo));
        }
        var orgb = pagina.Descendants(Xaml + "TextBlock").Single(e =>
            (e.Attribute("Text")?.Value ?? "").StartsWith("OpenRGB · MSI", StringComparison.Ordinal));
        Assert.Contains("CardTitle", Estilo(orgb));
    }
}
