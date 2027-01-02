using System.Xml.Linq;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Refação da página de Ajustes (spec-ajustes-mac aprovada, Onda Força
/// Total): 5 cartões agrupados numa coluna (a fatia 3C-F3 do serviço
/// de sensores acrescentou um sexto cartão, SERVIÇO DE SENSORES,
/// entre ATUALIZAÇÃO e APRESENTAÇÃO — premissa atualizada no PR da
/// fatia, com o motivo no teste dos grupos) (o teto de 880px virou o
/// teto da casa, 1280, no rodízio de 2026-12-23, defeito 5), interruptores
/// 51x31 pelo estilo SettingsSwitch (os elementos seguem CheckBox, com
/// os mesmos nomes, Click e IsChecked), um único botão primário
/// (EXPORTAR), pílulas de estado fiéis aos interruptores e a DECISÃO D1
/// — o retorno de exportar/importar mora na própria página
/// (SettingsTransferStatus), não mais no HistorySummary do Histórico.
/// "Intervalo de leitura" NÃO existe no código e não pode nascer aqui:
/// é pendência de Gabriel (§1.1/§7 da spec).
/// </summary>
public sealed class SettingsRefacaoGuardTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2006/xaml";

    private static XDocument Janela() =>
        XDocument.Load(Path.Combine(Raiz, "MainWindow.xaml"));

    private static XElement Pagina(XDocument janela) =>
        janela.Descendants(Xaml + "ScrollViewer")
            .Single(e => e.Attribute(X + "Name")?.Value == "PageSettings");

    private static XElement Nomeado(XElement pagina, string nome) =>
        pagina.Descendants().Single(e => e.Attribute(X + "Name")?.Value == nome);

    private static string Historico() =>
        File.ReadAllText(Path.Combine(Raiz, "MainWindow.History.cs"));

    private static string Corpo(string fonte, string assinatura)
    {
        int i = fonte.IndexOf(assinatura, StringComparison.Ordinal);
        Assert.True(i >= 0, assinatura);
        int abre = fonte.IndexOf('{', i);
        int prof = 0;
        for (int j = abre; j < fonte.Length; j++)
        {
            if (fonte[j] == '{') prof++;
            else if (fonte[j] == '}' && --prof == 0) return fonte[abre..(j + 1)];
        }
        throw new InvalidOperationException(assinatura);
    }

    [Fact]
    public void SeisGrupos_CartoesAgrupadosNaOrdemDaSpec()
    {
        var pagina = Pagina(Janela());
        var cartoes = pagina.Descendants(Xaml + "Border")
            .Where(e => e.Attribute("Style")?.Value == "{StaticResource GlassCard}")
            .ToList();
        // Eram 5 cartões até a fatia 3C-F3 do serviço de sensores
        // acrescentar a seção SERVIÇO DE SENSORES (estado do
        // serviço + botão Remover, entre ATUALIZAÇÃO e
        // APRESENTAÇÃO): a premissa sobe para 6 com o grupo novo
        // na ordem — a seção só aparece quando o serviço existe,
        // mas o cartão mora na página como os demais.
        Assert.Equal(6, cartoes.Count);
        // Cabeçalhos de grupo na ordem da spec §3, com o grupo do
        // serviço de sensores (3C-F3) na posição dele.
        string texto = pagina.ToString();
        int anterior = -1;
        foreach (string grupo in new[]
        {
            "ALERTAS", "SENTINELA", "ATUALIZAÇÃO", "SERVIÇO DE SENSORES",
            "APRESENTAÇÃO", "PREFERÊNCIAS TRANSFERÍVEIS",
        })
        {
            int pos = texto.IndexOf(grupo, StringComparison.Ordinal);
            Assert.True(pos > anterior, grupo);
            anterior = pos;
        }
        // Divisórias recuadas internas (18px): 2 no cartão de Alertas
        // e 1 no de Atualização.
        var divisores = pagina.Descendants(Xaml + "Border")
            .Where(e => e.Attribute("Height")?.Value == "1"
                        && (e.Attribute("Margin")?.Value ?? "").StartsWith("18,", StringComparison.Ordinal))
            .ToList();
        Assert.Equal(3, divisores.Count);
        // Coluna no teto da casa, 1280 (§2.2 dizia 880; o rodízio
        // de 2026-12-23, defeito 5, trocou pelo teto da casa).
        // Revalidação de 2026-12-24 (defeito 6): a largura foi
        // igualada às irmãs Sensores/Componentes — sem teto e sem
        // centramento; a coluna estica até as margens da janela.
        var coluna = pagina.Descendants(Xaml + "StackPanel").First();
        Assert.Null(coluna.Attribute("MaxWidth"));
        Assert.Null(coluna.Attribute("HorizontalAlignment"));
    }

    [Fact]
    public void SeisInterruptores_CheckBoxComSettingsSwitchENomesPreservados()
    {
        var pagina = Pagina(Janela());
        var esperados = new Dictionary<string, string>
        {
            ["ChkThermalAlerts"] = "ThermalAlerts_Changed",
            ["ChkBatteryAlerts"] = "BatteryAlerts_Changed",
            ["ChkResourceAlerts"] = "ResourceAlerts_Changed",
            ["ChkSentinel"] = "Sentinel_Changed",
            ["ChkAutoUpdate"] = "AutoUpdate_Changed",
            ["ChkLowMode"] = "LowMode_Changed",
        };
        foreach (var (nome, handler) in esperados)
        {
            var chk = Nomeado(pagina, nome);
            Assert.Equal(Xaml + "CheckBox", chk.Name);
            Assert.Equal("{StaticResource SettingsSwitch}", chk.Attribute("Style")?.Value);
            Assert.Equal(handler, chk.Attribute("Click")?.Value);
            Assert.False(string.IsNullOrWhiteSpace(
                chk.Attribute("AutomationProperties.Name")?.Value), nome);
        }
        // Nenhum CheckBox da página fora do estilo de interruptor.
        Assert.All(pagina.Descendants(Xaml + "CheckBox"),
            e => Assert.Equal("{StaticResource SettingsSwitch}", e.Attribute("Style")?.Value));
        // Nomes preservados da spec §4.
        foreach (string nome in new[] { "BtnCheckUpdate", "UpdateStatusText", "SettingsTransferStatus" })
            _ = Nomeado(pagina, nome);
    }

    [Fact]
    public void SettingsSwitch_Capsula51x31VerdeAoLigar()
    {
        var tema = XDocument.Load(Path.Combine(Raiz, "Theme.xaml"));
        var estilo = tema.Descendants(Xaml + "Style")
            .Single(e => e.Attribute(X + "Key")?.Value == "SettingsSwitch");
        Assert.Equal("CheckBox", estilo.Attribute("TargetType")?.Value);
        string texto = estilo.ToString();
        Assert.Contains("Width\" Value=\"51\"", texto);
        Assert.Contains("Height\" Value=\"31\"", texto);
        Assert.Contains("SwitchOn", texto);
        Assert.Contains("SwitchOff", texto);
    }

    [Fact]
    public void UmUnicoPrimario_Exportar()
    {
        var pagina = Pagina(Janela());
        var primarios = pagina.Descendants(Xaml + "Button")
            .Where(e => e.Attribute("Style")?.Value == "{StaticResource PrimaryButton}")
            .ToList();
        var unico = Assert.Single(primarios);
        Assert.Equal("BtnSettingsExport_Click", unico.Attribute("Click")?.Value);
        Assert.Equal("EXPORTAR PREFERÊNCIAS em JSON sem segredos nem caminhos",
            unico.Attribute("AutomationProperties.Name")?.Value);
        var importar = pagina.Descendants(Xaml + "Button")
            .Single(e => e.Attribute("Click")?.Value == "BtnSettingsImport_Click");
        Assert.Equal("{StaticResource OutlineButton}", importar.Attribute("Style")?.Value);
        Assert.Equal("IMPORTAR PREFERÊNCIAS de arquivo JSON validado",
            importar.Attribute("AutomationProperties.Name")?.Value);
        var verificar = Nomeado(pagina, "BtnCheckUpdate");
        Assert.Equal("{StaticResource OutlineButton}", verificar.Attribute("Style")?.Value);
        Assert.Equal("Verificar atualização do RESET EXPLODE agora",
            verificar.Attribute("AutomationProperties.Name")?.Value);
        Assert.Equal("BtnCheckUpdate_Click", verificar.Attribute("Click")?.Value);
    }

    [Fact]
    public void LimiaresERodape_TextosReaisDaSpec()
    {
        string texto = Pagina(Janela()).ToString();
        foreach (string fato in new[]
        {
            "95 °C", "88 °C", "30 s", "92%", "60 s", "2 h", "CSV",
            "SHA-256", "uma vez por dia",
            "Tudo fica neste PC, sem telemetria externa. Cada mudança vale na hora e é lembrada na próxima abertura.",
        })
            Assert.Contains(fato, texto);
    }

    [Fact]
    public void D1_RetornoDeExportarImportarNaPropriaPagina()
    {
        var pagina = Pagina(Janela());
        var status = Nomeado(pagina, "SettingsTransferStatus");
        Assert.Equal("14", status.Attribute("FontSize")?.Value);
        Assert.Equal("Collapsed", status.Attribute("Visibility")?.Value);
        string fonte = Historico();
        foreach (string assinatura in new[]
        {
            "private void BtnSettingsExport_Click(object sender, RoutedEventArgs e)",
            "private void BtnSettingsImport_Click(object sender, RoutedEventArgs e)",
        })
        {
            string corpo = Corpo(fonte, assinatura);
            Assert.Contains("SettingsTransferStatus.Text", corpo);
            Assert.Contains("SettingsTransferStatus.Visibility = Visibility.Visible;", corpo);
            Assert.DoesNotContain("HistorySummary", corpo);
        }
        // O resumo do Histórico segue vivo fora dos dois handlers.
        Assert.Contains("HistorySummary.Text = HistoryPresentation.Summary(", fonte);
    }

    [Fact]
    public void Pilulas_AcompanhamOsInterruptores()
    {
        var pagina = Pagina(Janela());
        Assert.Equal("Desligada", Nomeado(pagina, "PillSentinelText").Attribute("Text")?.Value);
        Assert.Equal("Modo completo ativo", Nomeado(pagina, "PillLowText").Attribute("Text")?.Value);
        string fonte = Historico();
        string ajudante = Corpo(fonte, "private void RefreshSettingsPills()");
        Assert.Contains("PillThermal.Visibility", ajudante);
        Assert.Contains("PillResource.Visibility", ajudante);
        Assert.Contains("\"Modo Low ativo\"", ajudante);
        Assert.Contains("\"Ativa\"", ajudante);
        // Chamadas: a sincronização dos Ajustes (SyncSettingsControls,
        // chamada por RefreshHistory e pela abertura da página de
        // Ajustes), os 4 handlers de MainWindow.History.cs e os dois
        // caminhos do Low. MF-AJUSTES-SINCRONIA: a repintura mora na
        // sincronização, que o RefreshHistory delega — a intenção
        // (pílula acompanha o interruptor a cada repintura) segue
        // travada aqui.
        Assert.Contains("SyncSettingsControls();",
            Corpo(fonte, "private void RefreshHistory(bool anunciar = false)"));
        Assert.Contains("RefreshSettingsPills();",
            Corpo(fonte, "private void SyncSettingsControls()"));
        foreach (string assinatura in new[]
        {
            "private void ThermalAlerts_Changed(object sender, RoutedEventArgs e)",
            "private void BatteryAlerts_Changed(object sender, RoutedEventArgs e)",
            "private void ResourceAlerts_Changed(object sender, RoutedEventArgs e)",
            "private void Sentinel_Changed(object sender, RoutedEventArgs e)",
        })
            Assert.Contains("RefreshSettingsPills();", Corpo(fonte, assinatura));
        string principal = File.ReadAllText(Path.Combine(Raiz, "MainWindow.xaml.cs"));
        Assert.Contains("RefreshSettingsPills();",
            Corpo(principal, "private void LowMode_Changed(object sender, RoutedEventArgs e)"));
        Assert.Contains("RefreshSettingsPills();",
            Corpo(principal, "private void ChooseLowMode(bool simple)"));
    }

    [Fact]
    public void SemIntervaloDeLeitura_SemControleInventado()
    {
        string xaml = File.ReadAllText(Path.Combine(Raiz, "MainWindow.xaml"));
        Assert.DoesNotContain("Intervalo de leitura", xaml);
        Assert.DoesNotContain("Intervalo de leitura", Historico());
    }
}
