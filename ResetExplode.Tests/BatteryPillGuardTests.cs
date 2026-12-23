using System.Xml.Linq;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Frente S15 #31 / D-S15-1 (pílula de Bateria dos Ajustes), destravada
/// pelo sinal rigoroso cacheado: a pílula só existe para o desktop
/// PROVADO (0 baterias e sem falha nas duas fontes WMI, via
/// BatteryInfo.Read) e nasce recolhida. Guardas estruturais/de
/// fiação: compilam contra a main e falham por asserção sem a frente;
/// o comportamento do sinal é coberto em BatteryPresenceTests.
/// Emenda declarada (MF-BATERIA-ASYNC, 2026-12-23): a âncora do
/// carregador acompanha a leitura assíncrona — o carregador aguarda
/// BatteryInfo.ReadAsync() direto, sem o Task.Run em volta do Read
/// síncrono que a frente aposentou; o comportamento fixado (leitura
/// fora da UI alimentando o sinal) não muda.
/// </summary>
public sealed class BatteryPillGuardTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2006/xaml";

    private static XDocument Janela() =>
        XDocument.Load(Path.Combine(Raiz, "MainWindow.xaml"));

    private static XElement Pagina() =>
        Janela().Descendants(Xaml + "ScrollViewer")
            .Single(e => e.Attribute(X + "Name")?.Value == "PageSettings");

    private static XElement PorNome(XContainer raiz, string nome) =>
        raiz.Descendants()
            .Single(e => e.Attribute(X + "Name")?.Value == nome);

    private static string Fonte(string rel) =>
        File.ReadAllText(Path.Combine(Raiz, rel)).Replace("\r\n", "\n");

    [Fact]
    public void Pilula_NaLinhaDaBateria_NasceRecolhidaComTextoFechado()
    {
        var pilula = PorNome(Pagina(), "PillBattery");
        Assert.Equal("{StaticResource StatePillNeutral}", (string?)pilula.Attribute("Style"));
        Assert.Equal("Collapsed", (string?)pilula.Attribute("Visibility"));
        var ponto = PorNome(pilula, "PillBatteryDot");
        Assert.Equal("{StaticResource StatePillDotNeutral}", (string?)ponto.Attribute("Style"));
        var texto = PorNome(pilula, "PillBatteryText");
        Assert.Equal("{StaticResource StatePillText}", (string?)texto.Attribute("Style"));
        Assert.Equal("Sem bateria", (string?)texto.Attribute("Text"));
        // Na linha certa: a grade ancestral da pílula é a do ChkBatteryAlerts.
        var grade = pilula.Ancestors(Xaml + "Grid")
            .First(g => g.Descendants(Xaml + "CheckBox")
                .Any(c => c.Attribute(X + "Name")?.Value == "ChkBatteryAlerts"));
        Assert.NotNull(grade);
    }

    [Fact]
    public void Sinal_LeituraCompletaAlimentaOCacheCompartilhado()
    {
        string fonte = Fonte("BatteryInfo.cs");
        Assert.Contains("NotePresence(count, batteryReadFailed)", fonte, StringComparison.Ordinal);
        Assert.Contains("internal static BatteryPresence Presence", fonte, StringComparison.Ordinal);
        Assert.Contains("SettingsBatteryPillText", fonte, StringComparison.Ordinal);
    }

    [Fact]
    public void Ajustes_LeOSinalSemCustoEDisparaLeituraForaDaUi()
    {
        string fonte = Fonte("MainWindow.History.cs");
        int inicio = fonte.IndexOf("private void RefreshSettingsPills()", StringComparison.Ordinal);
        int fim = fonte.IndexOf("private async Task LoadBatteryPresenceAsync()", StringComparison.Ordinal);
        Assert.True(inicio >= 0 && fim > inicio, "RefreshSettingsPills e o carregador localizados");
        string corpo = fonte[inicio..fim];
        Assert.Contains("BatteryInfo.SettingsBatteryPillText(BatteryInfo.Presence)", corpo, StringComparison.Ordinal);
        Assert.Contains("PillBattery.Visibility", corpo, StringComparison.Ordinal);
        Assert.Contains("LoadBatteryPresenceAsync()", corpo, StringComparison.Ordinal);
        string carregador = fonte[fim..];
        int fimCarregador = carregador.IndexOf("private void TryAutoArmSentinel()", StringComparison.Ordinal);
        Assert.True(fimCarregador > 0, "fim do carregador localizado");
        Assert.Contains("await BatteryInfo.ReadAsync()", carregador[..fimCarregador], StringComparison.Ordinal);
        Assert.Contains("RefreshSettingsPills()", carregador[..fimCarregador], StringComparison.Ordinal);
    }
}
