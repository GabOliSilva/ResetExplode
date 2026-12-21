using System.Globalization;
using System.Xml.Linq;
using LibreHardwareMonitor.Hardware;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Guarda da frente SENSORES DO ZERO (spec aprovada por Gabriel em
/// 2026-12-20, com a Emenda dos grupos recolhíveis do mesmo dia):
/// cobre os critérios binários do §9 da spec e os (a)–(e) da emenda.
/// Estrutura em 3 camadas: composição da página (XAML), comportamento
/// puro (tradução, faixa, estado curto, busca) e fiação no
/// code-behind (texto). O que é visual de verdade (altura do cartão
/// renderizado, contraste, rolagem) NÃO se prova aqui — fica para a
/// conferência visual no PC do Gabriel contra o mockup v2.
/// A cultura é fixada em pt-BR porque a faixa mín./máx. usa a vírgula
/// decimal da casa.
/// </summary>
public sealed class SensoresDoZeroTests : IDisposable
{
    private readonly CultureInfo _previous = CultureInfo.CurrentCulture;

    public SensoresDoZeroTests() =>
        CultureInfo.CurrentCulture = new CultureInfo("pt-BR");

    public void Dispose() => CultureInfo.CurrentCulture = _previous;

    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2006/xaml";

    private static XDocument Janela() =>
        XDocument.Load(Path.Combine(Raiz, "MainWindow.xaml"));

    private static XElement Pagina(XDocument janela) =>
        janela.Descendants(Xaml + "Grid")
            .Single(e => e.Attribute(X + "Name")?.Value == "PageSensors");

    private static XElement PorNome(XElement raiz, string nome) =>
        raiz.Descendants()
            .Single(e => e.Attribute(X + "Name")?.Value == nome);

    private static XElement Cartao(XDocument janela) =>
        janela.Descendants(Xaml + "DataTemplate")
            .Single(e => e.Attribute(X + "Key")?.Value == "SensorCardTemplate");

    private static string Codigo(string arquivo) =>
        File.ReadAllText(Path.Combine(Raiz, arquivo));

    // ---------- §9.1 — página em 3 linhas, rolagem única ----------

    [Fact]
    public void Pagina_TresLinhasEUmaRolagemSo()
    {
        var pagina = Pagina(Janela());
        var linhas = pagina.Elements(Xaml + "Grid.RowDefinitions")
            .Elements(Xaml + "RowDefinition").ToList();
        Assert.Equal(3, linhas.Count);
        var rolagens = pagina.Descendants(Xaml + "ScrollViewer").ToList();
        Assert.Single(rolagens);
        Assert.Equal("2", rolagens[0].Attribute("Grid.Row")?.Value);
    }

    // ---------- §9.2 — sessão como expansor no fim da página ----------

    [Fact]
    public void Sessao_EhOUltimoElementoDaRolagem()
    {
        string texto = Pagina(Janela()).ToString();
        int grade = texto.IndexOf("x:Name=\"SensorGrid\"", StringComparison.Ordinal);
        int vazio = texto.IndexOf("x:Name=\"SensorEmpty\"", StringComparison.Ordinal);
        int sessao = texto.IndexOf("x:Name=\"SessionCard\"", StringComparison.Ordinal);
        Assert.True(grade >= 0 && vazio > grade && sessao > vazio,
            "ordem na rolagem: grade, estado vazio, cartão da sessão por último");
        var cartaoSessao = PorNome(Pagina(Janela()), "SessionCard");
        Assert.Equal("0,26,0,0", cartaoSessao.Attribute("Margin")?.Value);
    }

    [Fact]
    public void Sessao_CabecalhoComEstadoCurtoECorpoRecolhido()
    {
        var pagina = Pagina(Janela());
        var expansor = PorNome(pagina, "SessionExpander");
        Assert.Equal("ToggleButton", expansor.Name.LocalName);
        Assert.Equal("Gravação de sessão de sensores",
            expansor.Attribute("AutomationProperties.Name")?.Value);
        Assert.Contains("Click=\"SessionExpander_Click\"", Pagina(Janela()).ToString());
        // Título em padrão de seção e o estado curto sempre visível.
        var textos = pagina.Descendants(Xaml + "TextBlock").ToList();
        Assert.Contains(textos, e => e.Attribute("Text")?.Value == "Gravação de sessão"
            && e.Attribute("FontSize")?.Value == "15");
        var curto = PorNome(pagina, "SessionShortStatus");
        Assert.Equal("14", curto.Attribute("FontSize")?.Value);
        // O corpo nasce recolhido e abre pelo alternador.
        var corpo = PorNome(pagina, "SessionBody");
        string estilo = corpo.Element(Xaml + "Border.Style")?.ToString() ?? "";
        Assert.Contains("Collapsed", estilo);
        Assert.Contains("SessionExpander", estilo);
    }

    [Fact]
    public void Sessao_GravarSoEhPrimarioComExpansorAberto()
    {
        string historico = Codigo("MainWindow.History.cs");
        Assert.Contains("SessionExpander.IsChecked == true", historico);
        Assert.Contains("UpdateSessionShortStatus", historico);
        Assert.Contains("SessionPresentation.ShortText", historico);
        // Recuperada: nasce aberta e anunciada no estado curto.
        Assert.Contains("_sessionRecoveredPending = true", historico);
        Assert.Contains("SessionExpander.IsChecked = true", historico);
    }

    [Theory]
    [InlineData(true, 65, false, 10, "Gravando · 01:05")]
    [InlineData(false, 0, true, 10, "Sessão recuperada aguardando exportação")]
    [InlineData(false, 0, false, 10, "Parada · sessão pronta para exportar")]
    [InlineData(false, 0, false, 0, "Parada · nenhuma sessão gravada")]
    public void EstadoCurto_DaSessao_SegueOEstadoReal(
        bool recording, int elapsedSeconds, bool recovered, int samples, string expected) =>
        Assert.Equal(expected, SessionPresentation.ShortText(
            recording, TimeSpan.FromSeconds(elapsedSeconds), recovered, samples));

    // ---------- §9.3/§9.4 — cartão único e grade uniforme ----------

    [Fact]
    public void Cartao_UnicoParaSensoresEGpuLive()
    {
        var janela = Janela();
        var pagina = Pagina(janela);
        var grade = PorNome(pagina, "SensorGrid");
        Assert.Contains("SensorCardTemplate",
            grade.Attribute("ItemTemplate")?.Value ?? "");
        var gpuLive = janela.Descendants()
            .Single(e => e.Attribute(X + "Name")?.Value == "GpuLive");
        Assert.Contains("SensorCardTemplate",
            gpuLive.Attribute("ItemTemplate")?.Value ?? "");
        // Nenhum dos dois carrega modelo de cartão próprio embutido
        // (ItemTemplate como ELEMENTO filho; o da casa é atributo
        // apontando para o recurso).
        Assert.Empty(grade.Elements(Xaml + "ItemsControl.ItemTemplate"));
        Assert.Empty(gpuLive.Elements(Xaml + "ItemsControl.ItemTemplate"));
        // Grade uniforme de 4 colunas nos dois.
        Assert.Contains("UniformGrid", grade.ToString());
        Assert.Contains("UniformGrid", gpuLive.ToString());
    }

    [Fact]
    public void Cartao_AlturaUnicaEZonasReservadas()
    {
        var cartao = Cartao(Janela());
        var borda = cartao.Element(Xaml + "Border")!;
        Assert.Equal("164", borda.Attribute("Height")?.Value);
        Assert.Null(borda.Attribute("Width")); // largura é da célula
        string modelo = cartao.ToString();
        Assert.Contains("GlassCard", modelo);
        // Nome sem corte no meio, com 2 linhas reservadas; detalhe
        // com a linha reservada em todos os cartões.
        var nome = cartao.Descendants(Xaml + "TextBlock")
            .Single(e => e.Attribute("Text")?.Value == "{Binding DisplayName}");
        Assert.Null(nome.Attribute("TextTrimming"));
        Assert.Equal("37", nome.Attribute("MaxHeight")?.Value);
        var detalhe = cartao.Descendants(Xaml + "TextBlock")
            .Single(e => e.Attribute("Text")?.Value == "{Binding Detail}");
        Assert.Equal("19", detalhe.Attribute("MinHeight")?.Value);
    }

    [Fact]
    public void Cartao_PisoDeFonteDoRodape()
    {
        var cartao = Cartao(Janela());
        // Ficha 2 §2.2 (Onda Excelência Visual): o rodapé desce aos
        // degraus da gramática — mín./máx. e categoria em 13 e o
        // texto da pílula SEM LEITURA na anatomia única da casa
        // (12/600). Os valores são EXATOS aqui: subir ou descer sem
        // atualizar a ficha e esta guarda falha.
        //
        // Correção do veto do Fiscal 1001 (F1): a varredura genérica
        // NÃO desce a 12. O piso genérico do cartão segue >= 14 para
        // TODO TextBlock com FontSize explícito que NÃO esteja
        // enumerado abaixo; os únicos textos abaixo de 14 são os
        // quatro elementos nomeados da ficha (SensorDetail, RangeText
        // e CategoryText em 13; NoReadingText/SEM LEITURA em 12),
        // travados um a um pelas asserções exatas deste mesmo fato.
        // Justificativa técnica: uma varredura em >= 12 aceitaria em
        // silêncio qualquer texto novo a 12/13 dentro do cartão —
        // foi exatamente esse afrouxamento que o veto apontou. A
        // forma restaurada é estritamente mais forte: enumerado passa
        // só pelo valor exato; não enumerado, só com >= 14.
        var enumerados = new HashSet<string>
        {
            "SensorDetail", "RangeText", "CategoryText", "NoReadingText",
        };
        foreach (var bloco in cartao.Descendants(Xaml + "TextBlock"))
        {
            string? fonte = bloco.Attribute("FontSize")?.Value;
            if (fonte == null)
                continue;
            string? nome = bloco.Attribute(X + "Name")?.Value;
            if (nome != null && enumerados.Contains(nome))
                continue;
            Assert.True(double.Parse(fonte, CultureInfo.InvariantCulture) >= 14,
                $"TextBlock não enumerado do cartão com FontSize {fonte} (piso genérico 14)");
        }
        string modelo = cartao.ToString();
        Assert.Contains("Binding MinText", modelo);
        Assert.Contains("Binding MaxText", modelo);
        foreach (string nome in new[] { "RangeText", "CategoryText" })
        {
            var bloco = cartao.Descendants(Xaml + "TextBlock")
                .Single(e => e.Attribute(X + "Name")?.Value == nome);
            Assert.Equal("13", bloco.Attribute("FontSize")?.Value);
        }
        var detalhe = cartao.Descendants(Xaml + "TextBlock")
            .Single(e => e.Attribute("Text")?.Value == "{Binding Detail}");
        Assert.Equal("13", detalhe.Attribute("FontSize")?.Value);
        var pilula = cartao.Descendants(Xaml + "TextBlock")
            .Single(e => e.Attribute("Text")?.Value == "SEM LEITURA");
        Assert.Equal("12", pilula.Attribute("FontSize")?.Value);
    }

    // ---------- §9.5 — ordenação dentro do grupo ----------

    [Fact]
    public void Vista_OrdenaPorOrderEDepoisDisplayName()
    {
        string codigo = Codigo("MainWindow.xaml.cs");
        Assert.Contains(
            "new PropertyGroupDescription(nameof(SensorRow.HardwareDisplayName))", codigo);
        Assert.Contains(
            "new SortDescription(nameof(SensorRow.Order), ListSortDirection.Ascending)", codigo);
        Assert.Contains(
            "new SortDescription(nameof(SensorRow.DisplayName), ListSortDirection.Ascending)", codigo);
        // O GpuLive usa a mesma régua de desempate.
        int ocorrencias = codigo.Split("nameof(SensorRow.DisplayName)").Length - 1;
        Assert.True(ocorrencias >= 2, "DisplayName como desempate nas duas vistas");
    }

    // ---------- §9.6/§9.12 — tradução qualificada e catálogo ----------

    [Theory]
    // CPU
    [InlineData("CPU Total", "AMD Ryzen 5 3600", SensorType.Load, "Uso total da CPU")]
    [InlineData("CPU Core #1", "AMD Ryzen 5 3600", SensorType.Load, "Uso do núcleo 1")]
    [InlineData("Core #1", "AMD Ryzen 5 3600", SensorType.Clock, "Frequência do núcleo 1")]
    [InlineData("CPU Package", "AMD Ryzen 5 3600", SensorType.Temperature, "Temperatura do pacote da CPU")]
    [InlineData("CPU Package", "AMD Ryzen 5 3600", SensorType.Power, "Consumo do pacote da CPU")]
    [InlineData("Core (Tctl/Tdie)", "AMD Ryzen 5 3600", SensorType.Temperature, "Temperatura da CPU (Tctl/Tdie)")]
    [InlineData("Bus Speed", "AMD Ryzen 5 3600", SensorType.Clock, "Frequência do barramento")]
    // GPU
    [InlineData("GPU Core", "Radeon RX 570 Series", SensorType.Temperature, "Temperatura da GPU")]
    [InlineData("GPU Core", "Radeon RX 570 Series", SensorType.Clock, "Frequência da GPU")]
    [InlineData("GPU Core", "Radeon RX 570 Series", SensorType.Load, "Uso da GPU")]
    [InlineData("GPU Package", "Radeon RX 570 Series", SensorType.Power, "Consumo total da placa")]
    [InlineData("GPU Power", "Radeon RX 570 Series", SensorType.Power, "Consumo da GPU")]
    [InlineData("GPU Hot Spot", "Radeon RX 570 Series", SensorType.Temperature, "Ponto mais quente da GPU")]
    [InlineData("GPU Memory", "Radeon RX 570 Series", SensorType.Temperature, "Temperatura da memória da GPU")]
    [InlineData("GPU Memory", "Radeon RX 570 Series", SensorType.Clock, "Frequência da memória da GPU")]
    [InlineData("GPU Memory", "Radeon RX 570 Series", SensorType.Load, "Uso da memória de vídeo")]
    [InlineData("GPU Memory Used", "Radeon RX 570 Series", SensorType.Data, "Memória de vídeo usada")]
    [InlineData("GPU Memory Total", "Radeon RX 570 Series", SensorType.Data, "Memória de vídeo total")]
    [InlineData("GPU Fan", "Radeon RX 570 Series", SensorType.Fan, "Ventoinha da GPU")]
    [InlineData("D3D Dedicated Memory Used", "Radeon RX 570 Series", SensorType.Data, "Memória de vídeo dedicada em uso")]
    [InlineData("D3D Dedicated Memory Free", "Radeon RX 570 Series", SensorType.Data, "Memória de vídeo dedicada livre")]
    [InlineData("D3D Shared Memory Used", "Radeon RX 570 Series", SensorType.Data, "Memória compartilhada em uso")]
    [InlineData("D3D Shared Memory Total", "Radeon RX 570 Series", SensorType.Data, "Memória compartilhada total")]
    [InlineData("Fullscreen FPS", "Radeon RX 570 Series", SensorType.Load, "FPS em tela cheia")]
    // Placa-mãe
    [InlineData("Fan #1", "ASUS PRIME A320M-K/BR", SensorType.Fan, "Ventoinha 1")]
    [InlineData("Fan 2", "ASUS PRIME A320M-K/BR", SensorType.Fan, "Ventoinha 2")]
    [InlineData("Temperature #1", "ASUS PRIME A320M-K/BR", SensorType.Temperature, "Temperatura 1")]
    [InlineData("Voltage #2", "ASUS PRIME A320M-K/BR", SensorType.Voltage, "Tensão 2")]
    [InlineData("CPU VCore", "ASUS PRIME A320M-K/BR", SensorType.Voltage, "Tensão do núcleo da CPU")]
    [InlineData("SMU VDDCR_CPU", "ASUS PRIME A320M-K/BR", SensorType.Voltage, "VDDCR_CPU")]
    [InlineData("CPU VDDCR_VDD Voltage (SVI2 TFN)", "ASUS PRIME A320M-K/BR", SensorType.Voltage, "CPU VDDCR_VDD Voltage")]
    // Rede
    [InlineData("Network Utilization", "Realtek PCIe GbE Family Controller", SensorType.Load, "Uso da rede")]
    [InlineData("Data Uploaded", "Realtek PCIe GbE Family Controller", SensorType.Data, "Dados enviados")]
    [InlineData("Data Downloaded", "Realtek PCIe GbE Family Controller", SensorType.Data, "Dados recebidos")]
    [InlineData("Upload Speed", "Realtek PCIe GbE Family Controller", SensorType.Throughput, "Velocidade de envio")]
    [InlineData("Download Speed", "Realtek PCIe GbE Family Controller", SensorType.Throughput, "Velocidade de recebimento")]
    // Discos
    [InlineData("Temperature", "Kingston A400 480 GB", SensorType.Temperature, "Temperatura")]
    [InlineData("Used Space", "Kingston A400 480 GB", SensorType.Load, "Espaço usado")]
    [InlineData("Total Activity", "Kingston A400 480 GB", SensorType.Load, "Atividade total")]
    [InlineData("Read Activity", "Kingston A400 480 GB", SensorType.Load, "Atividade de leitura")]
    [InlineData("Write Activity", "Kingston A400 480 GB", SensorType.Load, "Atividade de escrita")]
    [InlineData("Read Rate", "Kingston A400 480 GB", SensorType.Throughput, "Taxa de leitura")]
    [InlineData("Write Rate", "Kingston A400 480 GB", SensorType.Throughput, "Taxa de escrita")]
    public void CatalogoLhm_TraduzidoPorNomeHardwareTipo(
        string name, string hardware, SensorType type, string expected) =>
        Assert.Equal(expected, SensorRow.DisplayNameFor(name, hardware, type));

    [Theory]
    [InlineData("Memory", "Memória RAM")]
    [InlineData("Total Memory", "Memória RAM")]
    [InlineData("Virtual Memory", "Memória virtual")]
    [InlineData("AMD Ryzen 5 3600", "AMD Ryzen 5 3600")]
    [InlineData(null, "Hardware")]
    [InlineData("", "Hardware")]
    public void HardwareDisplayNameFor_MemoriaENomesDeProduto(
        string? hardware, string expected) =>
        Assert.Equal(expected, SensorRow.HardwareDisplayNameFor(hardware));

    // ---------- §9.7 — memória desambiguada ----------

    [Theory]
    [InlineData("Total Memory", "Memory", SensorType.Load, "Uso da RAM")]
    [InlineData("Total Memory", "Memory Used", SensorType.Data, "Memória RAM usada")]
    [InlineData("Total Memory", "Memory Available", SensorType.Data, "Memória RAM disponível")]
    [InlineData("Memory", "Memory", SensorType.Load, "Uso da RAM")]
    [InlineData("Memory", "Memory Used", SensorType.Data, "Memória RAM usada")]
    [InlineData("Memory", "Memory Available", SensorType.Data, "Memória RAM disponível")]
    [InlineData("Virtual Memory", "Memory", SensorType.Load, "Uso da memória virtual")]
    [InlineData("Virtual Memory", "Memory Used", SensorType.Data, "Memória virtual usada")]
    [InlineData("Virtual Memory", "Memory Available", SensorType.Data, "Memória virtual disponível")]
    public void Memoria_SeisNomesExatos(
        string hardware, string name, SensorType type, string expected) =>
        Assert.Equal(expected, SensorRow.DisplayNameFor(name, hardware, type));

    [Fact]
    public void Memoria_NomesUnicosDentroDeCadaGrupo()
    {
        foreach (string hardware in new[] { "Total Memory", "Virtual Memory" })
        {
            var nomes = new[]
            {
                SensorRow.DisplayNameFor("Memory", hardware, SensorType.Load),
                SensorRow.DisplayNameFor("Memory Used", hardware, SensorType.Data),
                SensorRow.DisplayNameFor("Memory Available", hardware, SensorType.Data),
            };
            Assert.Equal(3, nomes.Distinct().Count());
        }
        // E o mesmo nome cru em grupos diferentes não colide na tela.
        Assert.NotEqual(
            SensorRow.DisplayNameFor("Memory Used", "Total Memory", SensorType.Data),
            SensorRow.DisplayNameFor("Memory Used", "Virtual Memory", SensorType.Data));
    }

    [Theory]
    [InlineData("Memory", "Total Memory", SensorType.Load, "da memória física instalada")]
    [InlineData("Memory Used", "Total Memory", SensorType.Data, "memória física ocupada agora")]
    [InlineData("Memory Available", "Total Memory", SensorType.Data, "memória física livre para uso imediato")]
    [InlineData("Memory", "Virtual Memory", SensorType.Load, "arquivo de paginação + RAM, somados")]
    [InlineData("Memory Used", "Virtual Memory", SensorType.Data, "soma do que está na RAM e no arquivo de paginação")]
    [InlineData("Memory Available", "Virtual Memory", SensorType.Data, "quanto ainda cabe na soma RAM + paginação")]
    [InlineData("GPU Core", "Radeon RX 570 Series", SensorType.Temperature, null)]
    public void Detail_SoNaFamiliaDeMemoria(
        string name, string hardware, SensorType type, string? expected) =>
        Assert.Equal(expected, SensorRow.DetailFor(name, hardware, type));

    // ---------- §9.8 — faixa mín./máx. compacta com promoção ----------

    [Theory]
    [InlineData(6.49f, SensorType.Data, "6,5 GB")]
    [InlineData(7238.1f, SensorType.SmallData, "7,1 GB")]
    [InlineData(1048576f, SensorType.Throughput, "1 MB/s")]
    [InlineData(3599.4f, SensorType.Clock, "3599")]
    [InlineData(41.26f, SensorType.Temperature, "41,3")]
    [InlineData(1.294f, SensorType.Voltage, "1,294")]
    [InlineData(1500f, SensorType.Fan, "1500")]
    public void FormatRange_PromoveUnidadeEUmaCasa(
        float value, SensorType type, string expected) =>
        Assert.Equal(expected, SensorRow.FormatRange(value, type));

    [Fact]
    public void MinMaxText_UsamAFaixaCompacta()
    {
        var row = new SensorRow { Type = SensorType.Data, Name = "Memory Used", Hardware = "Total Memory" };
        row.Update(6.49f, 6.49f, 9.53f);
        Assert.Equal("6,5 GB", row.MinText);
        Assert.Equal("9,5 GB", row.MaxText);
        var sem = new SensorRow { Type = SensorType.Data };
        Assert.Equal("—", sem.MinText);
        Assert.Equal("—", sem.MaxText);
    }

    // ---------- §9.11 — busca soma os campos exibidos ----------

    [Fact]
    public void Busca_CasaNomeExibidoEGrupoExibido_SemPerderOsCrus()
    {
        // O que a tela mostra acha: "memória ram" encontra a linha
        // cujo nome cru é "Memory Used" no hardware "Total Memory".
        Assert.True(SearchFilter.SensorMatches(null, "memória ram",
            "Dados", "Memory Used", "Total Memory",
            "Memória RAM usada", "Memória RAM"));
        Assert.True(SearchFilter.SensorMatches(null, "virtual",
            "Dados", "Memory Used", "Virtual Memory",
            "Memória virtual usada", "Memória virtual"));
        // Os campos crus continuam acháveis (nada foi substituído).
        Assert.True(SearchFilter.SensorMatches(null, "memory used",
            "Dados", "Memory Used", "Total Memory",
            "Memória RAM usada", "Memória RAM"));
        // E o chip de categoria continua mandando.
        Assert.False(SearchFilter.SensorMatches("Temperatura", "memória ram",
            "Dados", "Memory Used", "Total Memory",
            "Memória RAM usada", "Memória RAM"));
        // A fiação passa os campos exibidos de verdade.
        Assert.Contains("r.DisplayName, r.HardwareDisplayName",
            Codigo("MainWindow.xaml.cs"));
    }

    // ---------- Emenda (a)–(e) — grupos recolhíveis ----------

    [Fact]
    public void Grupo_CabecalhoEhAlternadorComContagemEChevron()
    {
        var pagina = Pagina(Janela());
        var grade = PorNome(pagina, "SensorGrid");
        string texto = grade.ToString();
        // (a) alternador por grupo, com o tratador da casa.
        Assert.Contains("GroupToggle", texto);
        Assert.Contains("Click=\"SensorGroupToggle_Click\"", texto);
        Assert.Contains("ItemsPresenter", texto);
        Assert.Contains("IsChecked", texto);
        // Contagem via ItemCount + conversor da casa, e o chevron que
        // gira ao recolher.
        Assert.Contains("Binding ItemCount", texto);
        Assert.Contains("SensorGroupCount", texto);
        Assert.Contains("RotateTransform Angle=\"-90\"", texto);
        // O conversor singulariza.
        var conv = new SensorGroupCountConverter();
        Assert.Equal("1 sensor", conv.Convert(1, typeof(string), null!, CultureInfo.InvariantCulture));
        Assert.Equal("9 sensores", conv.Convert(9, typeof(string), null!, CultureInfo.InvariantCulture));
    }

    [Fact]
    public void Grupo_EstadoRecolhidoPersisteNasPreferencias()
    {
        // (b) a preferência existe, é lista de nomes internos e nasce
        // vazia (tudo expandido).
        var prop = typeof(AppSettings).GetProperty("SensorCollapsedGroups");
        Assert.NotNull(prop);
        Assert.Equal(typeof(List<string>), prop!.PropertyType);
        Assert.Empty(new AppSettings().SensorCollapsedGroups);
        string codigo = Codigo("MainWindow.xaml.cs");
        Assert.Contains("_settings.SensorCollapsedGroups", codigo);
        Assert.Contains("PersistSensorCollapsedGroups", codigo);
        Assert.Contains("_settings.Save()", codigo);
        Assert.Contains("ApplySensorGroupStates", codigo);
        Assert.Contains("ItemContainerGenerator.StatusChanged", codigo);
    }

    [Fact]
    public void Grupo_ExpandirERecolherTudo_JuntoAosChipsSemSerPrimario()
    {
        var pagina = Pagina(Janela());
        foreach (string nome in new[] { "BtnSensorExpandAll", "BtnSensorCollapseAll" })
        {
            var botao = PorNome(pagina, nome);
            Assert.Equal("Button", botao.Name.LocalName);
            // (c) discreto, nunca o primário da página.
            Assert.Contains("OutlineButton", botao.Attribute("Style")?.Value ?? "");
            Assert.DoesNotContain("PrimaryButton", botao.Attribute("Style")?.Value ?? "");
        }
        Assert.Contains("Click=\"SensorExpandAll_Click\"", pagina.ToString());
        Assert.Contains("Click=\"SensorCollapseAll_Click\"", pagina.ToString());
    }

    [Fact]
    public void Busca_ExpandeGrupoDoResultado()
    {
        // (d) a expansão na busca está fiada no filtro da página.
        string codigo = Codigo("MainWindow.xaml.cs");
        Assert.Contains("ExpandSensorGroupsWithResults", codigo);
        int filtro = codigo.IndexOf("private void ApplySensorFilter()", StringComparison.Ordinal);
        int expansao = codigo.IndexOf("ExpandSensorGroupsWithResults();",
            filtro, StringComparison.Ordinal);
        Assert.True(filtro >= 0 && expansao > filtro,
            "ApplySensorFilter não chama a expansão dos grupos com resultado");
    }

    [Fact]
    public void Pagina_PisoDeFonteEmDoisDegraus()
    {
        // T1 da auditoria na página: nada abaixo de 12; o estrutural
        // curto (chevron) é o único morador do degrau de 12.
        var pagina = Pagina(Janela());
        foreach (var bloco in pagina.Descendants(Xaml + "TextBlock"))
        {
            string? fonte = bloco.Attribute("FontSize")?.Value;
            Assert.True(fonte == null || double.Parse(fonte, CultureInfo.InvariantCulture) >= 12,
                $"TextBlock da página com FontSize {fonte}");
        }
        var curto = PorNome(pagina, "SessionShortStatus");
        Assert.Equal("14", curto.Attribute("FontSize")?.Value);
    }

    // ---------- Painéis dos grupos: quem hospeda quem ----------
    // Defeito de 2026-12-20 (prints de Gabriel, 13:54): o grupo
    // recolhido reservava um vão da altura do maior grupo expandido.
    // Causa provada: com agrupamento ligado, o WPF INVERTE os papéis
    // dos painéis — ItemsControl.ItemsPanel arranja os itens DENTRO
    // de cada grupo e GroupStyle.Panel hospeda os GroupItem (os
    // grupos entre si). A #1221 declarou os dois trocados: o
    // UniformGrid hospedeiro dimensionava TODAS as células pela
    // altura do maior grupo, e os cartões empilhavam dentro do grupo
    // em vez da grade de 4 colunas. As guardas antigas só afirmavam a
    // PRESENÇA do texto "UniformGrid" na subárvore — ele estava lá,
    // no painel errado. Presença não é posição: esta guarda confere
    // a posição dos dois painéis e o gatilho do esconder.

    // Blocos âncora do XAML corrigido, usados para montar os
    // plantados por troca de bloco inteiro. Os blocos do
    // GroupStyle.Panel são únicos no arquivo (só há um GroupStyle);
    // o bloco de grade do ItemsPanel é o mesmo bloco do GpuLive —
    // o Replace dos plantados o troca lá também, sem efeito nesta
    // guarda: o predicado só inspeciona o SensorGrid.
    private const string BlocoItemsPanelGrade =
        "<ItemsControl.ItemsPanel>\n" +
        "                                    <ItemsPanelTemplate>\n" +
        "                                        <UniformGrid Columns=\"4\"/>\n" +
        "                                    </ItemsPanelTemplate>\n" +
        "                                </ItemsControl.ItemsPanel>";

    private const string BlocoItemsPanelEmpilhado =
        "<ItemsControl.ItemsPanel>\n" +
        "                                    <ItemsPanelTemplate>\n" +
        "                                        <StackPanel/>\n" +
        "                                    </ItemsPanelTemplate>\n" +
        "                                </ItemsControl.ItemsPanel>";

    private const string BlocoGruposEmpilhavel =
        "<GroupStyle.Panel>\n" +
        "                                            <ItemsPanelTemplate>\n" +
        "                                                <StackPanel/>\n" +
        "                                            </ItemsPanelTemplate>\n" +
        "                                        </GroupStyle.Panel>";

    private const string BlocoGruposUniforme4 =
        "<GroupStyle.Panel>\n" +
        "                                            <ItemsPanelTemplate>\n" +
        "                                                <UniformGrid Columns=\"4\"/>\n" +
        "                                            </ItemsPanelTemplate>\n" +
        "                                        </GroupStyle.Panel>";

    private const string BlocoGruposUniforme2 =
        "<GroupStyle.Panel>\n" +
        "                                            <ItemsPanelTemplate>\n" +
        "                                                <UniformGrid Columns=\"2\"/>\n" +
        "                                            </ItemsPanelTemplate>\n" +
        "                                        </GroupStyle.Panel>";

    /// <summary>Painel que hospeda os GRUPOS nunca pode ser de células
    /// uniformes: no WPF com agrupamento, GroupStyle.Panel hospeda os
    /// GroupItem e ItemsPanel arranja os itens DENTRO do grupo (papéis
    /// invertidos). UniformGrid no GroupStyle.Panel dimensiona todas
    /// as células pela altura do maior grupo — o recolhido reserva a
    /// altura do expandido (defeito provado em 2026-12-20).</summary>
    private static bool PaineisDosGruposConferem(XElement grade)
    {
        // (i) Painel de dentro do grupo: a grade uniforme de 4 colunas.
        var dentro = grade.Element(Xaml + "ItemsControl.ItemsPanel")
            ?.Element(Xaml + "ItemsPanelTemplate")?.Elements().SingleOrDefault();
        if (dentro?.Name.LocalName != "UniformGrid"
            || dentro.Attribute("Columns")?.Value != "4") return false;
        // (ii) Painel que hospeda os grupos: empilhável, jamais de
        // células uniformes (StackPanel é o padrão do próprio WPF
        // para GroupStyle.Panel).
        var grupos = grade.Element(Xaml + "ItemsControl.GroupStyle")
            ?.Element(Xaml + "GroupStyle")
            ?.Element(Xaml + "GroupStyle.Panel")
            ?.Element(Xaml + "ItemsPanelTemplate")?.Elements().SingleOrDefault();
        if (grupos?.Name.LocalName != "StackPanel") return false;
        // (iii) O esconder continua sendo Collapsed — Hidden reservaria
        // espaço do mesmo jeito, dentro do modelo do GroupItem.
        string modelo = grade.Element(Xaml + "ItemsControl.GroupStyle")?.ToString() ?? "";
        return modelo.Contains("TargetName=\"GroupItems\"")
            && modelo.Contains("Value=\"Collapsed\"")
            && !modelo.Contains("Value=\"Hidden\"");
    }

    [Fact]
    public void Grupo_PainelQueHospedaGruposNaoEhUniforme()
    {
        var grade = PorNome(Pagina(Janela()), "SensorGrid");
        Assert.True(PaineisDosGruposConferem(grade));
    }

    [Fact]
    public void Guarda_ReprovaPlantado_PaineisDosGrupos()
    {
        // Normaliza para \n antes dos Replace: o checkout do CI
        // (Windows) pode entregar o XAML com CRLF, e os blocos
        // âncora abaixo são montados com \n — sem normalizar, o
        // Replace de bloco inteiro vira no-op silencioso e o
        // plantado nasce verde sem provar nada (foi o que a
        // primeira CI desta guarda mostrou).
        string janela = File.ReadAllText(Path.Combine(Raiz, "MainWindow.xaml"))
            .Replace("\r\n", "\n");
        Assert.True(PaineisDosGruposConferem(
            PorNome(Pagina(XDocument.Parse(janela)), "SensorGrid")));

        // Plantado 1 — o defeito real de 2026-12-20: os dois painéis
        // trocados de volta (troca dos blocos âncora inteiros).
        string trocado = janela
            .Replace(BlocoItemsPanelGrade, BlocoItemsPanelEmpilhado)
            .Replace(BlocoGruposEmpilhavel, BlocoGruposUniforme4);
        Assert.False(PaineisDosGruposConferem(
            PorNome(Pagina(XDocument.Parse(trocado)), "SensorGrid")));

        // Plantado 2 — GroupStyle.Panel com UniformGrid de OUTRO número
        // de colunas: a guarda reprova o mecanismo, não o texto "4".
        string uniforme2 = janela.Replace(BlocoGruposEmpilhavel, BlocoGruposUniforme2);
        Assert.False(PaineisDosGruposConferem(
            PorNome(Pagina(XDocument.Parse(uniforme2)), "SensorGrid")));

        // Plantado 3 — ItemsPanel interno virando StackPanel: os cartões
        // voltam a empilhar dentro do grupo em vez da grade de 4.
        string internoEmpilhado = janela.Replace(BlocoItemsPanelGrade, BlocoItemsPanelEmpilhado);
        Assert.False(PaineisDosGruposConferem(
            PorNome(Pagina(XDocument.Parse(internoEmpilhado)), "SensorGrid")));

        // Plantado 4 — gatilho do GroupItems em Hidden: a outra forma
        // de "esconder reservando espaço".
        string escondido = janela.Replace(
            "<Setter TargetName=\"GroupItems\" Property=\"Visibility\" Value=\"Collapsed\"/>",
            "<Setter TargetName=\"GroupItems\" Property=\"Visibility\" Value=\"Hidden\"/>");
        Assert.False(PaineisDosGruposConferem(
            PorNome(Pagina(XDocument.Parse(escondido)), "SensorGrid")));
    }
    // ---------- Expandir/Recolher tudo: aplicar antes de persistir ----------
    // Defeito de 2026-12-20 (rodizio de Gabriel): os dois botoes nao
    // faziam nada visivel. Causa provada: os handlers so mutavam o
    // conjunto e delegavam o efeito a ApplySensorGroupStates, que
    // tinha tres saidas silenciosas (retorno seco sem reagendar,
    // enumeracao por ContainerFromIndex/gen.Items e nenhum registro),
    // e a persistencia rodava ANTES de aplicar — AppSettings.Save()
    // sem catch podia abortar o handler antes do efeito visual.
    // Presenca do handler nao e handler funcionando: esta guarda
    // confere o MECANISMO (ordem, reagendamento, enumeracao pelos
    // grupos da vista, registro e persistencia que nao mata o efeito).

    /// <summary>Extrai o corpo { ... } de um metodo pelo balanceamento
    /// de chaves a partir da assinatura (predicado puro sobre texto).</summary>
    private static string? CorpoDoMetodo(string codigo, string assinatura)
    {
        int inicio = codigo.IndexOf(assinatura, StringComparison.Ordinal);
        if (inicio < 0) return null;
        int abre = codigo.IndexOf('{', inicio);
        if (abre < 0) return null;
        int profundidade = 0;
        for (int i = abre; i < codigo.Length; i++)
        {
            if (codigo[i] == '{') profundidade++;
            else if (codigo[i] == '}' && --profundidade == 0)
                return codigo.Substring(abre, i - abre + 1);
        }
        return null;
    }

    /// <summary>Predicado puro: o caminho Expandir/Recolher tudo
    /// aplica o estado antes de persistir, sem saida silenciosa.</summary>
    private static bool AplicacaoDeEstadoDosGruposConfere(string codigo)
    {
        string? expandir = CorpoDoMetodo(codigo, "private void SensorExpandAll_Click");
        string? recolher = CorpoDoMetodo(codigo, "private void SensorCollapseAll_Click");
        string? aplicar = CorpoDoMetodo(codigo, "private void ApplySensorGroupStates()");
        string? persistir = CorpoDoMetodo(codigo, "private void PersistSensorCollapsedGroups()");
        if (expandir == null || recolher == null || aplicar == null || persistir == null)
            return false;
        // (1) Nos dois handlers, aplicar vem ANTES de persistir.
        foreach (string handler in new[] { expandir, recolher })
        {
            int aplica = handler.IndexOf("ApplySensorGroupStates()", StringComparison.Ordinal);
            int persiste = handler.IndexOf("PersistSensorCollapsedGroups()", StringComparison.Ordinal);
            if (aplica < 0 || persiste < 0 || aplica > persiste) return false;
        }
        // (2) Sem retorno seco: a guarda de status reagenda a aplicacao,
        // com o BeginInvoke JUNTO a guarda de status (entre a checagem
        // de ContainersGenerated e a enumeracao dos grupos).
        int statusIdx = aplicar.IndexOf("ContainersGenerated", StringComparison.Ordinal);
        int beginIdx = aplicar.IndexOf("Dispatcher.BeginInvoke", StringComparison.Ordinal);
        if (statusIdx < 0 || beginIdx < 0 || beginIdx < statusIdx) return false;
        int gruposIdx = aplicar.IndexOf("_view.Groups", StringComparison.Ordinal);
        if (gruposIdx < 0 || beginIdx > gruposIdx) return false;
        // (2b) Trava anti-laco COM termino garantido (devolucao B1 da
        // revisao da PR #1250): a trava e armada (= true) antes de
        // postar e so e liberada (= false) no caminho de sucesso,
        // DEPOIS do return do ramo de status — nunca no inicio do
        // callback reagendado. Se a trava fosse zerada dentro do
        // callback, antes de reaplicar, cada tentativa repostaria a
        // proxima indefinidamente quando o gerador nunca chega a
        // ContainersGenerated.
        if (!aplicar.Contains("if (!_sensorGroupStateReagendado)")) return false;
        int armaIdx = aplicar.IndexOf("_sensorGroupStateReagendado = true;", StringComparison.Ordinal);
        if (armaIdx < 0 || armaIdx > beginIdx) return false;
        int liberaIdx = aplicar.IndexOf("_sensorGroupStateReagendado = false;", StringComparison.Ordinal);
        if (liberaIdx < 0) return false;
        int returnIdx = aplicar.IndexOf("return;", beginIdx, StringComparison.Ordinal);
        if (returnIdx < 0 || liberaIdx < returnIdx) return false;
        // (3) Enumeracao pelos grupos da vista, contêiner pelo item —
        // nunca por indice do gerador.
        if (!aplicar.Contains("_view.Groups")) return false;
        if (!aplicar.Contains("ContainerFromItem")) return false;
        if (aplicar.Contains("ContainerFromIndex")) return false;
        if (aplicar.Contains("gen.Items.Count")) return false;
        // (4) Nenhum caminho sem registro: grupo sem alternador se loga.
        if (!aplicar.Contains("AppLog")) return false;
        // (4b) Log UMA VEZ POR CHAVE (devolucao A2): o registro e
        // condicionado ao Add no conjunto de chaves ja registradas e a
        // marca e REMOVIDA quando o alternador aparece — sem o Add, o
        // log inundaria a cada StatusChanged; sem o Remove, uma chave
        // que voltasse a ficar sem alternador nunca logaria de novo.
        if (!aplicar.Contains("if (_sensorGroupKeysSemAlternador.Add(key))")) return false;
        if (!aplicar.Contains("_sensorGroupKeysSemAlternador.Remove(key)")) return false;
        // (5) Persistir nao pode matar o efeito: falha de disco contida
        // em try/catch com registro.
        if (!persistir.Contains("try")) return false;
        if (!persistir.Contains("catch")) return false;
        if (!persistir.Contains("IOException")) return false;
        if (!persistir.Contains("AppLog")) return false;
        return true;
    }

    [Fact]
    public void Grupo_ExpandirRecolherTudo_AplicaAntesDePersistir_SemSaidaSilenciosa()
    {
        string codigo = Codigo("MainWindow.xaml.cs").Replace("\r\n", "\n");
        Assert.True(AplicacaoDeEstadoDosGruposConfere(codigo),
            "Expandir/Recolher tudo: aplicar antes de persistir, reagendar " +
            "sem retorno seco, enumerar _view.Groups com ContainerFromItem e registrar");
    }

    [Fact]
    public void Guarda_ReprovaPlantado_AplicacaoDeEstadoDosGrupos()
    {
        // Normaliza para \n antes dos Replace, como a guarda dos
        // paineis aprendeu na CI (checkout Windows pode entregar CRLF).
        string codigo = Codigo("MainWindow.xaml.cs").Replace("\r\n", "\n");
        Assert.True(AplicacaoDeEstadoDosGruposConfere(codigo));

        // Plantado 1 — a ordem defeituosa restaurada nos dois handlers:
        // persistir antes de aplicar.
        string ordemInvertida = codigo
            .Replace("ApplySensorGroupStates();\n        PersistSensorCollapsedGroups();",
                     "PersistSensorCollapsedGroups();\n        ApplySensorGroupStates();");
        Assert.False(AplicacaoDeEstadoDosGruposConfere(ordemInvertida));

        // Plantado 2 — reagendamento removido: sobra o retorno seco.
        string semReagendar = codigo.Replace("Dispatcher.BeginInvoke", "DispatcherSemReagendar");
        Assert.False(AplicacaoDeEstadoDosGruposConfere(semReagendar));

        // Plantado 3 — enumeracao por indice de volta.
        string porIndice = codigo.Replace("ContainerFromItem", "ContainerFromIndex");
        Assert.False(AplicacaoDeEstadoDosGruposConfere(porIndice));

        // Plantado 4 — registro removido do caminho de aplicacao.
        string semRegistro = codigo.Replace("AppLog", "SemRegistro");
        Assert.False(AplicacaoDeEstadoDosGruposConfere(semRegistro));

        // Plantado 5 — persistencia sem a contencao da falha de disco.
        string semContencao = codigo.Replace("catch (Exception ex)", "capturaRemovida (Exception ex)");
        Assert.False(AplicacaoDeEstadoDosGruposConfere(semContencao));

        // Plantado 6 — devolucao B1: a trava zerada no INICIO do
        // callback reagendado, antes de reaplicar (a forma devolvida
        // pela revisao). Sem garantia de termino: se o gerador nunca
        // chegar a ContainersGenerated, cada tentativa reposta a
        // proxima indefinidamente.
        string travaNoCallback = codigo
            .Replace("Dispatcher.BeginInvoke(new Action(ApplySensorGroupStates), DispatcherPriority.Loaded);",
                     "Dispatcher.BeginInvoke(new Action(() =>\n                {\n                    _sensorGroupStateReagendado = false;\n                    ApplySensorGroupStates();\n                }), DispatcherPriority.Loaded);")
            .Replace("            return;\n        }\n        _sensorGroupStateReagendado = false;",
                     "            return;\n        }");
        Assert.False(AplicacaoDeEstadoDosGruposConfere(travaNoCallback));

        // Plantado 7 — devolucao B1, variante: trava anti-laco removida
        // por completo (reagendamento sem nenhuma trava).
        string semTrava = codigo.Replace("_sensorGroupStateReagendado", "_travaRemovida");
        Assert.False(AplicacaoDeEstadoDosGruposConfere(semTrava));

        // Plantado 8 — devolucao A2: deduplicacao do log removida
        // (registro a cada passagem, sem o Add que o condiciona).
        string semDedup = codigo.Replace("if (_sensorGroupKeysSemAlternador.Add(key))",
                                         "if (key != null)");
        Assert.False(AplicacaoDeEstadoDosGruposConfere(semDedup));

        // Plantado 9 — devolucao A2: a marca nunca sai quando o
        // alternador aparece (Remove removido).
        string semRemoverMarca = codigo.Replace("_sensorGroupKeysSemAlternador.Remove(key);",
                                                "_sensorGroupKeysSemAlternador.Clear();");
        Assert.False(AplicacaoDeEstadoDosGruposConfere(semRemoverMarca));
    }
}
