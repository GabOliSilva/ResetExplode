using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Guardas do design system v2 (Linear x Raycast, 2026-12-19) sobre o
/// Theme.xaml: os recursos v2 (vidros, raios, espaçamentos e durações) e
/// os estilos dos componentes-chave precisam continuar declarados, e o
/// piso tipográfico por categoria não pode regredir. O espelho em C#
/// (DesignTokens) já é coberto por DesignTokensTests; aqui a guarda é de
/// presença no XAML e de piso de fonte, para recurso apagado ou letra
/// pequena nova não passarem em silêncio.
///
/// Escopo do piso de fonte: reformulado pela frente T1 do pacote
/// transversal (2026-12-20). Dois pisos por categoria — texto de
/// LEITURA &gt;= 14, rótulo ESTRUTURAL curto &gt;= 12, e abaixo de 12 só
/// glifo de fonte de ícones em exceção nomeada. A guarda enumera TODOS
/// os *.xaml da raiz do app (incl. o App.xaml, que a lista fixa antiga
/// não via), lê por elemento (XML) e cobre literais FontSize="N",
/// setters &lt;Setter Property="FontSize"/&gt; com tabela de pisos por
/// estilo nomeado e o C# da raiz do app (incl. SetValue de
/// FontSizeProperty). A guarda anterior vigiava piso 12 só em literais
/// de 4 XAML fixos, por regex de linha: os setters escapavam todos
/// (Value="12" não casa com FontSize="12") e a isenção de glifo era
/// "a linha contém a palavra Icons". Guarda futura, ainda sem teste:
/// MainWindow.xaml referenciar direto um pincel de vidro v2
/// (GlassSurface1/GlassSurface2/GlassFloating/GlassLine) — hoje as
/// telas só consomem o estilo GlassCard, então o teste nasceria
/// falhando e foi omitido de propósito.
/// </summary>
public sealed class DesignV2GuardTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static string Tema() =>
        File.ReadAllText(Path.Combine(Raiz, "Theme.xaml"));

    [Theory]
    [InlineData("GlassSurface1")]
    [InlineData("GlassSurface2")]
    [InlineData("GlassFloating")]
    [InlineData("GlassLine")]
    [InlineData("RadiusCard")]
    [InlineData("RadiusPanel")]
    [InlineData("RadiusModal")]
    [InlineData("RadiusShell")]
    [InlineData("RadiusPill")]
    [InlineData("CardWarm")]
    [InlineData("GlassWarm")]
    [InlineData("GlassEdge")]
    [InlineData("SwitchOn")]
    [InlineData("SwitchOff")]
    [InlineData("SpaceXs")]
    [InlineData("SpaceS")]
    [InlineData("SpaceM")]
    [InlineData("SpaceL")]
    [InlineData("SpaceXl")]
    [InlineData("SpaceXxl")]
    [InlineData("MotionFast")]
    [InlineData("MotionBase")]
    [InlineData("MotionSlow")]
    public void Tema_ExpoeRecursoV2(string chave)
    {
        Assert.Contains($"x:Key=\"{chave}\"", Tema());
    }

    [Theory]
    [InlineData("NavItem")]
    [InlineData("PrimaryButton")]
    [InlineData("OutlineButton")]
    [InlineData("Chip")]
    [InlineData("CardBorder")]
    [InlineData("GlassCard")]
    [InlineData("SearchItem")]
    public void Tema_ExpoeEstiloDeComponenteChave(string chave)
    {
        Assert.Contains($"<Style x:Key=\"{chave}\"", Tema());
    }

    // ============ T1 — piso de fonte real (guarda ampliada) ============
    // Categorias da spec do pacote transversal, item T1: LEITURA é tudo
    // que o usuário lê para decidir (valores, descrições, metadados,
    // mín./máx., caminhos, notas, itens de lista, texto de botão,
    // pílulas de estado) e tem piso 14; ESTRUTURAL é o rótulo curto da
    // gramática Mac aprovada (eyebrow, label, cabeçalhos da lateral e
    // de grupo) e tem piso 12; abaixo de 12, só GLIFO de fonte de
    // ícones, sempre em exceção nomeada abaixo. Exceção nova sem
    // registro nestas tabelas = teste vermelho, e mudar o valor de uma
    // exceção registrada também (o casamento é por valor exato).

    private const double PisoLeitura = 14;
    private const double PisoEstrutural = 12;

    // Exceções nomeadas de LITERAL (atributo FontSize num elemento de
    // qualquer XAML), apertadas na correção A1/M1 da revisão da PR
    // #1225: o casamento NÃO é mais substring solta sobre o contexto —
    // exige arquivo + TIPO do elemento + nome + texto + fonte, todos
    // por igualdade, além do valor exato. Assim a exceção cobre só a
    // ocorrência nomeada: um \uE70D futuro sem FontFamily de ícones, ou
    // um {Binding GroupLabel} fora do TextBlock do Ctrl+K, nasce
    // vermelho em vez de herdar a isenção. Campo "" = atributo ausente
    // naquele elemento (também amarrado: declarar fonte/nome muda o
    // casamento e exige atualizar a tabela).
    private static readonly (string Arquivo, string Elemento, string Nome,
        string Texto, string Fonte, double Valor, string Motivo)[]
        ExcecoesDeLiteral =
    {
        ("MainWindow.xaml", "TextBlock", "AppsStatus", "", "", 13,
            "estrutural: linha de status da pagina Instalar apps no degrau secundario 13 + Faint (ficha-instalar-apps #12, frente S14)"),
        ("MainWindow.xaml", "TextBlock", "UpdateStatusText", "Sem script: a atualização é oferecida aqui quando houver publicação oficial.", "", 13,
            "estrutural: linha de estado da atualizacao de Ajustes no degrau de apoio 13 (ficha-ajustes #32, frente S15)"),
        ("MainWindow.xaml", "TextBlock", "UpdateStatusDot", "●", "", 13,
            "glifo: ponto de estado da linha de atualizacao de Ajustes em 13, irmao nomeado do UpdateStatusText (ficha-ajustes #32, frente S15)"),
        ("MainWindow.xaml", "TextBlock", "SettingsFootNote", "Tudo fica neste PC, sem telemetria externa. Cada mudança vale na hora e é lembrada na próxima abertura.", "", 12,
            "estrutural: nota de rodape da pagina Ajustes em 12 + Faint (ficha-ajustes #40, frente S15)"),
        ("MainWindow.xaml", "TextBlock", "AppsWingetNote", "", "", 13,
            "estrutural: explicacao do winget da pagina Instalar apps no degrau secundario 13 (ficha-instalar-apps #22, frente S14)"),
        ("MainWindow.xaml", "TextBlock", "AppsDescText", "{Binding Description}", "", 12,
            "estrutural: descricao do app da pagina Instalar apps em 12 + Muted (ficha-instalar-apps #28, frente S14)"),
        ("MainWindow.xaml", "TextBlock", "AppsStatusText", "{Binding Status}", "", 13,
            "estrutural: status por app da pagina Instalar apps no degrau secundario 13 (ficha-instalar-apps #29, frente S14)"),
        ("MainWindow.xaml", "TextBlock", "StressLegendCpu", "CPU", "{StaticResource Mono}", 12,
            "estrutural: legenda do grafico de temperaturas em mono 12 (ficha-teste-de-estresse #19, frente S13)"),
        ("MainWindow.xaml", "TextBlock", "StressLegendGpu", "GPU", "{StaticResource Mono}", 12,
            "estrutural: legenda do grafico de temperaturas em mono 12 (ficha-teste-de-estresse #19, frente S13)"),
        ("MainWindow.xaml", "TextBlock", "StressLegendLimits", "limites", "{StaticResource Mono}", 12,
            "estrutural: legenda do grafico de temperaturas em mono 12 (ficha-teste-de-estresse #19, frente S13)"),
        ("MainWindow.xaml", "TextBlock", "MakerAdviceText", "{Binding Advice}", "", 13,
            "estrutural: orientacao da linha de dispositivo serial no degrau de apoio 13 + MaxWidth 720 (ficha-portas #40, frente S12)"),
        ("MainWindow.xaml", "TextBlock", "MakerPortsDevicesFootNote", "", "", 12,
            "estrutural: nota de rodape do cartao de dispositivos seriais em 12 + Faint (ficha-portas #44, frente S12)"),
        ("MainWindow.xaml", "TextBlock", "MakerPortsIdeFootNote", "", "", 12,
            "estrutural: nota de rodape do cartao Arduino IDE em 12 + Faint (ficha-portas #44, frente S12)"),
        ("MainWindow.xaml", "TextBlock", "StartupIntroNote", "", "", 13,
            "estrutural: paragrafo explicativo da Inicializacao no degrau de apoio 13 (ficha-inicializa-o #18, frente S11)"),
        ("MainWindow.xaml", "TextBlock", "StartupDetailText", "{Binding Detail}", "", 12,
            "estrutural: fabricante/detalhe da linha da Inicializacao em 12 + Muted (ficha-inicializa-o #24, frente S11)"),
        ("MainWindow.xaml", "TextBlock", "StartupSecondaryText", "{Binding SecondaryName}", "", 12,
            "estrutural: nome cru da linha da Inicializacao em 12 + Faint (ficha-inicializa-o #25, frente S11)"),
        ("MainWindow.xaml", "TextBlock", "StartupResult", "", "", 13,
            "estrutural: linha de resultado da Inicializacao no degrau de apoio 13 + Faint (ficha-inicializa-o #34, frente S11)"),
        ("MainWindow.xaml", "TextBlock", "StartupErrorText", "", "", 13,
            "estrutural: texto da caixa de erro de listagem da Inicializacao em 13 (ficha-inicializa-o #33, frente S11)"),
        ("MainWindow.xaml", "TextBlock", "StartupEmptyStateText", "Nada abre sozinho junto com o Windows neste PC. Se um programa passar a abrir, ele aparece aqui.", "", 13,
            "estrutural: sentenca do estado vazio desenhado da Inicializacao em 13 (ficha-inicializa-o #32, frente S11)"),
        ("MainWindow.xaml", "TextBlock", "StartupFootNote", "Desativar não desinstala: o programa continua no PC, só não abre junto com o Windows.", "", 12,
            "estrutural: nota de rodape da Inicializacao em 12 + Faint (ficha-inicializa-o #35, frente S11)"),
        ("MainWindow.xaml", "TextBlock", "ReportFilesNote", "Os arquivos de cada página também continuam nas páginas deles, abaixo.", "", 12,
            "estrutural: nota discreta da pagina Relatorio em 12 + Faint (ficha-relat-rio #19, frente S10)"),
        ("MainWindow.xaml", "TextBlock", "", "O que o programa já registrou: testes, alertas e mudanças.", "", 12,
            "estrutural: subtitulo da linha Historico na tabela do Relatorio em 12 + Faint (ficha-relat-rio #22, frente S10)"),
        ("MainWindow.xaml", "TextBlock", "", "A gravação de temperaturas e leituras, se você gravou uma.", "", 12,
            "estrutural: subtitulo da linha Sessao de sensores na tabela do Relatorio em 12 + Faint (ficha-relat-rio #22, frente S10)"),
        ("MainWindow.xaml", "TextBlock", "", "A última análise de jogo concluída, se houver.", "", 12,
            "estrutural: subtitulo da linha Sessao de jogo na tabela do Relatorio em 12 + Faint (ficha-relat-rio #22, frente S10)"),
        ("MainWindow.xaml", "TextBlock", "", "O pacote de suporte de desligamentos e travamentos.", "", 12,
            "estrutural: subtitulo da linha Resumo do episodio na tabela do Relatorio em 12 + Faint (ficha-relat-rio #22, frente S10)"),
        ("MainWindow.xaml", "TextBlock", "", "As suas escolhas no programa (sem chave de API).", "", 12,
            "estrutural: subtitulo da linha Preferencias na tabela do Relatorio em 12 + Faint (ficha-relat-rio #22, frente S10)"),
        ("MainWindow.xaml", "TextBlock", "", "O resumo da página Meu notebook, se foi gerado.", "", 12,
            "estrutural: subtitulo da linha Resumo do notebook na tabela do Relatorio em 12 + Faint (ficha-relat-rio #22, frente S10)"),
        ("MainWindow.xaml", "TextBlock", "", "{Binding Detail}", "", 12,
            "estrutural: detalhe do dispositivo de iluminação em 12 + Faint (ficha-integra-o #20, frente S8)"),
        ("MainWindow.xaml", "TextBlock", "LightEmptyStateText", "Nenhum dispositivo por aqui ainda — conecte uma integração acima e os aparelhos aparecem nesta lista.", "", 13,
            "estrutural: texto do estado vazio desenhado dos Dispositivos (secundário 13, ficha-integra-o #22, frente S8)"),
        ("Theme.xaml", "TextBlock", "chev", "\uE70D", "{StaticResource Icons}", 10,
            "glifo: chevron do cabeçalho de grupo da lateral (fonte Icons)"),
        ("Theme.xaml", "TextBlock", "grpGlyph", "{TemplateBinding Tag}", "{StaticResource Icons}", 10,
            "glifo: glifo do ladrilho do cabeçalho de grupo da lateral (fonte Icons, T7)"),
        ("Theme.xaml", "TextBlock", "check", "\uE73E", "{StaticResource Icons}", 12,
            "glifo: marca de seleção do MenuItem (fonte Icons)"),
        ("Theme.xaml", "TextBlock", "arrow", "\uE76C", "{StaticResource Icons}", 12,
            "glifo: seta de submenu do MenuItem (fonte Icons)"),
        ("MainWindow.xaml", "TextBlock", "", "{Binding GroupLabel}", "", 12,
            "estrutural: rótulo do grupo na linha de resultado do Ctrl+K (cabeçalho de grupo)"),
        ("MainWindow.xaml", "TextBlock", "", "\uE72A", "{StaticResource Icons}", 13,
            "glifo: ícone de abrir página no rodapé do Ctrl+K (fonte Icons)"),
        ("MainWindow.xaml", "TextBlock", "", "{Binding Icon}", "{StaticResource Icons}", 13,
            "glifo: ícone do componente no cartão da Minha máquina (fonte Icons)"),
        ("MainWindow.xaml", "TextBlock", "", "\uE70D", "{StaticResource Icons}", 12,
            "glifo: chevrons do grupo de sensores e da sessão (fonte Icons)"),
        ("MainWindow.xaml", "TextBlock", "", "●", "", 12,
            "glifo: ponto de estado desenhado como caractere, não é texto"),
        ("MainWindow.xaml", "TextBlock", "DashVerdictPillText", "Sem leitura", "", 12,
            "estrutural: pílula de estado do herói da Visão geral (desenho Mac, fatia PageDash)"),
        ("MainWindow.xaml", "TextBlock", "DashVerdictMeta", "", "", 12,
            "estrutural: meta do herói da Visão geral em 12 + Faint (spec D2-6, fatia PageDash)"),
        ("MainWindow.xaml", "TextBlock", "DashLiveGpuPillText", "OK", "", 12,
            "estrutural: pílula de estado do cartão de leitura da GPU (fatia PageDash)"),
        ("MainWindow.xaml", "TextBlock", "DashLiveDiskPillText", "Atenção", "", 12,
            "estrutural: pílula de estado do cartão de leitura do disco (fatia PageDash)"),
        ("MainWindow.xaml", "TextBlock", "DashLiveGpuSub", "", "", 13,
            "estrutural: subtítulo do cartão de leitura da GPU (secundário 13, fatia PageDash)"),
        ("MainWindow.xaml", "TextBlock", "DashLiveCpuSub", "", "", 13,
            "estrutural: subtítulo do cartão de leitura da CPU (secundário 13, fatia PageDash)"),
        ("MainWindow.xaml", "TextBlock", "DashLiveRamSub", "", "", 13,
            "estrutural: subtítulo do cartão de leitura da RAM (secundário 13, fatia PageDash)"),
        ("MainWindow.xaml", "TextBlock", "DashLiveDiskSub", "", "", 13,
            "estrutural: subtítulo do cartão de leitura do disco (secundário 13, fatia PageDash)"),
        ("MainWindow.xaml", "TextBlock", "DashScoreSub", "vários núcleos · nenhum teste ainda", "", 13,
            "estrutural: subtítulo do placar do benchmark da Visão geral (secundário 13, fatia PageDash)"),
        ("MainWindow.xaml", "TextBlock", "", "CPU", "", 12,
            "estrutural: rótulo da legenda do gráfico da Visão geral (fatia PageDash)"),
        ("MainWindow.xaml", "TextBlock", "", "GPU", "", 12,
            "estrutural: rótulo da legenda do gráfico da Visão geral (fatia PageDash)"),
        ("MainWindow.xaml", "TextBlock", "DashChartValue", "—", "{StaticResource Mono}", 12,
            "estrutural: valor atual da CPU na legenda do gráfico em Mono 12 (ficha 1 §2, frente Visão geral da Onda Excelência Visual)"),
        ("MainWindow.xaml", "TextBlock", "DashChartValue2", "—", "{StaticResource Mono}", 12,
            "estrutural: valor atual da GPU na legenda do gráfico em Mono 12 (ficha 1 §2, frente Visão geral da Onda Excelência Visual)"),
        // D3c (ficha 1 §1/§3, Onda Excelência Visual): a casca
        // estrutural da referência Mac mede 11,5 na faixa de
        // sensores/subtítulo/versão e 13/13,5 na busca do topo; a
        // coordenação fixou 12 (piso estrutural) e 13,5 nomeados
        // aqui, ocorrência a ocorrência.
        ("MainWindow.xaml", "TextBox", "PageSearchBox", "", "", 13.5,
            "estrutural: texto da busca do topo em 13,5 da referência (D3c, ficha 1 §1)"),
        ("MainWindow.xaml", "Button", "PaletteSearchClear", "\uE8BB", "", 12,
            "glifo: limpar do campo da paleta é o caractere de fechar, não é texto (D3c, ficha 1 §3)"),
        ("MainWindow.xaml", "TextBlock", "", "Windows 11 Pro", "", 12,
            "estrutural: subtítulo da marca da lateral (referência 11,5; D3c usa o piso estrutural 12)"),
        ("MainWindow.xaml", "TextBlock", "", "Sem temperatura e consumo da CPU", "", 12,
            "estrutural: título do aviso de elevação compacto do rodapé (D3c, ficha 1 §1)"),
        ("MainWindow.xaml", "TextBlock", "CpuSensorWarnText", "", "", 12,
            "estrutural: detalhe do aviso de elevação compacto do rodapé (D3c, ficha 1 §1)"),
        ("MainWindow.xaml", "Button", "BtnFixCpuSensors", "CORRIGIR", "", 12,
            "estrutural: ação do aviso de elevação compacto do rodapé (D3c, ficha 1 §1)"),
        ("MainWindow.xaml", "TextBlock", "", "RAM", "", 12,
            "estrutural: rótulo da faixa de sensores do rodapé (D3c, ficha 1 §1)"),
        ("MainWindow.xaml", "TextBlock", "SideTemp", "—", "{StaticResource Mono}", 12,
            "estrutural: valor da CPU na faixa de sensores do rodapé (D3c, ficha 1 §1)"),
        ("MainWindow.xaml", "TextBlock", "SideGpuTemp", "—", "{StaticResource Mono}", 12,
            "estrutural: valor da GPU na faixa de sensores do rodapé (D3c, ficha 1 §1)"),
        ("MainWindow.xaml", "TextBlock", "SideRamValue", "", "{StaticResource Mono}", 12,
            "estrutural: valor da RAM na faixa de sensores do rodapé (D3c, ficha 1 §1)"),
        ("MainWindow.xaml", "TextBlock", "SideVersion", "", "{StaticResource Mono}", 12,
            "estrutural: versão na linha do rodapé da lateral (referência 11,5; D3c usa o piso estrutural 12)"),
        // Meu PC (ficha 2, Onda Excelência Visual): os degraus
        // intermediários da gramática que a ficha mediu AUSENTES —
        // rótulo de campo e foot-note em 12, sub/meta em 13 —
        // nomeados ocorrência a ocorrência; o piso de leitura (14)
        // e o mínimo (12) não mudam.
        ("MainWindow.xaml", "TextBlock", "NotebookStatus", "Abrindo a leitura da máquina…", "", 12,
            "estrutural: meta do herói da ficha da máquina (ficha 2 §1.1)"),
        ("MainWindow.xaml", "TextBlock", "NotebookConfigKey", "{Binding Key}", "", 12,
            "estrutural: rótulo de campo da configuração da máquina (ficha 2 §1.1, T1)"),
        ("MainWindow.xaml", "TextBlock", "NotebookNoModelText", "", "", 12,
            "estrutural: foot-note da ficha sem modelo identificado (ficha 2 §1.1)"),
        ("MainWindow.xaml", "TextBlock", "DriveMeta", "{Binding Meta}", "", 12,
            "estrutural: meta do cartão de unidade (ficha 2 §1.1)"),
        ("MainWindow.xaml", "TextBlock", "GpuTileHeader", "{Binding Header}", "", 12,
            "estrutural: rótulo de campo da GPU (ficha 2 §3.1, T1)"),
        ("MainWindow.xaml", "TextBlock", "HealthMeta", "{Binding Meta}", "", 13,
            "estrutural: meta do cartão de saúde (ficha 2 §3.1)"),
        ("MainWindow.xaml", "TextBlock", "HealthMetricKey", "{Binding Key}", "", 12,
            "estrutural: rótulo de métrica do cartão de saúde (ficha 2 §3.1, T1)"),
        ("MainWindow.xaml", "TextBlock", "SensorDetail", "{Binding Detail}", "", 13,
            "estrutural: detalhe do cartão de sensor (ficha 2 §2.2)"),
        ("MainWindow.xaml", "TextBlock", "RangeText", "", "", 13,
            "estrutural: mín./máx. do cartão de sensor (ficha 2 §2.2)"),
        ("MainWindow.xaml", "TextBlock", "CategoryText", "{Binding Category}", "", 13,
            "estrutural: categoria do cartão de sensor (ficha 2 §2.2)"),
        ("MainWindow.xaml", "TextBlock", "NoReadingText", "SEM LEITURA", "", 12,
            "estrutural: texto da pílula SEM LEITURA na anatomia da casa (ficha 2 §2.2, T4)"),
        ("MainWindow.xaml", "TextBlock", "", "{Binding ItemCount, Converter={StaticResource SensorGroupCount}}", "", 12,
            "estrutural: contagem do grupo de sensores (ficha 2 §2.2)"),
        ("MainWindow.xaml", "TextBlock", "SensorEmpty", "", "", 13,
            "estrutural: estado vazio da busca de sensores (ficha 2 §2.2)"),
        ("MainWindow.xaml", "TextBlock", "SessionIntro", "Grave temperatura, carga e consumo de CPU/GPU a cada segundo (até 2 horas) com marcadores tipados (início de carga, travamento, tela apagou, clique/barulho), para diagnosticar travamento ou desligamento com dados; se o PC desligar durante a gravação, a sessão interrompida é recuperada aqui na próxima abertura. O CSV exportado não leva nome da máquina, série nem caminho.", "", 13,
            "estrutural: parágrafo de abertura da gravação de sessão (ficha 2 §2.2)"),
        ("MainWindow.xaml", "TextBlock", "GpuSubtitle", "", "", 13,
            "estrutural: subtítulo do destaque da GPU (ficha 2 §3.1)"),
        ("MainWindow.xaml", "TextBlock", "DiskFootnote", "", "", 12,
            "estrutural: foot-note S.M.A.R.T. de Componentes (ficha 2 §3.1)"),
        ("MainWindow.xaml", "TextBlock", "NetFootnote", "", "", 12,
            "estrutural: foot-note do teste de rede (ficha 2 §3.1)"),
        ("MainWindow.xaml", "TextBlock", "EnergyFootnote", "", "", 12,
            "estrutural: foot-note WMI/PSU da Energia (ficha 2 §4.1)"),
        ("Theme.xaml", "TextBlock", "CardMeta", "{Binding Meta}", "", 13,
            "estrutural: meta do cartão da Energia (ficha 2 §4.1)"),
        ("Theme.xaml", "TextBlock", "CardMetricKey", "{Binding Key}", "", 12,
            "estrutural: rótulo de métrica do cartão da Energia (ficha 2 §4.1, T1)"),
        // S1 Overlay (ficha-overlay P28, Onda Excelência Visual):
        // parágrafo secundário da grade "O que mostrar" em 13 Muted —
        // degrau de secundário da referência, nomeado pela ocorrência
        // exata (nome próprio OvItemsIntro, sem Text/Fonte literais).
        ("MainWindow.xaml", "TextBlock", "OvItemsIntro", "", "", 13,
            "estrutural: parágrafo da grade do overlay em 13 Muted (ficha-overlay P28, frente S1)"),
        // S2 FPS e gargalo (ficha-fps-e-gargalo, Onda Excelência
        // Visual): metadados do cartão de jogo e rótulo/valor dos
        // medidores no degrau 12–13 da referência (itens 20 e 38) e
        // rótulos da escala de equilíbrio em 13 (item 39) — nomeados
        // ocorrência a ocorrência; o piso de leitura (14) não muda.
        ("MainWindow.xaml", "TextBlock", "", "{Binding Genre}", "", 13,
            "estrutural: gênero do cartão de jogo, metadado 12–13 da referência (ficha-fps-e-gargalo item 20, frente S2)"),
        ("MainWindow.xaml", "TextBlock", "", "{Binding LowText}", "", 13,
            "estrutural: mínimos do cartão de jogo, metadado 12–13 da referência (ficha-fps-e-gargalo item 20, frente S2)"),
        ("MainWindow.xaml", "TextBlock", "", "{Binding Source}", "", 12,
            "estrutural: fonte do cartão de jogo, metadado 12–13 da referência (ficha-fps-e-gargalo item 20, frente S2)"),
        ("MainWindow.xaml", "TextBlock", "", "{Binding Detail}", "", 13,
            "estrutural: detalhe em 13 da referência — cartão de jogo (ficha-fps-e-gargalo item 20, frente S2) e detalhes das listas do Histórico (ficha-hist-rico item 29, frente S4); o casamento da guarda é por tupla no arquivo inteiro, sem distinção de página, e esta exceção é a que cobre as duas frentes"),
        ("MainWindow.xaml", "TextBlock", "", "{Binding Label}", "", 13,
            "estrutural: rótulo do medidor (template Meter compartilhado) em 13 da referência (ficha-fps-e-gargalo item 38, frente S2)"),
        ("MainWindow.xaml", "TextBlock", "", "{Binding Value}", "{StaticResource Mono}", 13,
            "estrutural: valor do medidor (template Meter compartilhado) em Mono 13 da referência (ficha-fps-e-gargalo item 38, frente S2)"),
        ("MainWindow.xaml", "TextBlock", "", "limita a GPU", "", 13,
            "estrutural: rótulo da escala de equilíbrio CPU x GPU em 13 (ficha-fps-e-gargalo item 39, frente S2)"),
        ("MainWindow.xaml", "TextBlock", "", "equilibrado", "", 13,
            "estrutural: rótulo central da escala de equilíbrio CPU x GPU em 13 (ficha-fps-e-gargalo item 39, frente S2)"),
        ("MainWindow.xaml", "TextBlock", "", "limita a CPU", "", 13,
            "estrutural: rótulo da escala de equilíbrio CPU x GPU em 13 (ficha-fps-e-gargalo item 39, frente S2)"),
        // Frente J (ficha-overlay §2, JANELA do overlay): os degraus
        // secundários da janela sobre o jogo que a ficha mede —
        // frametime e 1% low em 13 Mono, rótulo de sensor e rodapé
        // em 12 — nomeados ocorrência a ocorrência, no piso
        // estrutural da casa (12); o destaque (FPS) é 28.
        ("OverlayWindow.xaml", "TextBlock", "OFrameTime", "", "{StaticResource Mono}", 13,
            "estrutural: frametime da janela do overlay em 13 Mono Muted (ficha-overlay J13, frente J)"),
        ("OverlayWindow.xaml", "TextBlock", "OLow", "1% low —", "{StaticResource Mono}", 13,
            "estrutural: 1% low da janela do overlay em 13 Mono Muted (ficha-overlay J13, frente J)"),
        ("OverlayWindow.xaml", "TextBlock", "", "{Binding Label}", "", 12,
            "estrutural: rótulo de sensor da janela do overlay em 12 Muted (ficha-overlay J12, frente J)"),
        ("OverlayWindow.xaml", "TextBlock", "OGame", "", "", 12,
            "estrutural: rodapé (nome do jogo) da janela do overlay em 12 Faint (ficha-overlay J14, frente J)"),
        // S4 Histórico (ficha-hist-rico, Onda Excelência Visual):
        // detalhes/introduções no degrau secundário 13 da referência
        // (item 29), métricas do evento em Mono 13 (itens 29/30),
        // texto do aviso de leitura em 13 (item 38) e rodapé em 12
        // (item 39) — nomeados ocorrência a ocorrência; o piso de
        // leitura (14) não muda.
        ("MainWindow.xaml", "TextBlock", "", "{Binding Summary}", "", 13,
            "estrutural: resumo do evento do Histórico, secundário 13 da referência (ficha-hist-rico item 29, frente S4)"),
        ("MainWindow.xaml", "TextBlock", "", "{Binding Metrics}", "{StaticResource Mono}", 13,
            "estrutural: métricas do evento do Histórico em Mono 13 (ficha-hist-rico itens 29/30, frente S4)"),
        ("MainWindow.xaml", "TextBlock", "", "Medição mais recente contra as anteriores comparáveis, com a direção de cada métrica.", "", 13,
            "estrutural: introdução do Antes/Depois, secundário 13 da referência (ficha-hist-rico item 29, frente S4)"),
        ("MainWindow.xaml", "TextBlock", "ReportCompareSummary", "Use Comparar relatório para abrir o relatório JSON de outro PC (ou de antes de um upgrade) e comparar as métricas lado a lado, sem mesclar nada no seu histórico.", "", 13,
            "estrutural: introdução da Comparação com outro PC, secundário 13 da referência (ficha-hist-rico item 29, frente S4)"),
        ("MainWindow.xaml", "TextBlock", "HistoryWarningText", "", "", 13,
            "estrutural: texto do aviso de leitura do Histórico em 13 no bloco desenhado (ficha-hist-rico item 38, frente S4)"),
        ("MainWindow.xaml", "TextBlock", "", "O histórico fica salvo somente neste PC e pode ser exportado ou apagado a qualquer momento no botão Limpar acima.", "", 12,
            "estrutural: rodapé da página Histórico em 12 Faint (ficha-hist-rico item 39, frente S4)"),
        // S5 Drivers (ficha-drivers, Onda Excelência Visual): rótulos
        // da linha de versões da GPU em 12 com valores em Mono (item
        // 15), notas por fabricante e nota da placa-mãe em 12 Faint
        // (itens 16/17/23), descrição do Backup em 13 (item 25),
        // estado do Windows Update e vazio da lista em 13 nas caixas
        // desenhadas (itens 24/28) e sub da linha da lista em 12
        // (item 27) — nomeados ocorrência a ocorrência; o piso de
        // leitura (14) não muda.
        ("MainWindow.xaml", "TextBlock", "DrvGpuVersions", "", "", 12,
            "estrutural: rótulos Instalado/Mais recente da linha de versões da GPU em 12 Muted, valores em Mono no mesmo degrau (ficha-drivers item 15, frente S5)"),
        ("MainWindow.xaml", "TextBlock", "DrvNoteNvidia", "NVIDIA: o instalador é baixado do servidor oficial, a assinatura digital é conferida e um ponto de restauração é criado antes de abrir.", "", 12,
            "estrutural: nota NVIDIA do cartão da placa de vídeo em 12 Faint, visível só com GPU NVIDIA (ficha-drivers itens 16/17, frente S5)"),
        ("MainWindow.xaml", "TextBlock", "DrvNoteAmd", "AMD: o programa procura o instalador na página oficial do seu modelo (RX 400/500, RX Vega e RX série 5000 a 9000); se o site bloquear, use Abrir página oficial.", "", 12,
            "estrutural: nota AMD do cartão da placa de vídeo em 12 Faint, visível só com GPU AMD (ficha-drivers itens 16/17, frente S5)"),
        ("MainWindow.xaml", "TextBlock", "DrvNoteIntel", "Intel: só a página oficial.", "", 12,
            "estrutural: nota Intel do cartão da placa de vídeo em 12 Faint, visível só com GPU Intel (ficha-drivers itens 16/17, frente S5)"),
        ("MainWindow.xaml", "TextBlock", "DrvBoardNote", "ASUS, MSI, Gigabyte e outros não oferecem consulta automática de versões. Abrimos o suporte oficial do fabricante detectado (chipset, áudio, rede, BIOS). Se a página não abrir no seu modelo, digite o modelo mostrado acima na busca do site.", "", 12,
            "estrutural: nota do cartão Placa-mãe em 12 Faint (ficha-drivers item 23, frente S5)"),
        ("MainWindow.xaml", "TextBlock", "DrvBackupDesc", "Exporta todos os drivers de terceiros para Documentos\\ResetExplode-Drivers. Útil antes de formatar ou de trocar um driver.", "", 13,
            "estrutural: descrição do cartão Backup dos drivers no degrau secundário 13 (ficha-drivers item 25, frente S5)"),
        ("MainWindow.xaml", "TextBlock", "DrvWuList", "Ainda não pesquisado.", "", 13,
            "estrutural: estado/lista do Windows Update em 13 na caixa de estado desenhada (ficha-drivers item 24, frente S5)"),
        ("MainWindow.xaml", "TextBlock", "", "Nenhum driver de terceiros encontrado neste PC.", "", 13,
            "estrutural: texto do vazio da lista de drivers em 13 na caixa-sentença desenhada (ficha-drivers item 28, frente S5)"),
        ("MainWindow.xaml", "TextBlock", "DrvRowSub", "", "", 12,
            "estrutural: classe e fornecedor da linha da lista de drivers em 12 Muted (ficha-drivers item 27, frente S5)"),
        // Biblioteca (ficha-biblioteca #15/#33, frente S9): a
        // hierarquia 14/13/12 do detalhe e o sub da linha da lista —
        // rótulos de campo e textos secundários nomeados em 13,
        // caminho do .exe e nota de gráficos em 12; o piso de
        // leitura (14) não muda.
        ("MainWindow.xaml", "TextBlock", "", "{Binding Subtitle}", "", 12,
            "estrutural: subtítulo (loja) da linha da lista da Biblioteca em 12 + Faint (ficha-biblioteca #15, frente S9)"),
        ("MainWindow.xaml", "TextBlock", "LExeText", "", "", 12,
            "estrutural: caminho do .exe do detalhe da Biblioteca em 12 + Faint (ficha-biblioteca #33, frente S9)"),
        ("MainWindow.xaml", "TextBlock", "LGfxNote", "", "", 12,
            "estrutural: nota de gráficos do detalhe da Biblioteca em 12 + Faint (ficha-biblioteca #33, frente S9)"),
        ("MainWindow.xaml", "TextBlock", "", "Prioridade do processo", "", 13,
            "estrutural: rótulo de campo do detalhe da Biblioteca no degrau secundário 13 (ficha-biblioteca #33, frente S9)"),
        ("MainWindow.xaml", "TextBlock", "", "Modo de janela", "", 13,
            "estrutural: rótulo de campo do detalhe da Biblioteca no degrau secundário 13 (ficha-biblioteca #33, frente S9)"),
        ("MainWindow.xaml", "TextBlock", "", "Resolução", "", 13,
            "estrutural: rótulo de campo do detalhe da Biblioteca no degrau secundário 13 (ficha-biblioteca #33, frente S9)"),
        ("MainWindow.xaml", "TextBlock", "", "Taxa de atualização (Hz)", "", 13,
            "estrutural: rótulo de campo do detalhe da Biblioteca no degrau secundário 13 (ficha-biblioteca #33, frente S9)"),
        ("MainWindow.xaml", "TextBlock", "", "Tipo de argumento (depende do jogo)", "", 13,
            "estrutural: rótulo de campo do detalhe da Biblioteca no degrau secundário 13 (ficha-biblioteca #33, frente S9)"),
        ("MainWindow.xaml", "TextBlock", "", "Extras", "", 13,
            "estrutural: rótulo de campo do detalhe da Biblioteca no degrau secundário 13 (ficha-biblioteca #33, frente S9)"),
        ("MainWindow.xaml", "TextBlock", "LPerfNote", "", "", 13,
            "estrutural: nota de desempenho do detalhe da Biblioteca no degrau secundário 13 (ficha-biblioteca #33, frente S9)"),
        ("MainWindow.xaml", "TextBlock", "LAuxDesc", "", "", 13,
            "estrutural: descrição de Programas auxiliares da Biblioteca no degrau secundário 13 (ficha-biblioteca #33, frente S9)"),
        ("MainWindow.xaml", "TextBlock", "LSteamNow", "", "", 13,
            "estrutural: estado atual das opções da Steam no detalhe da Biblioteca em 13 (ficha-biblioteca #33, frente S9)"),
    };

    private static bool CasaExcecaoDeLiteral(
        (string Arquivo, string Elemento, string Nome, string Texto,
            string Fonte, double Valor, string Motivo) excecao,
        string arquivo, XElement elemento, double valor) =>
        excecao.Arquivo == arquivo
        && excecao.Valor == valor
        && excecao.Elemento == elemento.Name.LocalName
        && excecao.Nome == (elemento.Attribute(XNs + "Name")?.Value ?? "")
        && excecao.Texto == (elemento.Attribute("Text")?.Value
            ?? elemento.Attribute("Content")?.Value ?? "")
        && excecao.Fonte == (elemento.Attribute("FontFamily")?.Value ?? "");

    // Piso ESTRUTURAL (12) por estilo nomeado, para os setters de
    // FontSize. Estilo fora da tabela é leitura: piso 14.
    private static readonly Dictionary<string, double> PisoEstruturalPorEstilo =
        new()
        {
            ["Label"] = 12,
            ["Eyebrow"] = 12,
            ["NavHeader"] = 12,
            ["NavGroup"] = 12,
            // D3b (Pesquisa C §4.1/§4.8/§4.9): chip do segmentado é
            // rótulo de 12.5 medido (FsSegChip) e o texto da pílula
            // de estado é rótulo de 12 (FsPill) — ambos acima do
            // piso de rótulo (12) aprovado; entram como piso
            // estrutural nomeado, não como leitura de 14.
            ["Chip"] = 12.5,
            ["StatePillText"] = 12,
            // Frente 0 (fila D4 §4.3, Onda Excelência Visual): o
            // primário mede 13,5/550 na referência — exceção exata
            // nomeada, com o valor EXATO amarrado no
            // Frente0FundacaoTests (aqui é piso; lá é igualdade).
            ["PrimaryButton"] = 13.5,
            // Frente 0 (fila D4 §4.5): o item do trilho segmentado
            // herda o degrau de rótulo do Chip (12,5 medido).
            ["SegItem"] = 12.5,
            // Frente 0 (fila D4 §4.8): campos de texto e a busca do
            // topo medem 13,5 na referência — exceções exatas
            // nomeadas, com igualdade amarrada no
            // Frente0FundacaoTests e no TypographyScaleTests.
            ["TextBox"] = 13.5,
            ["PasswordBox"] = 13.5,
            ["SearchBox"] = 13.5,
        };

    // Glifo declarado em estilo: valor EXATO, nem piso — subir ou
    // descer sem atualizar esta tabela falha.
    private static readonly Dictionary<string, double> ValorExatoPorEstilo =
        new()
        {
            ["CaptionButton"] = 10,
        };

    // Exceções nomeadas do C#: rótulos de EIXO de gráfico — anotação
    // espacial do desenho; subir a fonte redesenharia os gráficos
    // (spec T1, item 1). Arquivo + trecho da linha + valor exato.
    // Correção M1 da revisão da PR #1225: os trechos são LONGOS e
    // ÚNICOS da linha do rótulo de eixo (texto + atribuição), não
    // substring curta — o antigo "°" de um caractere isentaria
    // qualquer linha futura com FontSize < 14 e um "°" em qualquer
    // ponto dela; agora só a linha exata do rótulo casa.
    private static readonly (string Arquivo, string TrechoDaLinha, double Valor, string Motivo)[]
        ExcecoesDeCodigo =
    {
        ("MainWindow.Dash.cs",
            "Text = DashChartMath.GridLabel(v, metric, System.Globalization.CultureInfo.CurrentCulture), FontSize = 12", 12,
            "rótulo de eixo do gráfico da Visão geral"),
        ("MainWindow.Dash.cs", "Text = xs[k], FontSize = 12", 12,
            "rótulo de eixo do gráfico da Visão geral"),
        ("MainWindow.xaml.cs", "Text = $\"{v:0}°\", FontSize = 12", 12,
            "rótulo de eixo (temperatura) do gráfico de sensores"),
    };

    private static string ContextoDe(XElement elemento)
    {
        string nome = elemento.Attribute(XNs + "Name")?.Value ?? "";
        string texto = elemento.Attribute("Text")?.Value
            ?? elemento.Attribute("Content")?.Value ?? "";
        string fonte = elemento.Attribute("FontFamily")?.Value ?? "";
        return $"nome={nome} texto={texto} fonte={fonte}";
    }

    private static List<(string Arquivo, XDocument Doc)> TodosOsXaml()
    {
        // Enumeração, não lista fixa: o App.xaml é o 5º XAML da raiz e
        // um 6º futuro nasce vigiado, não invisível (ajuste N3 da
        // conferência da spec).
        return Directory.GetFiles(Raiz, "*.xaml")
            .OrderBy(caminho => caminho, StringComparer.Ordinal)
            .Select(caminho => (Arquivo: Path.GetFileName(caminho)!,
                Doc: XDocument.Load(caminho)))
            .ToList();
    }

    private static readonly XNamespace XamlNs =
        "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace XNs =
        "http://schemas.microsoft.com/winfx/2006/xaml";

    [Fact]
    public void Foco_AnelNormativoExisteNoTema()
    {
        // Passo 4 da ordem de 2026-12-19 16:29: o anel e um recurso
        // unico e normativo (2px no acento, afastado 2px), nao 18
        // gatilhos copiados a mao com valores divergentes.
        XDocument tema = XDocument.Parse(Tema());
        XElement anel = tema.Descendants(XamlNs + "Style")
            .Single(e => e.Attribute(XNs + "Key")?.Value == "FocusRing");
        string xaml = anel.ToString();
        Assert.Contains("Rectangle", xaml);
        Assert.Contains("StrokeThickness=\"2\"", xaml);
        Assert.Contains("Margin=\"-2\"", xaml);
        Assert.Contains("Accent", xaml);
    }

    [Fact]
    public void Foco_TodoEstiloInterativoTemAnelOuHerda()
    {
        // Fecha o furo A6 da revisao de foco: a guarda antiga listava
        // estilos a mao e o SearchBox, estilo novo da remodelacao,
        // ficou de fora dela. Agora a regra e por enumeracao: TODO
        // estilo de tipo interativo declara o anel ou herda por
        // BasedOn de quem declara (OutlineButton de PrimaryButton,
        // CloseButton de CaptionButton, SearchBox do TextBox implicito
        // - e o SearchBox tambem declara, por garantia). Estilo novo
        // sem anel e sem heranca falha aqui, nao em silencio.
        string[] interativos =
        {
            "Button", "RadioButton", "ToggleButton", "CheckBox",
            "TextBox", "PasswordBox", "Slider", "ListBox",
            "ListBoxItem", "DataGrid",
        };
        XDocument tema = XDocument.Parse(Tema());
        var semAnel = new List<string>();
        foreach (XElement estilo in tema.Descendants(XamlNs + "Style"))
        {
            string? tipo = estilo.Attribute("TargetType")?.Value;
            if (tipo is null || !interativos.Contains(tipo))
                continue;
            bool declara = estilo.Elements(XamlNs + "Setter").Any(e =>
                e.Attribute("Property")?.Value == "FocusVisualStyle"
                && (e.Attribute("Value")?.Value.Contains("FocusRing") ?? false));
            bool herda = estilo.Attribute("BasedOn") is not null;
            if (!declara && !herda)
                semAnel.Add(estilo.Attribute(XNs + "Key")?.Value ?? tipo);
        }
        Assert.True(semAnel.Count == 0,
            "Estilos interativos sem anel de foco: " +
            string.Join(", ", semAnel));
    }

    [Fact]
    public void Xaml_LiteraisDeFonte_PisoDeLeituraComExcecoesNomeadas()
    {
        // Todo literal FontSize="N" (incl. o anexado TextElement.
        // FontSize) em qualquer XAML da raiz: leitura >= 14; abaixo
        // disso, só o que casar exatamente com uma exceção nomeada de
        // ExcecoesDeLiteral (estrutural de grupo ou glifo).
        var ofensores = new List<string>();
        foreach (var (arquivo, doc) in TodosOsXaml())
        {
            if (doc.Root is null)
                continue;
            foreach (XElement elemento in doc.Root.DescendantsAndSelf())
            {
                foreach (XAttribute atributo in elemento.Attributes())
                {
                    if (!atributo.Name.LocalName.EndsWith(
                            "FontSize", StringComparison.Ordinal))
                        continue;
                    if (!double.TryParse(atributo.Value, NumberStyles.Float,
                            CultureInfo.InvariantCulture, out double valor))
                        continue; // binding ou recurso: não é literal
                    if (valor >= PisoLeitura)
                        continue;
                    string contexto = ContextoDe(elemento);
                    bool coberto = ExcecoesDeLiteral.Any(e =>
                        CasaExcecaoDeLiteral(e, arquivo, elemento, valor));
                    if (!coberto)
                        ofensores.Add(
                            $"{arquivo}: {elemento.Name.LocalName} " +
                            $"{contexto} = {atributo.Value}");
                }
            }
        }
        Assert.True(ofensores.Count == 0,
            "FontSize literal abaixo do piso de leitura (14) sem " +
            "exceção nomeada: " + string.Join("; ", ofensores));
    }

    // Varredura de setters de UM documento, separada do teste para o
    // caso plantado em trigger poder exercitar a MESMA lógica sem
    // tocar em XAML real. Correção A1 da revisão da PR #1225: a
    // enumeração é por DESCENDÊNCIA dentro do Style
    // (Descendants), não só filhos diretos (Elements) — setter dentro
    // de Style.Triggers (Trigger/DataTrigger) ou de trigger de
    // template também é setter do estilo e responde pela tabela.
    // Correção A2 da re-revisão da PR #1225: setter de FontSize FORA
    // de qualquer Style também é vigiado — a enumeração dos XAML
    // reais mostra os contêineres vivos fora de Style: os 3 blocos
    // DataTemplate.Triggers do MainWindow.xaml (hoje só com setters
    // de Visibility/HorizontalAlignment/Text/Foreground/Style, nenhum
    // de FontSize) e, como contêiner possível, ControlTemplate avulso
    // declarado como recurso (hoje todos os ControlTemplate vivem
    // dentro de Style, via Setter de Template). A varredura é
    // genérica — todo Setter de FontSize sem ancestral Style, em
    // qualquer contêiner (DataTemplate.Triggers, ControlTemplate
    // avulso ou outro que nasça) — e o piso é o de LEITURA (14):
    // fora de Style não há tabela por estilo, e texto atingido por
    // trigger de template é texto de leitura por padrão. Nenhuma
    // exceção nomeada nova: nenhum setter real fora de Style existe
    // hoje abaixo de 14 (na verdade, nenhum de FontSize). Setter que
    // NÃO é de FontSize não entra; setter dentro de Style continua
    // só pela tabela acima, sem dupla contagem.
    private static List<string> OfensoresDeSetter(string arquivo, XDocument doc)
    {
        var ofensores = new List<string>();
        foreach (XElement estilo in doc.Descendants(XamlNs + "Style"))
        {
            string identidade = estilo.Attribute(XNs + "Key")?.Value
                ?? estilo.Attribute("TargetType")?.Value ?? "?";
            foreach (XElement setter in estilo
                .Descendants(XamlNs + "Setter")
                .Where(s => s.Attribute("Property")?.Value == "FontSize"))
            {
                double valor = double.Parse(
                    setter.Attribute("Value")!.Value,
                    CultureInfo.InvariantCulture);
                if (ValorExatoPorEstilo.TryGetValue(
                        identidade, out double exato))
                {
                    if (valor != exato)
                        ofensores.Add(
                            $"{arquivo}: estilo {identidade} = " +
                            $"{valor} (glifo, valor exato {exato})");
                    continue;
                }
                double piso = PisoEstruturalPorEstilo.TryGetValue(
                    identidade, out double estrutural)
                    ? estrutural
                    : PisoLeitura;
                if (valor < piso)
                    ofensores.Add(
                        $"{arquivo}: estilo {identidade} = {valor} " +
                        $"(piso {piso})");
            }
        }
        foreach (XElement setter in doc.Descendants(XamlNs + "Setter")
            .Where(s => s.Attribute("Property")?.Value == "FontSize"))
        {
            if (setter.Ancestors(XamlNs + "Style").Any())
                continue; // já vigiado pela tabela por estilo, acima
            if (!double.TryParse(setter.Attribute("Value")?.Value,
                    NumberStyles.Float, CultureInfo.InvariantCulture,
                    out double valor))
                continue; // binding ou recurso: não é literal
            if (valor >= PisoLeitura)
                continue;
            XElement? molde = setter.Ancestors().FirstOrDefault(a =>
                a.Name.LocalName is "DataTemplate" or "ControlTemplate");
            string conteiner = molde is null
                ? "sem Style nem template"
                : $"{molde.Name.LocalName} " +
                    (molde.Attribute(XNs + "Key")?.Value
                        ?? molde.Attribute("DataType")?.Value
                        ?? molde.Attribute("TargetType")?.Value ?? "");
            string alvo = setter.Attribute("TargetName")?.Value ?? "";
            ofensores.Add(
                $"{arquivo}: setter fora de Style ({conteiner.Trim()} " +
                $"alvo={alvo}) = {valor} (piso {PisoLeitura})");
        }
        return ofensores;
    }

    [Fact]
    public void Xaml_SettersDeFonte_TabelaDePisosPorEstilo()
    {
        // Setter era o furo maior da guarda antiga: <Setter
        // Property="FontSize" Value="12"/> não contém FontSize="12" e
        // passava invisível. Agora cada estilo (nomeado, implícito ou
        // local de página) responde pela tabela: estrutural nomeado
        // >= 12, glifo nomeado = valor exato, todo o resto >= 14; e
        // setter de FontSize fora de Style (correção A2) responde
        // pelo piso de leitura (14).
        var ofensores = new List<string>();
        foreach (var (arquivo, doc) in TodosOsXaml())
            ofensores.AddRange(OfensoresDeSetter(arquivo, doc));
        Assert.True(ofensores.Count == 0,
            "Setter de FontSize abaixo do piso do estilo: " +
            string.Join("; ", ofensores));
    }

    [Fact]
    public void Xaml_SetterDeFonte_EmTriggerDeEstilo_EhVigiado()
    {
        // Caso plantado da correção A1 (revisão da PR #1225): setter
        // de FontSize dentro de Style.Triggers NÃO é filho direto do
        // Style — com a enumeração antiga (Elements) ele nascia
        // verde; com descendência, o mesmo documento em 11 é ofensor
        // e em 14 (piso de leitura) não é. O plantado vive só neste
        // documento em memória, nunca num XAML real.
        const string molde = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
              <Window.Resources>
                <Style x:Key="Plantado" TargetType="TextBlock">
                  <Style.Triggers>
                    <DataTrigger Binding="{Binding Ativo}" Value="True">
                      <Setter Property="FontSize" Value="VALOR" />
                    </DataTrigger>
                  </Style.Triggers>
                </Style>
              </Window.Resources>
            </Window>
            """;
        XDocument plantado11 = XDocument.Parse(
            molde.Replace("VALOR", "11", StringComparison.Ordinal));
        Assert.NotEmpty(OfensoresDeSetter("Plantado.xaml", plantado11));
        XDocument plantado14 = XDocument.Parse(
            molde.Replace("VALOR", "14", StringComparison.Ordinal));
        Assert.Empty(OfensoresDeSetter("Plantado.xaml", plantado14));
    }

    [Fact]
    public void Xaml_SetterDeFonte_ForaDeEstilo_EhVigiado()
    {
        // Caso plantado da correção A2 (re-revisão da PR #1225):
        // setter de FontSize em trigger de template FORA de qualquer
        // Style não é descendente de Style nenhum — com a varredura
        // anterior (só descendentes de Style) ele nascia verde; agora
        // responde pelo piso de leitura (14). Dois contêineres
        // plantados, no mesmo padrão do caso de A1: DataTemplate.
        // Triggers (estrutura viva do MainWindow.xaml, com setters
        // sobre RangeText/CategoryText) e ControlTemplate avulso
        // como recurso. Em 11 os dois são ofensores; em 14, nenhum.
        // Os plantados vivem só nestes documentos em memória, nunca
        // num XAML real.
        const string moldeDataTemplate = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
              <Window.Resources>
                <DataTemplate x:Key="PlantadoCartao">
                  <TextBlock x:Name="RangeText" FontSize="14" />
                  <DataTemplate.Triggers>
                    <DataTrigger Binding="{Binding Ativo}" Value="True">
                      <Setter TargetName="RangeText" Property="FontSize" Value="VALOR" />
                    </DataTrigger>
                  </DataTemplate.Triggers>
                </DataTemplate>
              </Window.Resources>
            </Window>
            """;
        const string moldeControlTemplate = """
            <Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
              <Window.Resources>
                <ControlTemplate x:Key="PlantadoTemplate" TargetType="TextBlock">
                  <TextBlock FontSize="14" />
                  <ControlTemplate.Triggers>
                    <Trigger Property="IsMouseOver" Value="True">
                      <Setter Property="FontSize" Value="VALOR" />
                    </Trigger>
                  </ControlTemplate.Triggers>
                </ControlTemplate>
              </Window.Resources>
            </Window>
            """;
        foreach (string molde in new[]
            { moldeDataTemplate, moldeControlTemplate })
        {
            XDocument plantado11 = XDocument.Parse(
                molde.Replace("VALOR", "11", StringComparison.Ordinal));
            Assert.NotEmpty(OfensoresDeSetter("Plantado.xaml", plantado11));
            XDocument plantado14 = XDocument.Parse(
                molde.Replace("VALOR", "14", StringComparison.Ordinal));
            Assert.Empty(OfensoresDeSetter("Plantado.xaml", plantado14));
        }
    }

    // Descendants, como na varredura de setters (correção A1): o
    // valor nomeado é o do estilo, esteja o setter direto ou aninhado.
    private static double FonteDoEstilo(XDocument tema, string chave) =>
        double.Parse(
            tema.Descendants(XamlNs + "Style")
                .Single(e => e.Attribute(XNs + "Key")?.Value == chave)
                .Descendants(XamlNs + "Setter")
                .Single(s => s.Attribute("Property")?.Value == "FontSize")
                .Attribute("Value")!.Value,
            CultureInfo.InvariantCulture);

    private static double FonteDoImplicito(XDocument tema, string tipo) =>
        double.Parse(
            tema.Descendants(XamlNs + "Style")
                .Single(e => e.Attribute(XNs + "Key") is null
                          && e.Attribute("TargetType")?.Value == tipo)
                .Descendants(XamlNs + "Setter")
                .Single(s => s.Attribute("Property")?.Value == "FontSize")
                .Attribute("Value")!.Value,
            CultureInfo.InvariantCulture);

    // Valores nomeados da spec T1 no tema: quem sobe, quem fica.
    [Theory]
    [InlineData("Caption", 14)]
    [InlineData("StatusOk", 14)]
    [InlineData("StatusWarning", 14)]
    [InlineData("Chip", 12.5)]
    public void Tema_EstiloDeLeitura_NoValorDaSpecT1(string chave, double esperado)
    {
        Assert.Equal(esperado, FonteDoEstilo(
            XDocument.Parse(Tema()), chave));
    }

    [Theory]
    [InlineData("Label")]
    [InlineData("Eyebrow")]
    [InlineData("NavHeader")]
    [InlineData("NavGroup")]
    public void Tema_EstiloEstrutural_PermaneceEm12(string chave)
    {
        Assert.Equal(PisoEstrutural, FonteDoEstilo(
            XDocument.Parse(Tema()), chave));
    }

    [Theory]
    [InlineData("DataGridColumnHeader")]
    [InlineData("ToolTip")]
    public void Tema_ImplicitoDeLeitura_NoValorDaSpecT1(string tipo)
    {
        Assert.Equal(PisoLeitura, FonteDoImplicito(
            XDocument.Parse(Tema()), tipo));
    }

    [Fact]
    public void Tema_CaptionButton_GlifoNoValorExato()
    {
        Assert.Equal(10, FonteDoEstilo(
            XDocument.Parse(Tema()), "CaptionButton"));
    }

    [Fact]
    public void Janela_CorpoPadraoEh14()
    {
        // Corpo padrão da janela na escala da especificação (14px);
        // era 13px, o corpo efetivo que a revisão adversarial apontou.
        string texto = File.ReadAllText(Path.Combine(Raiz, "MainWindow.xaml"));
        Match raiz = Regex.Match(texto, "<Window[^>]*FontSize=\"([0-9.]+)\"",
            RegexOptions.Singleline);
        Assert.True(raiz.Success, "janela sem FontSize declarado");
        Assert.Equal("14", raiz.Groups[1].Value);
    }

    [Fact]
    public void Codigo_FontSize_PisoDeLeituraComExcecoesDeEixo()
    {
        // Texto gerado em código não passa por XAML nenhum: sem esta
        // varredura, os casos saneados voltariam em silêncio com a CI
        // verde. Varredura na RAIZ do projeto do app, de propósito SEM
        // recursão (ajuste N4 da conferência da spec): todos os .cs do
        // app moram na raiz; recursão a partir dela varreria a pasta-
        // irmã ResetExplode.Tests (que guarda os literais desta
        // própria guarda) e os bin/obj gerados — falso positivo pelo
        // motivo errado. Cobre FontSize = N e SetValue(
        // FontSizeProperty, N), que a regex antiga não enxergava.
        var ofensores = new List<string>();
        foreach (string caminho in Directory.GetFiles(Raiz, "*.cs"))
        {
            string arquivo = Path.GetFileName(caminho);
            foreach (string linha in File.ReadLines(caminho))
            {
                foreach (Match m in Regex.Matches(linha,
                    @"FontSize\s*=\s*([0-9.]+)" +
                    @"|SetValue\(\s*FontSizeProperty\s*,\s*([0-9.]+)"))
                {
                    string bruto = m.Groups[1].Success
                        ? m.Groups[1].Value
                        : m.Groups[2].Value;
                    double valor = double.Parse(
                        bruto, CultureInfo.InvariantCulture);
                    if (valor >= PisoLeitura)
                        continue;
                    bool coberto = ExcecoesDeCodigo.Any(e =>
                        e.Arquivo == arquivo && valor == e.Valor
                        && linha.Contains(e.TrechoDaLinha,
                            StringComparison.Ordinal));
                    if (!coberto)
                        ofensores.Add($"{arquivo}: {m.Value}");
                }
            }
        }
        Assert.True(ofensores.Count == 0,
            "FontSize abaixo do piso de leitura (14) no C# sem " +
            "exceção nomeada: " + string.Join("; ", ofensores));
    }

    [Fact]
    public void CartoesDeSensor_RodapeNosDegrausDaFicha2_AntiRegressao()
    {
        // Amarração com a spec de Sensores: mín./máx. (RangeText),
        // categoria (CategoryText) e a pílula SEM LEITURA do
        // SensorCardTemplate. Nasceram em 14 na frente de Sensores
        // (#1221, ajuste N7) e a ficha 2 da Onda Excelência Visual
        // os desceu aos degraus da gramática — 13 no rodapé e 12 no
        // texto da pílula da casa. Aqui é a trava de regressão com
        // os valores EXATOS novos: nem voltar a 14 (hierarquia
        // achatada da ficha) nem descer abaixo do piso de rótulo.
        XDocument janela = XDocument.Load(
            Path.Combine(Raiz, "MainWindow.xaml"));
        XElement cartao = janela.Descendants(XamlNs + "DataTemplate")
            .Single(e => e.Attribute(XNs + "Key")?.Value
                == "SensorCardTemplate");
        foreach (string nome in new[] { "RangeText", "CategoryText" })
        {
            XElement bloco = cartao.Descendants(XamlNs + "TextBlock")
                .Single(e => e.Attribute(XNs + "Name")?.Value == nome);
            double valor = double.Parse(
                bloco.Attribute("FontSize")!.Value,
                CultureInfo.InvariantCulture);
            Assert.True(valor == 13,
                $"{nome} do cartão de sensor em {valor} (ficha 2: 13)");
        }
        XElement pilula = cartao.Descendants(XamlNs + "TextBlock")
            .Single(e => e.Attribute("Text")?.Value == "SEM LEITURA");
        double fontePilula = double.Parse(
            pilula.Attribute("FontSize")!.Value,
            CultureInfo.InvariantCulture);
        Assert.True(fontePilula == 12,
            $"SEM LEITURA do cartão de sensor em {fontePilula} (ficha 2: 12)");
    }
}


