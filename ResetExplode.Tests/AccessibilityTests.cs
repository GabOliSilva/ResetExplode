using System.Xml.Linq;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Acessibilidade da interface (leitor de tela e teclado): controles só com
/// ícone, campos sem rótulo visível e controles deslizantes precisam de nome
/// acessível; avisos e registros dinâmicos são regiões ao vivo educadas; os
/// estilos principais mostram o foco do teclado. Guarda estática sobre o
/// XAML, no mesmo estilo das guardas de contenção: não exige abrir a janela.
/// </summary>
public sealed class AccessibilityTests
{
    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2006/xaml";

    private static XDocument Load(string file) =>
        XDocument.Load(Path.Combine(GuardasContencaoTests.RaizPublica(), file));

    private static XElement ByName(XDocument doc, string name) =>
        doc.Descendants().Single(e => (string?)e.Attribute(X + "Name") == name);

    private static string? AccessibleName(XElement element) =>
        (string?)element.Attribute("AutomationProperties.Name");

    [Fact]
    public void BotoesSoComIcone_TemNomeAcessivel()
    {
        XDocument main = Load("MainWindow.xaml");
        // Botões da barra de título: o conteúdo é um glifo, sem texto.
        foreach (string name in new[] { "BtnTheme", "BtnMax" })
            Assert.False(string.IsNullOrWhiteSpace(AccessibleName(ByName(main, name))), name);
        string[] captionNames = main.Descendants(Xaml + "Button")
            .Select(AccessibleName)
            .Where(n => n != null)
            .Cast<string>()
            .ToArray();
        Assert.Contains("Minimizar janela", captionNames);
        Assert.Contains("Fechar janela", captionNames);
        // Botão de detalhes do painel nomeia o componente da linha.
        Assert.Contains(captionNames, n => n.Contains("Abrir detalhes de"));
    }

    [Fact]
    public void CamposESliders_TemNomeAcessivel()
    {
        XDocument main = Load("MainWindow.xaml");
        foreach (string name in new[]
                 {
                     "LightR", "LightG", "LightB", "LightBright", "LightSpeed",
                     "LightDiag", "LGameSearch", "LExtra", "SensorSearch",
                     "GameSearch", "ApiKeyBox", "OcPower", "OcLabel",
                     "TempLimit", "GpuTempLimit", "TxtDuration", "StressLog",
                 })
            Assert.False(string.IsNullOrWhiteSpace(AccessibleName(ByName(main, name))), name);
    }

    [Fact]
    public void Graficos_TemNomeEExplicacaoAcessiveis()
    {
        XDocument main = Load("MainWindow.xaml");
        foreach (string name in new[] { "DashChart", "DashRings" })
        {
            XElement canvas = ByName(main, name);
            Assert.False(string.IsNullOrWhiteSpace(AccessibleName(canvas)), name);
            Assert.False(string.IsNullOrWhiteSpace(
                (string?)canvas.Attribute("AutomationProperties.HelpText")), name);
        }
    }

    [Fact]
    public void AvisosDinamicos_SaoRegioesAoVivoEducadas()
    {
        XDocument main = Load("MainWindow.xaml");
        // Status com AnnounceTerminal nao pode ser regiao ao vivo:
        // o Narrador enfileirava o mesmo anuncio duas vezes (e o
        // SessionStatus, atualizado a cada amostra, inundava).
        foreach (string status in new[]
                 {
                     "HistorySummary", "ReportCompareSummary",
                     "NotebookStatus", "GuidedDiagnosisSummary",
                     "SessionStatus", "TitlePage", "PowerExperimentSummary",
                     "StressLog", "ReportPageStatus",
                 })
            Assert.Null(ByName(main, status)
                .Attribute("AutomationProperties.LiveSetting"));

        XDocument toast = Load("ToastWindow.xaml");
        // O toast não é região ao vivo (contêiner sem texto próprio não
        // anuncia); quem anuncia é a janela principal, via ToastRules.
        Assert.DoesNotContain(toast.Descendants(),
            e => e.Attribute("AutomationProperties.LiveSetting") != null);
        // O glifo do aviso não ganha nome próprio: título e texto já dizem tudo.
        Assert.Null(AccessibleName(ByName(toast, "TIcon")));
    }

    [Fact]
    public void Atualizacao_AnunciaInicioEMarcosSemRepetirDialogo()
    {
        string fonte = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "MainWindow.Update.cs"));
        Assert.Contains("AnnounceImmediate(", fonte);
        Assert.Contains("AnnounceProgress(", fonte);
        // Diálogo modal já anuncia: AnnounceTerminal imediatamente
        // antes do MessageBox com o mesmo texto repetia o erro.
        Assert.DoesNotContain("AnnounceTerminal(refusal);", fonte);
        Assert.Contains("else AnnounceTerminal(UpdateStatusText.Text);", fonte);
        Assert.Contains("else AnnounceTerminal(updateError);", fonte);
    }

    [Fact]
    public void BuscaCtrlK_AnunciaUmaVezSo()
    {
        // Abrir página pelo Ctrl+K alimentava quatro canais (status da
        // busca ao vivo na limpeza, título ao vivo, foco na navegação e
        // AnnounceTerminal). Fica o foco; limpeza programática não
        // reescreve o status.
        string busca = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "MainWindow.Search.cs"));
        Assert.DoesNotContain("AnnounceTerminal(", busca);
        Assert.Contains("_searchClearing", busca);
        Assert.Contains("ClearPageSearch();", busca);
    }

    [Fact]
    public void Atualizacao_ProgressoNaoInundaNarradorEBotaoSegueAcao()
    {
        XDocument main = Load("MainWindow.xaml");
        // Progresso do download muda a cada poucos MB: região ao vivo
        // aqui enfileiraria dezenas de anúncios. O desfecho terminal é
        // anunciado por AnnounceTerminal.
        Assert.Null(
            (string?)ByName(main, "UpdateStatusText").Attribute("AutomationProperties.LiveSetting"));
        string fonte = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "MainWindow.Update.cs"));
        // Conteúdo e nome acessível trocam juntos (SetActionState):
        // "CANCELAR DOWNLOAD" não pode continuar se chamando
        // "Verificar atualização…".
        Assert.Contains("SetActionState(BtnCheckUpdate, true", fonte);
        Assert.Contains("SetActionState(BtnCheckUpdate, false", fonte);
        Assert.DoesNotContain("BtnCheckUpdate.Content =", fonte);
        // Falha de rede tem catch próprio com texto em português, sem
        // escapar para o UnobservedTaskException global.
        Assert.Contains("catch (System.Net.Http.HttpRequestException", fonte);
    }

    [Fact]
    public void BuscaCtrlK_ItemNoPadraoESemFundoFixoNaJanela()
    {
        XDocument main = Load("MainWindow.xaml");
        // Era o único ListBox sem ItemContainerStyle: item padrão do
        // WPF, seleção quase invisível e sem foco no padrão do app.
        Assert.Equal("{StaticResource SearchItem}",
            (string?)ByName(main, "PageSearchResults").Attribute("ItemContainerStyle"));
        string theme = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "Theme.xaml"));
        Assert.Contains("x:Key=\"SearchItem\"", theme);
        // Fundo fixo em hex não acompanha tema/alto contraste (os
        // painéis de cena #050505 reprovavam AA no modo claro).
        string janela = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "MainWindow.xaml"));
        Assert.DoesNotContain("Background=\"#", janela);
    }

    [Fact]
    public void Painel_CartoesDeVidroENavegacaoComIndicador()
    {
        string janela = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "MainWindow.xaml"));
        // Painel inteiro no vidro do modelo aprovado: gráfico, desempenho,
        // componentes, anéis, eventos e saúde (6 cartões GlassCard na
        // página inicial, além de busca e rodapé da barra lateral).
        Assert.True(janela.Split("GlassCard").Length - 1 >= 8,
            "cartões GlassCard do painel");
        string theme = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "Theme.xaml"));
        // Selecionado se distingue do hover: na direção anterior era a
        // barrinha Accent de 3px; na pele Mac (acabamento oficial
        // congelado em 2026-12-19 19:03) era o preenchimento azul cheio
        // do item marcado contra o degrau neutro de vidro do hover —
        // famílias diferentes, distinção ainda mais forte. Na refação
        // da Visão geral (D1b, fatia Casca) o preenchimento do marcado
        // vira o degradê azul do mockup (NavActiveBrush): a guarda
        // muda de mecanismo, não de intenção.
        Assert.Contains("TargetName=\"bg\" Property=\"Background\" Value=\"{StaticResource NavActiveBrush}\"", theme);
        Assert.Contains("TargetName=\"bg\" Property=\"Background\" Value=\"{DynamicResource GlassSurface2}\"", theme);
        Assert.DoesNotContain("x:Name=\"bar\"", theme);
    }

    [Fact]
    public void PaginasInternas_CartoesDeVidroSemCartaoFosco()
    {
        string janela = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "MainWindow.xaml"));
        // Lote de vidro nas páginas com rolagem própria: dentro de cada
        // página, nenhum cartão fosco (CardBorder) pode voltar.
        // Todas as páginas no vidro, incluindo Benchmark/OC/Stress
        // (inversão de alerta em código guardada abaixo).
        foreach (string pagina in new[]
                 {
                     "PageHistory", "PageComponents", "PageDriver", "PageInteg",
                     "PageOverlay", "PageOptimize", "PageStartup",
                     "PageApps", "PageMakerPorts",
                     // Páginas Grid (rolagem interna): Sistema, Launcher,
                     // Sensores e Jogos também no vidro.
                     "PageSystem", "PageLauncher", "PageSensors",
                     "PageGames", "PageBench", "PageOc",
                     "PageStress",
                 })
        {
            int inicio = janela.IndexOf($"x:Name=\"{pagina}\"", StringComparison.Ordinal);
            Assert.True(inicio >= 0, pagina);
            int fim = janela.IndexOf("x:Name=\"Page", inicio + 1, StringComparison.Ordinal);
            string trecho = fim > inicio ? janela[inicio..fim] : janela[inicio..];
            Assert.DoesNotContain("CardBorder", trecho);
            // Camada de sofisticação (rodízio de 2026-12-23): os
            // cartões principais de algumas páginas viraram o
            // cartão ELEVADO (ElevatedCardFrame) — as duas formas
            // são o vidro da casa; o fosco (CardBorder) é o que
            // segue proibido.
            Assert.True(trecho.Contains("GlassCard") || trecho.Contains("ElevatedCardFrame"),
                pagina + " fora do vidro da casa");
        }
        // Energia e a seção Rede de Componentes usam o CardTemplate
        // do tema: vidro nele também.
        string theme = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "Theme.xaml"));
        int template = theme.IndexOf("x:Key=\"CardTemplate\"", StringComparison.Ordinal);
        Assert.True(template >= 0);
        // O CardTemplate é um dos cartões elevados da camada de
        // sofisticação: a raiz dele é o ElevatedCardFrame (o
        // vidro da casa na forma elevada).
        Assert.True(
            theme[template..(template + 300)].Contains("GlassCard")
            || theme[template..(template + 300)].Contains("ElevatedCardFrame"),
            "CardTemplate fora do vidro da casa");
        // Template das seções da GPU fica em Window.Resources, antes de
        // qualquer página: a guarda por trecho não o alcança.
        int gpuSection = janela.IndexOf("x:Key=\"GpuSection\"", StringComparison.Ordinal);
        Assert.True(gpuSection >= 0);
        Assert.Contains("GlassCard", janela[gpuSection..(gpuSection + 300)]);
        Assert.DoesNotContain("CardBorder", janela[gpuSection..(gpuSection + 300)]);
        // Cartão de alerta do Gargalo: sem alerta, o fundo local é
        // limpo para o vidro do estilo voltar (fundo fosco em código
        // passaria despercebido pela guarda do XAML acima).
        string codigo = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "MainWindow.xaml.cs"));
        Assert.Contains("BnLiveCard.ClearValue(Border.BackgroundProperty)", codigo);
        Assert.DoesNotContain("BnLiveCard.Background = alert ? Fg : Card", codigo);
        // Status do Stress: desde a frente S13 (decisão D-S13-1 da
        // especificação) a inversão do cartão foi substituída pela
        // pílula de estado da casa — o código não pode voltar a pintar
        // o StatusCard nem limpar o fundo dele; quem sinaliza é a
        // pílula StressStatusPill pelo tom puro de StressPresentation.
        Assert.DoesNotContain("StatusCard.Background", codigo);
        Assert.DoesNotContain("StatusCard.ClearValue", codigo);
        Assert.Contains("StressPresentation.StatusTone(text)", codigo);
        string oc = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "MainWindow.Oc.cs"));
        Assert.Contains("OcVerdictCard.ClearValue(Border.BackgroundProperty)", oc);
        Assert.DoesNotContain("OcVerdictCard.Background = (flag4 ? Card : Fg)", oc);
    }

    [Fact]
    public void ControlesDeLinha_TemNomeComOItem()
    {
        XDocument main = Load("MainWindow.xaml");
        // Interruptor sem texto visível precisa dizer de qual item é.
        foreach (XElement check in main.Descendants(Xaml + "CheckBox")
                     .Where(e => e.Attribute("Content") == null))
        {
            string? name = AccessibleName(check);
            Assert.False(string.IsNullOrWhiteSpace(name), check.ToString());
            Assert.Contains("Binding", name);
        }
        // Botões repetidos por linha nomeiam o item, começando pelo verbo.
        foreach (XElement button in main.Descendants(Xaml + "Button")
                     .Where(e => (string?)e.Attribute("Content") is
                         "REMOVER" or "INSTALAR" or "REINSTALAR" or "PÁGINA OFICIAL"))
        {
            string? name = AccessibleName(button);
            Assert.False(string.IsNullOrWhiteSpace(name), button.ToString());
            Assert.Contains("Binding", name);
            // O nome falado começa pelo verbo visível (StringFormat).
            Assert.Contains("StringFormat=" + (string)button.Attribute("Content")!, name);
        }
    }

    [Fact]
    public void AcoesGenericasRepetidas_TemNomeContextual()
    {
        XDocument main = Load("MainWindow.xaml");
        foreach (XElement button in main.Descendants(Xaml + "Button")
                     .Where(e => (string?)e.Attribute("Content") is
                         "INICIAR" or "ATUALIZAR" or "VERIFICAR" or "APLICAR"
                         or "PROCURAR" or "INSTALAR TODOS" or "JOGAR"))
        {
            string? name = AccessibleName(button);
            Assert.False(string.IsNullOrWhiteSpace(name), button.ToString());
            Assert.StartsWith((string)button.Attribute("Content")!, name);
            Assert.True(name!.Length > ((string)button.Attribute("Content")!).Length,
                "nome precisa do contexto: " + name);
        }
    }

    [Fact]
    public void BotaoComConteudoBinding_TemNomeAcessivelBinding()
    {
        XDocument main = Load("MainWindow.xaml");
        // Conteúdo via Binding escapa das guardas de texto fixo: o
        // rótulo pode se repetir entre itens (recomendações), então o
        // nome acessível também precisa vir de Binding contextual.
        foreach (XElement button in main.Descendants(Xaml + "Button")
                     .Where(e => ((string?)e.Attribute("Content") ?? "")
                         .Contains("Binding", StringComparison.Ordinal)))
        {
            string? name = AccessibleName(button);
            Assert.False(string.IsNullOrWhiteSpace(name), button.ToString());
            Assert.Contains("Binding", name);
        }
    }

    [Fact]
    public void EstilosPrincipais_MostramFocoDoTeclado()
    {
        string theme = File.ReadAllText(
            Path.Combine(GuardasContencaoTests.RaizPublica(), "Theme.xaml"));
        XDocument doc = XDocument.Parse(theme);
        foreach (string key in new[]
                 {
                     "PrimaryButton", "CaptionButton", "CloseButton", "NavItem",
                     "NavGroup", "TopTab", "Chip",
                 })
        {
            XElement style = doc.Descendants(Xaml + "Style")
                .Single(e => (string?)e.Attribute(X + "Key") == key);
            Assert.Contains(style.Descendants(Xaml + "Trigger"),
                t => (string?)t.Attribute("Property") == "IsKeyboardFocused");
        }
        // Interruptor, campo de texto, senha e slider são estilos implícitos.
        // O implícito é o sem x:Key: estilos nomeados do mesmo tipo (ex.:
        // SearchBox, TextBox nomeado do tema v2) não contam aqui.
        foreach (string target in new[] { "CheckBox", "TextBox", "PasswordBox", "Slider" })
        {
            XElement style = doc.Descendants(Xaml + "Style")
                .Single(e => (string?)e.Attribute("TargetType") == target
                             && e.Attribute(X + "Key") is null);
            Assert.Contains(style.Descendants(Xaml + "Trigger"),
                t => (string?)t.Attribute("Property") == "IsKeyboardFocused");
        }
        // Grupo do menu lateral precisa ser alcançável por teclado para
        // expandir/recolher; Focusable=False o tirava da navegação.
        XElement navGroup = doc.Descendants(Xaml + "Style")
            .Single(e => (string?)e.Attribute(X + "Key") == "NavGroup");
        Assert.DoesNotContain(navGroup.Elements(Xaml + "Setter"),
            s => (string?)s.Attribute("Property") == "Focusable"
                 && (string?)s.Attribute("Value") == "False");
    }

    [Fact]
    public void Slider_FocoDeTecladoApareceNoModelo()
    {
        // C-30: o gatilho de foco do Slider trocava o Background do
        // controle, mas nenhum elemento do modelo usa esse Background —
        // o gatilho disparava e nada aparecia. O foco precisa mirar
        // elementos nomeados do modelo (borda ao redor + anel do botão
        // deslizante), e a borda do botão precisa vir do modelo dele.
        XDocument theme = Load("Theme.xaml");
        // T4: os estilos de canal SliderR/SliderG/SliderB também têm
        // TargetType Slider — o estilo em exame é o implícito (sem x:Key),
        // que é quem carrega o modelo e o gatilho de foco.
        XElement slider = theme.Descendants(Xaml + "Style")
            .Single(e => (string?)e.Attribute("TargetType") == "Slider"
                         && e.Attribute(X + "Key") is null);
        // Nenhum gatilho de foco pode voltar a mirar uma propriedade
        // que o modelo não consome.
        Assert.DoesNotContain(slider.Descendants(Xaml + "Trigger"),
            t => (string?)t.Attribute("Property") == "IsKeyboardFocused"
                 && t.Elements(Xaml + "Setter").Any(s =>
                     (string?)s.Attribute("Property") == "Background"));
        var foco = slider.Descendants(Xaml + "Trigger")
            .Single(t => (string?)t.Attribute("Property") == "IsKeyboardFocused");
        var alvos = foco.Elements(Xaml + "Setter")
            .Select(s => (string?)s.Attribute("TargetName")).ToList();
        Assert.Contains("sliderFocus", alvos);
        Assert.Contains("sliderThumb", alvos);
        // O botão deslizante expõe a borda pelo próprio modelo: sem o
        // TemplateBinding, trocar BorderBrush nele também seria invisível.
        XElement thumb = theme.Descendants(Xaml + "Style")
            .Single(e => (string?)e.Attribute(X + "Key") == "SliderThumb");
        string thumbXaml = thumb.ToString();
        Assert.Contains("{TemplateBinding BorderBrush}", thumbXaml);
        Assert.Contains("{TemplateBinding BorderThickness}", thumbXaml);
    }

    [Fact]
    public void JanelaDeclaraIdiomaPtBr()
    {
        XNamespace xml = "http://www.w3.org/XML/1998/namespace";
        Assert.Equal("pt-BR", (string?)Load("MainWindow.xaml").Root!.Attribute(xml + "lang"));
    }

    [Fact]
    public void ListasETabelaDeSensoresTemNomeAcessivel()
    {
        XDocument main = Load("MainWindow.xaml");
        Assert.Equal("Categorias de informações do sistema", AccessibleName(ByName(main, "InfoCategories")));
        Assert.Equal("Jogos da biblioteca", AccessibleName(ByName(main, "LGameList")));
        Assert.Equal("Tabela de sensores", AccessibleName(ByName(main, "SensorGrid")));
        // Toda lista nomeada no XAML precisa de nome acessível: sem
        // ele o leitor anuncia os itens sem dizer de que lista são.
        foreach (XElement list in main.Descendants()
            .Where(e => e.Name.LocalName is "ItemsControl" or "ListBox")
            .Where(e => e.Attribute(X + "Name") is not null))
            Assert.False(string.IsNullOrWhiteSpace(AccessibleName(list)),
                (string?)list.Attribute(X + "Name"));
    }

    [Fact]
    public void TitulosDePaginaEMarcoDeNavegacao_SaoDeclarados()
    {
        // H1 visual sem HeadingLevel é invisível para navegação por
        // títulos; LandmarkType não existe no WPF, então a barra
        // lateral entra nomeada para ser achada pelo nome.
        XDocument theme = Load("Theme.xaml");
        XElement h1 = theme.Descendants(Xaml + "Style")
            .Single(e => (string?)e.Attribute(X + "Key") == "H1");
        Assert.Contains(h1.Elements(Xaml + "Setter"), e =>
            (string?)e.Attribute("Property") == "AutomationProperties.HeadingLevel"
            && (string?)e.Attribute("Value") == "Level1");
        XElement sidebar = ByName(Load("MainWindow.xaml"), "Sidebar");
        Assert.Equal("Navegação principal", AccessibleName(sidebar));
    }

    [Fact]
    public void TitulosDeSecao_SaoNivel2()
    {
        // Título de seção sem HeadingLevel some da navegação por
        // títulos: o estilo H2 nasce em nível 2 e os dois títulos de
        // seção do painel (Saúde do PC e Eventos recentes) declaram
        // o mesmo nível. (O terceiro, "Meu computador", era o título
        // do cartão My home, removido da Visão geral em 2026-12-19.)
        XDocument theme = Load("Theme.xaml");
        XElement h2 = theme.Descendants(Xaml + "Style")
            .Single(e => (string?)e.Attribute(X + "Key") == "H2");
        Assert.Contains(h2.Elements(Xaml + "Setter"), e =>
            (string?)e.Attribute("Property") == "AutomationProperties.HeadingLevel"
            && (string?)e.Attribute("Value") == "Level2");
        XDocument main = Load("MainWindow.xaml");
        foreach (string titulo in new[] { "Saúde do PC", "Eventos recentes" })
        {
            XElement el = main.Descendants(Xaml + "TextBlock")
                .Single(e => (string?)e.Attribute("Text") == titulo);
            Assert.Equal("Level2", (string?)el.Attribute("AutomationProperties.HeadingLevel"));
        }
    }

    [Fact]
    public void ChipsEstaticos_TemNomeComContextoDoGrupo()
    {
        // "Padrão", "60" e "Alto" sozinhos não dizem de que escolha
        // são: todo chip de grupo carrega o contexto no nome.
        XDocument main = Load("MainWindow.xaml");
        foreach (XElement chip in main.Descendants(Xaml + "RadioButton")
            .Where(e => e.Attribute("GroupName") is not null))
        {
            string? name = AccessibleName(chip);
            Assert.False(string.IsNullOrWhiteSpace(name),
                (string?)chip.Attribute("Content"));
            Assert.Contains("(", name);
        }
    }

    [Fact]
    public void NavegacaoPrincipal_ItensTemNomeAcessivelSemGlifo()
    {
        // Conteúdo é StackPanel com glifo de ícone + rótulo: sem nome
        // declarado o Narrador pode anunciar vazio ou o glifo.
        XDocument main = Load("MainWindow.xaml");
        var nav = main.Descendants(Xaml + "RadioButton")
            .Where(e => ((string?)e.Attribute(X + "Name") ?? "")
                .StartsWith("Nav", StringComparison.Ordinal))
            .ToList();
        Assert.True(nav.Count >= 20, nav.Count.ToString());
        foreach (XElement item in nav)
        {
            string? name = AccessibleName(item);
            Assert.False(string.IsNullOrWhiteSpace(name),
                (string?)item.Attribute(X + "Name"));
            Assert.DoesNotContain(name!, c => c >= '\uE000' && c <= '\uF8FF');
        }
        XElement corrigir = main.Descendants(Xaml + "Button")
            .Single(e => (string?)e.Attribute("Content") == "CORRIGIR");
        Assert.Equal("CORRIGIR sensores da CPU", AccessibleName(corrigir));
        // S4: os filtros do historico viraram radios do segmentado
        // (SegItem com Checked), nao botoes com Click; a exigencia de
        // nome acessivel "Filtrar histórico: ..." segue a mesma.
        foreach (XElement filtro in main.Descendants(Xaml + "RadioButton")
                     .Where(e => (string?)e.Attribute("Checked") == "HistoryFilter_Checked"))
            Assert.StartsWith("Filtrar histórico:", AccessibleName(filtro));
    }

    [Fact]
    public void RestaurarFoco_PainelFocaDescendenteMarcado()
    {
        string janela = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "MainWindow.xaml.cs"));
        Assert.Contains("ToggleButton { IsChecked: true }", janela);
        Assert.Contains("Descendants(element)", janela);
    }

    [Fact]
    public void BarrasDeProgresso_SaoConsultaveisComNomeEPercentual()
    {
        XDocument main = Load("MainWindow.xaml");
        string[] bars =
        {
            "NetProgress", "DrvProgress", "BenchProgress", "GbProgress",
            "RtProgress", "SimProgress", "MemProgress", "DiskProgress",
            "AppsProgress", "OcProgress",
        };
        foreach (string name in bars)
        {
            XElement bar = ByName(main, name);
            Assert.Equal("ProgressBar", bar.Name.LocalName);
            Assert.False(string.IsNullOrWhiteSpace(AccessibleName(bar)), name);
            Assert.Equal("0", (string?)bar.Attribute("Minimum"));
            Assert.Equal("100", (string?)bar.Attribute("Maximum"));
        }
        // Nenhuma barra decorativa de escala volta a esconder o avanço.
        Assert.DoesNotContain(main.Descendants(Xaml + "ScaleTransform"),
            e => ((string?)e.Attribute(X + "Name") ?? "").EndsWith("Progress", StringComparison.Ordinal));
    }

    [Fact]
    public void BotoesQueMudamDeFuncao_TemNomeInicialEContextoNosDuplicados()
    {
        XDocument main = Load("MainWindow.xaml");
        Assert.Equal("TESTAR rede", AccessibleName(ByName(main, "BtnNetTest")));
        Assert.Equal("Iniciar análise de gargalo", AccessibleName(ByName(main, "BtnBnSession")));
        // S3 (ficha do Overclock #18): o nome acessível do botão da
        // verificação segue a caixa-sentença dos botões da página —
        // a asserção é a mesma (nome inicial exato do botão que muda
        // de função), só o texto esperado acompanha a nova forma.
        Assert.Equal("Iniciar verificação de estabilidade", AccessibleName(ByName(main, "BtnOcCheck")));
        // S14 (ficha de Instalar apps #07/#21): o nome acessível do
        // botão de instalar segue a caixa-sentença dos botões da
        // página — a asserção é a mesma (nome inicial exato do botão
        // que muda de função), só o texto esperado acompanha a nova
        // forma (precedente S3, acima).
        Assert.Equal("Instalar selecionados aplicativos", AccessibleName(ByName(main, "BtnAppsInstall")));
        // Conteúdo duplicado precisa de nome com contexto, sem repetir igual.
        foreach (string content in new[] { "RESET OTIMIZA", "Restaurar removidos" })
        {
            string[] names = main.Descendants(Xaml + "Button")
                .Where(e => (string?)e.Attribute("Content") == content)
                .Select(AccessibleName).Cast<string>().ToArray();
            Assert.True(names.Length >= 2, content);
            Assert.All(names, n => Assert.False(string.IsNullOrWhiteSpace(n)));
            Assert.Equal(names.Length, names.Distinct().Count());
        }
    }

    [Fact]
    public void GraficosRestantes_TemNomeEExplicacao()
    {
        XDocument main = Load("MainWindow.xaml");
        foreach (string name in new[] { "BnBalanceCanvas", "TempChart", "BenchImage", "SimImage" })
        {
            XElement el = ByName(main, name);
            Assert.False(string.IsNullOrWhiteSpace(AccessibleName(el)), name);
            Assert.False(string.IsNullOrWhiteSpace(
                (string?)el.Attribute("AutomationProperties.HelpText")), name);
        }
        // Qualquer divisória arrastável tem nome acessível. A única
        // que existia era a do Stress, REMOVIDA pela Refação do Stress
        // (spec executável PARTE C.2: incompatível com a linha do
        // registro em Auto) — a régua vale para qualquer splitter
        // futuro, sem exigir que um exista.
        Assert.All(main.Descendants(Xaml + "GridSplitter"),
            e => Assert.False(string.IsNullOrWhiteSpace(AccessibleName(e))));
    }

    [Fact]
    public void JanelasAuxiliares_DeclaramIdiomaPtBr()
    {
        XNamespace xml = "http://www.w3.org/XML/1998/namespace";
        foreach (string file in new[] { "OverlayWindow.xaml", "ToastWindow.xaml" })
            Assert.Equal("pt-BR", (string?)Load(file).Root!.Attribute(xml + "lang"));
    }

    [Fact]
    public void FocoVisivel_ItensDeListaETabela()
    {
        XDocument theme = XDocument.Parse(File.ReadAllText(
            Path.Combine(GuardasContencaoTests.RaizPublica(), "Theme.xaml")));
        XElement plain = theme.Descendants(Xaml + "Style")
            .Single(e => (string?)e.Attribute(X + "Key") == "PlainItem");
        Assert.Contains(plain.Descendants(Xaml + "Trigger"),
            t => (string?)t.Attribute("Property") == "IsKeyboardFocused");
        foreach (string target in new[] { "DataGridCell", "DataGridRow" })
        {
            XElement style = theme.Descendants(Xaml + "Style")
                .Single(e => (string?)e.Attribute("TargetType") == target);
            Assert.Contains(style.Descendants(Xaml + "Trigger"),
                t => ((string?)t.Attribute("Property") ?? "").StartsWith("IsKeyboardFocus", StringComparison.Ordinal));
        }
    }

    [Fact]
    public void BotoesDinamicos_TemNomeAcessivel()
    {
        string raiz = GuardasContencaoTests.RaizPublica();
        Assert.Contains("AutomationProperties.SetName(btn, $\"Cor {name}\")",
            File.ReadAllText(Path.Combine(raiz, "MainWindow.Integ.cs")));
        Assert.Contains("AutomationProperties.SetName(b, $\"Adicionar {label}: {hint}\")",
            File.ReadAllText(Path.Combine(raiz, "MainWindow.Launcher.cs")));
        // JOGAR/PARAR ACOMPANHAMENTO nomeia o jogo e anuncia o início:
        // era o único botão iniciar/parar trocando Content na mão.
        string launcher = File.ReadAllText(Path.Combine(raiz, "MainWindow.Launcher.cs"));
        Assert.Contains("SetActionState(BtnPlay", launcher);
        Assert.Contains("PlayName(g.Name, tracking: true)", launcher);
        Assert.Contains("PlayStartAnnounce(g.Name)", launcher);
        // Chips dinâmicos com o contexto da escolha, como os estáticos.
        string main = File.ReadAllText(Path.Combine(raiz, "MainWindow.xaml.cs"));
        Assert.Contains("(placa de vídeo)", main);
        Assert.Contains("(categoria de sensor)", main);
        Assert.Contains("(unidade do benchmark de disco)",
            File.ReadAllText(Path.Combine(raiz, "MainWindow.Disks.cs")));
        Assert.Contains("(teto de clock)",
            File.ReadAllText(Path.Combine(raiz, "MainWindow.Oc.cs")));
    }

    [Fact]
    public void AnunciadorDeProgresso_RegiaoAoVivoEducada()
    {
        XElement announcer = ByName(Load("MainWindow.xaml"), "ProgressAnnouncer");
        Assert.Equal("Polite",
            (string?)announcer.Attribute("AutomationProperties.LiveSetting"));
    }

    [Fact]
    public void TarefasDeDrivers_AnunciamDesfecho()
    {
        // Status visual não é região ao vivo: sem AnnounceTerminal o leitor
        // de tela não sabe que verificar/instalar/backup terminou ou falhou.
        string raiz = GuardasContencaoTests.RaizPublica();
        string driver = File.ReadAllText(Path.Combine(raiz, "MainWindow.Driver.cs"));
        string maker = File.ReadAllText(Path.Combine(raiz, "MainWindow.Maker.cs"));
        Assert.True(driver.Split("AnnounceTerminal(").Length - 1 >= 10,
            "MainWindow.Driver.cs perdeu anúncio de desfecho");
        Assert.True(maker.Split("AnnounceTerminal(").Length - 1 >= 6,
            "MainWindow.Maker.cs perdeu anúncio de desfecho");
    }

    [Fact]
    public void BuscaCtrlK_TextoDigitadoVisivelEBarraRolaNosDoisSentidos()
    {
        // Defeitos reais de validação (2026-12-14): caracteres invisíveis
        // na busca Ctrl+K (altura fixa + host centrado recortava a linha;
        // seleção translúcida diluía o contraste) e rolagem que não descia
        // pelo clique na trilha (template sem botões de página).
        string raiz = GuardasContencaoTests.RaizPublica();
        string tema = File.ReadAllText(Path.Combine(raiz, "Theme.xaml"));
        Assert.DoesNotContain(
            "PART_ContentHost\" Margin=\"{TemplateBinding Padding}\" VerticalAlignment=\"Center\"", tema);
        Assert.Equal(2, tema.Split("SelectionOpacity\" Value=\"1\"").Length - 1);
        foreach (string comando in new[]
                 { "ScrollBar.PageUpCommand", "ScrollBar.PageDownCommand",
                   "ScrollBar.PageLeftCommand", "ScrollBar.PageRightCommand" })
            Assert.Contains(comando, tema);
        Assert.Contains("MinHeight=\"28\"", tema);
        Assert.Contains("MinWidth=\"28\"", tema);
        XElement busca = ByName(Load("MainWindow.xaml"), "PageSearchBox");
        Assert.Null(busca.Attribute("Height"));
        // Altura mínima da caixa: 34 na base; o shell v2 subiu para 36
        // junto da barra superior maior (44 -> 48) — o que a guarda
        // protege é a linha do texto nunca ser recortada.
        Assert.Equal("36", (string?)busca.Attribute("MinHeight"));
    }

    [Fact]
    public void GargaloUsbLauncher_AnunciamDesfecho()
    {
        string raiz = GuardasContencaoTests.RaizPublica();
        string main = File.ReadAllText(Path.Combine(raiz, "MainWindow.xaml.cs"));
        string launcher = File.ReadAllText(Path.Combine(raiz, "MainWindow.Launcher.cs"));
        Assert.Contains("AnnounceProgress(\"Análise de gargalo\"", main);
        Assert.Contains("AnnounceTerminal(\"Análise de gargalo cancelada.\")", main);
        Assert.Contains("Análise de gargalo concluída.", main);
        Assert.True(main.Split("AnnounceTerminal(UsbResult.Text)").Length - 1 >= 4,
            "ações USB/COM perderam anúncio de desfecho");
        Assert.True(launcher.Split("AnnounceTerminal(").Length - 1 >= 5,
            "MainWindow.Launcher.cs perdeu anúncio de desfecho");
    }

    [Fact]
    public void TarefasLongas_AnunciamInicioCancelamentoERecusa()
    {
        // Entre o clique e o primeiro marco (25%) não pode haver silêncio:
        // início, cancelamento e recusa por outro teste são anunciados na
        // hora, e o benchmark de disco ganhou marcos como os demais.
        string raiz = GuardasContencaoTests.RaizPublica();
        (string Arquivo, int Minimo)[] esperados =
        {
            ("MainWindow.xaml.cs", 10), ("MainWindow.Rt.cs", 4),
            ("MainWindow.Net.cs", 3), ("MainWindow.Disks.cs", 4),
            ("MainWindow.DiskScan.cs", 4), ("MainWindow.Oc.cs", 3),
            ("MainWindow.Apps.cs", 3),
        };
        foreach (var (arquivo, minimo) in esperados)
        {
            string texto = File.ReadAllText(Path.Combine(raiz, arquivo));
            Assert.True(texto.Split("AnnounceImmediate(").Length - 1 >= minimo,
                $"{arquivo} perdeu anúncio imediato de início/cancelamento/recusa");
        }
        string discos = File.ReadAllText(Path.Combine(raiz, "MainWindow.Disks.cs"));
        Assert.Contains("AnnounceProgress(\"Benchmark de disco\"", discos);
        string apps = File.ReadAllText(Path.Combine(raiz, "MainWindow.Apps.cs"));
        Assert.Contains("DisableKeepingFocus(BtnAppsInstall)", apps);
        Assert.Contains("EnableRestoringFocus(BtnAppsInstall)", apps);
    }

    [Fact]
    public void Iluminacao_AnunciaConexaoControleEDesfecho()
    {
        // A página de iluminação não tinha nenhum anúncio: conexão,
        // download do SDK, ativar/devolver controle e recusas eram só
        // visuais. Anúncio só quando veio do clique, não da abertura.
        string integ = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "MainWindow.Integ.cs"));
        Assert.True(integ.Split("AnnounceTerminal(").Length - 1 >= 7,
            "MainWindow.Integ.cs perdeu anúncio de desfecho");
        Assert.True(integ.Split("AnnounceImmediate(").Length - 1 >= 4,
            "MainWindow.Integ.cs perdeu anúncio imediato");
        Assert.Contains("ConnectAllAsync(anunciar: true)", integ);
        Assert.Contains("DisableKeepingFocus(BtnLightConnect)", integ);
    }

    [Fact]
    public void AjustesInicializacaoEAtualizacoes_AnunciamResultado()
    {
        // Resultado de ajuste/inicialização/seleção em massa e atualização
        // pedida pelo clique eram só visuais; atualização automática ao
        // abrir a página continua silenciosa.
        string raiz = GuardasContencaoTests.RaizPublica();
        string main = File.ReadAllText(Path.Combine(raiz, "MainWindow.xaml.cs"));
        Assert.Contains("AnnounceTerminal($\"{t.Title}: {t.Status}\")", main);
        string startup = File.ReadAllText(Path.Combine(raiz, "MainWindow.Startup.cs"));
        Assert.True(startup.Split("AnnounceTerminal(").Length - 1 >= 5,
            "MainWindow.Startup.cs perdeu anúncio de resultado");
        string apps = File.ReadAllText(Path.Combine(raiz, "MainWindow.Apps.cs"));
        Assert.Contains("aplicativo selecionado", apps);
        Assert.Contains("Nenhum aplicativo selecionado.", apps);
        string launcher = File.ReadAllText(Path.Combine(raiz, "MainWindow.Launcher.cs"));
        Assert.Contains("DisableKeepingFocus(BtnScanGames)", launcher);
        Assert.Contains("DisableKeepingFocus(BtnSteamApply)", launcher);
        string discos = File.ReadAllText(Path.Combine(raiz, "MainWindow.Disks.cs"));
        Assert.Contains("RefreshDiskHealthAsync(anunciar: true)", discos);
        string rede = File.ReadAllText(Path.Combine(raiz, "MainWindow.Net.cs"));
        Assert.Contains("RefreshEnergyAsync(anunciar: true)", rede);
    }

    [Fact]
    public void DriversEMaker_AnunciamInicioEMarcos()
    {
        string raiz = GuardasContencaoTests.RaizPublica();
        string driver = File.ReadAllText(Path.Combine(raiz, "MainWindow.Driver.cs"));
        Assert.Contains("AnnounceProgress(_drvTask", driver);
        Assert.True(driver.Split("AnnounceImmediate(").Length - 1 >= 5,
            "MainWindow.Driver.cs perdeu anúncio de início");
        string maker = File.ReadAllText(Path.Combine(raiz, "MainWindow.Maker.cs"));
        Assert.True(maker.Split("AnnounceImmediate(").Length - 1 >= 7,
            "MainWindow.Maker.cs perdeu anúncio de início/recusa");
        Assert.True(maker.Split("AnnounceTerminal(").Length - 1 >= 9,
            "MainWindow.Maker.cs perdeu anúncio de desfecho");
    }

    [Fact]
    public void OverlayRelatorioEOtimizacao_Anunciam()
    {
        string raiz = GuardasContencaoTests.RaizPublica();
        string main = File.ReadAllText(Path.Combine(raiz, "MainWindow.xaml.cs"));
        Assert.Contains("Overlay ligado.", main);
        Assert.Contains("Overlay desligado.", main);
        Assert.Contains("Otimização iniciada.", main);
        Assert.Contains("AnnounceImmediate(StressHint.Text)", main);
        Assert.Contains("Lista de programas atualizada", main);
        string discos = File.ReadAllText(Path.Combine(raiz, "MainWindow.Disks.cs"));
        Assert.Contains("Gerando o relatório…", discos);
        Assert.Contains("AnnounceTerminal(SystemSub.Text)", discos);
    }

    [Fact]
    public void BotaoFocado_NaoDesabilitaDireto()
    {
        // Desabilitar direto o botão clicado derruba o foco de teclado:
        // o caminho é DisableKeepingFocus/EnableRestoringFocus. Restam só
        // exceção auditada: contenção do OC (botões vizinhos de disco
        // também passam pelos helpers desde a Acessibilidade 42).
        string raiz = GuardasContencaoTests.RaizPublica();
        var permitidos = new HashSet<string>
        {
            "MainWindow.Oc.cs:BtnOcApply",
        };
        foreach (string arquivo in Directory.GetFiles(raiz, "MainWindow*.cs"))
            foreach (string linha in File.ReadLines(arquivo))
            {
                var m = System.Text.RegularExpressions.Regex.Match(
                    linha, @"(Btn\w+)\.IsEnabled = false");
                if (!m.Success) continue;
                string chave = $"{Path.GetFileName(arquivo)}:{m.Groups[1].Value}";
                Assert.True(permitidos.Contains(chave),
                    $"{chave} desabilita direto; use DisableKeepingFocus");
            }
    }

    [Fact]
    public void PainelFocado_NaoDesabilitaDiretoEGraficoTemNome()
    {
        // Foco dentro de painel (chip/slider) caía ao desabilitar direto:
        // painel também passa por SetEnabledKeepingFocus. Exceção auditada:
        // RamFractionPanel segue o checkbox (foco fica no checkbox).
        string raiz = GuardasContencaoTests.RaizPublica();
        foreach (string arquivo in Directory.GetFiles(raiz, "MainWindow*.cs"))
            foreach (string linha in File.ReadLines(arquivo))
            {
                var m = System.Text.RegularExpressions.Regex.Match(
                    linha, @"(\w+Panel)\.IsEnabled =");
                if (!m.Success || m.Groups[1].Value == "RamFractionPanel") continue;
                Assert.Fail($"{Path.GetFileName(arquivo)}: {m.Groups[1].Value} desabilita direto; use SetEnabledKeepingFocus");
            }
        // Todo Canvas (gráfico) nomeado para leitor de tela, sem lista
        // fechada: gráfico novo sem nome quebra aqui.
        string xaml = File.ReadAllText(Path.Combine(raiz, "MainWindow.xaml"));
        foreach (System.Text.RegularExpressions.Match m in
                 System.Text.RegularExpressions.Regex.Matches(xaml, @"<Canvas[^>]*>"))
            Assert.Contains("AutomationProperties.Name", m.Value);
        Assert.Contains("Predefinição do overlay aplicada",
            File.ReadAllText(Path.Combine(raiz, "MainWindow.Overlay.cs")));
    }

    [Fact]
    public void ConfirmacaoSimNao_PadraoSeguroEDono()
    {
        // Enter/Espaço num diálogo Sim/Não nunca pode confirmar a ação
        // (apagar histórico, fechar programas, remover driver): o botão
        // padrão é Não (Cancelar no Sim/Não/Cancelar) e todo diálogo tem
        // dono, para não ficar atrás da janela nem devolver foco errado.
        string raiz = GuardasContencaoTests.RaizPublica();
        foreach (string arquivo in Directory.GetFiles(raiz, "MainWindow*.cs"))
        {
            string fonte = File.ReadAllText(arquivo);
            foreach (System.Text.RegularExpressions.Match m in
                     System.Text.RegularExpressions.Regex.Matches(fonte,
                         @"MessageBoxButton\.YesNo(?!Cancel)[^)]*\)"))
                Assert.True(m.Value.Contains("MessageBoxResult.No", StringComparison.Ordinal),
                    $"{Path.GetFileName(arquivo)}: YesNo sem padrão Não: {m.Value}");
            foreach (System.Text.RegularExpressions.Match m in
                     System.Text.RegularExpressions.Regex.Matches(fonte,
                         @"MessageBoxButton\.YesNoCancel[^)]*\)"))
                Assert.True(m.Value.Contains("MessageBoxResult.Cancel", StringComparison.Ordinal),
                    $"{Path.GetFileName(arquivo)}: YesNoCancel sem padrão Cancelar");
            Assert.DoesNotContain("MessageBox.Show(", fonte.Replace("MessageBox.Show(this", ""));
            Assert.DoesNotContain(".ShowDialog()", fonte);
        }
    }

    [Fact]
    public void BotaoPararQueSomeEIsEnabledPorExpressao_PreservamFoco()
    {
        // PARAR colapsando ao fim da tarefa derrubava o foco de quem
        // navegava por teclado; IsEnabled = <expressão> escapava da
        // guarda antiga (só casava o literal false).
        string raiz = GuardasContencaoTests.RaizPublica();
        foreach (string arquivo in Directory.GetFiles(raiz, "MainWindow*.cs"))
        {
            string fonte = File.ReadAllText(arquivo);
            Assert.DoesNotContain("Stop.Visibility = busy", fonte);
            foreach (System.Text.RegularExpressions.Match m in
                     System.Text.RegularExpressions.Regex.Matches(fonte,
                         @"(Btn\w+)\.IsEnabled\s*="))
            {
                string chave = $"{Path.GetFileName(arquivo)}:{m.Groups[1].Value}";
                Assert.True(chave is "MainWindow.Oc.cs:BtnOcApply"
                        or "MainWindow.Integ.cs:BtnLightSdk",
                    $"{chave} atribui IsEnabled direto; use SetEnabledKeepingFocus");
            }
        }
        Assert.Contains("HideKeepingFocus(BtnDrvStop, BtnDrvScan)",
            File.ReadAllText(Path.Combine(raiz, "MainWindow.Driver.cs")));
        Assert.Contains("HideKeepingFocus(BtnMakerStop, BtnMakerScan)",
            File.ReadAllText(Path.Combine(raiz, "MainWindow.Maker.cs")));
    }
}

public sealed class BuscaFpsCanceladaTests
{
    [Fact]
    public void ErroDaBuscaVelha_NaoSobrescreveANova()
    {
        string fonte = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "MainWindow.xaml.cs")).Replace("\r\n", "\n");
        Assert.Contains(
            "if (ct.IsCancellationRequested) return;\n                row.Set(row.Fps",
            fonte);
    }
}

public sealed class StressAnuncioTests
{
    [Fact]
    public void Stress_AnunciaInicioMarcosEDesfechoNoCanalGlobal()
    {
        string fonte = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "MainWindow.xaml.cs"));
        Assert.Contains("AnnounceProgress(\"Teste de estresse\"", fonte);
        Assert.Contains("AnnounceTerminal(stopLog);", fonte);
        Assert.Contains("AnnounceImmediate(\"Teste de estresse iniciado.", fonte);
    }
}

public sealed class SessaoFocoTests
{
    [Fact]
    public void GravarFocaMarcador_PararFocaExportar()
    {
        string fonte = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "MainWindow.History.cs"));
        Assert.Contains("if (!automatic && hadFocus) BtnSessionMark.Focus();", fonte);
        Assert.Contains("BtnSessionExport.Focus();", fonte);
    }
}

public sealed class AnunciosFaltantesTests
{
    [Fact]
    public void IniciosELauncher_NaoSaoSilenciosos()
    {
        string raiz = GuardasContencaoTests.RaizPublica();
        string oc = File.ReadAllText(Path.Combine(raiz, "MainWindow.Oc.cs"));
        Assert.Contains("Auditando a energia (somente leitura)", oc);
        Assert.Contains("Verificando a prontidão de evidência", oc);
        string maker = File.ReadAllText(Path.Combine(raiz, "MainWindow.Maker.cs"));
        Assert.Contains("BtnMakerRestore.Focus();", maker);
        string launcher = File.ReadAllText(Path.Combine(raiz, "MainWindow.Launcher.cs"));
        Assert.Contains("já estava presente", launcher);
        Assert.Contains("Programa auxiliar adicionado:", launcher);
        Assert.Contains("_launcherSearchEmptyAnnounced", launcher);
        string main = File.ReadAllText(Path.Combine(raiz, "MainWindow.xaml.cs"));
        Assert.Contains("_gameSearchEmptyAnnounced", main);
    }
}

public sealed class UpdateAnnounceGuardTests
{
    [Fact]
    public void DownloadConcluido_NaoAnunciaAntesDoModal()
    {
        string source = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "MainWindow.Update.cs"));
        int start = source.IndexOf("baixada e conferida (SHA-256)", StringComparison.Ordinal);
        int modal = source.IndexOf("MessageBoxResult install", StringComparison.Ordinal);
        Assert.True(start >= 0 && modal > start);
        Assert.DoesNotContain("AnnounceTerminal(", source[start..modal]);
    }
}

public sealed class FocusReturnGuardTests
{
    private static string Source(string file) => File.ReadAllText(
        Path.Combine(GuardasContencaoTests.RaizPublica(), file));

    [Fact]
    public void Busca_LimpaFocoAnteriorAoConsumirESair()
    {
        string search = Source("MainWindow.Search.cs");
        Assert.Contains("_focusBeforeSearch = null", search);
    }

    [Fact]
    public void PararSessao_FocoTemDestinoSemAmostrasENosRadios()
    {
        string history = Source("MainWindow.History.cs");
        Assert.Contains("RdoMarkerGeral.IsKeyboardFocusWithin", history);
        Assert.Contains("BtnSessionStart.Focus()", history);
    }
}

public sealed class AlertAnnouncerGuardTests
{
    [Fact]
    public void AlertaUrgente_CanalAssertivoProprio()
    {
        string xaml = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "MainWindow.xaml"));
        Assert.Contains("AlertAnnouncer", xaml);
        Assert.Equal(1, xaml.Split("LiveSetting=\"Assertive\"").Length - 1);
        string code = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "MainWindow.xaml.cs"));
        Assert.Contains("AnnounceAlert(ToastRules.Announcement(title, text))", code);
    }
}

