using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// P0 Energia (relato de Gabriel, 2026-12-21 13:23-13:24): a aba Energia
/// ficou parada em "Lendo bateria e energia…" e a máquina dele congelou.
/// Evidência no código da main 6994dd6: RefreshEnergyAsync aguardava
/// BatteryInfo.Read sem prazo total, e o Read fazia 7 consultas WMI em
/// sequência (cada uma com o teto de 10 s do WmiQuery) mais até 2 chamadas
/// de powercfg de 5 s — pior caso ~80 s de página travada no carregamento.
/// Estas guardas são estruturais (texto-fonte), compilam contra a main e
/// falham por asserção sem a correção: (1) prazo total na página, com o
/// texto de prazo vindo da apresentação pura; (2) consultas independentes
/// da leitura em paralelo, para o pior caso ser o teto de UMA consulta,
/// não a soma de todas.
/// </summary>
public sealed class EnergiaPrazoGuardTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

    private static string Fonte(string rel) =>
        File.ReadAllText(Path.Combine(Raiz, rel)).Replace("\r\n", "\n");

    private static string CorpoMetodo(string fonte, string assinatura, string proximaAssinatura)
    {
        int inicio = fonte.IndexOf(assinatura, StringComparison.Ordinal);
        Assert.True(inicio >= 0, "assinatura não encontrada: " + assinatura);
        if (proximaAssinatura.Length == 0) return fonte[inicio..];
        int fim = fonte.IndexOf(proximaAssinatura, inicio, StringComparison.Ordinal);
        Assert.True(fim > inicio, "fim do método não encontrado: " + assinatura);
        return fonte[inicio..fim];
    }

    [Fact]
    public void PaginaEnergia_TemPrazoTotalNaLeitura()
    {
        string corpo = CorpoMetodo(Fonte("MainWindow.Net.cs"),
            "private async Task RefreshEnergyAsync",
            "private void BtnEnergyRefresh_Click");
        // A leitura corre contra um prazo nomeado da apresentação pura,
        // não contra um número solto no code-behind.
        Assert.Contains("Task.WhenAny", corpo);
        Assert.Contains("EnergyNetPresentation.ReadTimeout", corpo);
        Assert.Contains("Task.Delay(EnergyNetPresentation.ReadTimeout)", corpo);
    }

    [Fact]
    public void PaginaEnergia_PrazoEsgotadoViraEstadoHonesto()
    {
        string corpo = CorpoMetodo(Fonte("MainWindow.Net.cs"),
            "private async Task RefreshEnergyAsync",
            "private void BtnEnergyRefresh_Click");
        // Prazo esgotado não é sucesso nem silêncio: status próprio da
        // apresentação, aviso no log e a trava de ocupado só libera
        // quando a leitura de fundo realmente termina (nada de empilhar
        // consultas WMI sobre um provedor já travado).
        Assert.Contains("EnergyNetPresentation.EnergyTimeoutStatus()", corpo);
        Assert.Contains("AppLog.Warn(\"energia\"", corpo);
        Assert.Contains("ContinueWith", corpo);
    }

    [Fact]
    public void Apresentacao_DefinePrazoETextoDePrazo()
    {
        string pres = Fonte("EnergyNetPresentation.cs");
        Assert.Contains("ReadTimeout", pres);
        Assert.Contains("EnergyTimeoutStatus", pres);
    }

    [Fact]
    public void Leitura_ConsultasIndependentesEmParalelo()
    {
        string corpo = CorpoMetodo(Fonte("BatteryInfo.cs"),
            "public static List<DiskHealthCard> Read(\n        IEnumerable<SensorRow>? sensors, out bool batteryReadFailed)",
            "");
        // As 6 consultas WMI independentes (5 de bateria + plano) partem
        // juntas; o corpo do Read espera o conjunto, não uma por uma.
        Assert.Contains("Task.WhenAll", corpo);
        Assert.Contains("Task.Run(() => Query(", corpo);
    }
}
