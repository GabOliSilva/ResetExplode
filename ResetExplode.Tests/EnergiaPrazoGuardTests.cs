using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// P0 Energia (relato de Gabriel, 2026-12-21 13:23-13:24): a aba Energia
/// ficou parada em "Lendo bateria e energia…" e a máquina dele congelou.
/// Evidência no código da main 6994dd6: RefreshEnergyAsync aguardava
/// BatteryInfo.Read sem prazo total, e o Read fazia 6 consultas WMI em
/// sequência (cada uma com o teto de 10 s do WmiQuery) mais até 2 chamadas
/// de powercfg de 5 s — pior caso nominal ~70 s de página travada no
/// carregamento. Estas guardas são estruturais ancoradas (corpo do
/// método, comparação exata, contagem de ocorrências), compilam contra
/// a main e falham por asserção sem a correção: (1) prazo total na
/// página, comparado e com ramo próprio; (2) prazo esgotado libera a
/// trava na hora (a continuação não toca a UI nem a trava) e o cache só
/// é marcado no caminho de sucesso; (3) consultas independentes da
/// leitura em paralelo, as 6 nomeadas no WhenAll.
/// Emenda declarada (MF-SNAPSHOT-IMUTAVEL, 2026-12-22): as âncoras de
/// assinatura do BatteryInfo.Read acompanham o tipo novo do parâmetro
/// (SensorSnapshot, fotografia imutável, no lugar de SensorRow vivo);
/// o comportamento fixado por estas guardas não muda.
/// Emenda declarada (MF-BATERIA-ASYNC, 2026-12-23): as âncoras de
/// assinatura acompanham a leitura assíncrona e cancelável
/// (ReadAsync com CancellationToken; resgate PlanFromPowerCfgAsync
/// via RunAsync) e o WhenAll aguardado com WaitAsync(ct); os
/// comportamentos fixados — consultas em paralelo, orçamento do
/// resgate e prazo total da página — não mudam.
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

    private static int Ocorrencias(string texto, string trecho) =>
        texto.Split(trecho).Length - 1;

    [Fact]
    public void PaginaEnergia_TemPrazoTotalComparadoNaLeitura()
    {
        string corpo = CorpoMetodo(Fonte("MainWindow.Net.cs"),
            "private async Task RefreshEnergyAsync",
            "private void BtnEnergyRefresh_Click");
        // A leitura corre contra o prazo nomeado da apresentação pura,
        // e o resultado do WhenAny é COMPARADO com a leitura: ignorar a
        // comparação deixaria a página aguardando a leitura travada.
        Assert.Contains(
            "await Task.WhenAny(readTask, Task.Delay(EnergyNetPresentation.ReadTimeout)) != readTask",
            corpo);
    }

    [Fact]
    public void PaginaEnergia_PrazoEsgotadoLiberaNaHoraENaoMarcaCache()
    {
        string corpo = CorpoMetodo(Fonte("MainWindow.Net.cs"),
            "private async Task RefreshEnergyAsync",
            "private void BtnEnergyRefresh_Click");
        // Estado honesto do prazo, vindo da apresentação pura.
        Assert.Contains("EnergyNetPresentation.EnergyTimeoutStatus()", corpo);
        Assert.Contains("AppLog.Warn(\"energia\"", corpo);
        // A liberação NÃO pode morar na continuação: ela só registra a
        // falha tardia, sem tocar a UI, a trava ou o botão — quem libera
        // é o finally do próprio método, na hora do prazo.
        int cont = corpo.IndexOf("ContinueWith", StringComparison.Ordinal);
        Assert.True(cont >= 0, "continuação da leitura abandonada não encontrada");
        int fimContinuacao = corpo.IndexOf("return;", cont, StringComparison.Ordinal);
        Assert.True(fimContinuacao > cont, "o ramo de prazo deve retornar após registrar a continuação");
        string continuacao = corpo[cont..fimContinuacao];
        Assert.DoesNotContain("Dispatcher", continuacao);
        Assert.DoesNotContain("_energyBusy", continuacao);
        Assert.DoesNotContain("EnableRestoringFocus", continuacao);
        // O cache de 5 min só é marcado DEPOIS da comparação do prazo
        // (caminho de sucesso): prazo esgotado não vira leitura válida.
        int comparacao = corpo.IndexOf("!= readTask", StringComparison.Ordinal);
        int marcaCache = corpo.IndexOf("_energyReadAt = DateTimeOffset.Now;", StringComparison.Ordinal);
        Assert.True(comparacao >= 0 && marcaCache > comparacao,
            "o cache só pode ser marcado após a comparação do prazo");
    }

    [Fact]
    public void Apresentacao_DefinePrazoETextoDePrazo()
    {
        string pres = Fonte("EnergyNetPresentation.cs");
        Assert.Contains("TimeSpan.FromSeconds(35)", pres);
        Assert.Contains("EnergyTimeoutStatus", pres);
    }

    [Fact]
    public void Leitura_ConsultasIndependentesEmParalelo()
    {
        string corpo = CorpoMetodo(Fonte("BatteryInfo.cs"),
            "internal static async Task<(List<DiskHealthCard> Cards, bool BatteryReadFailed)> ReadAsync(",
            "");
        // As 6 consultas WMI independentes (5 de bateria + plano) partem
        // juntas — contagem exata, não uma ocorrência qualquer — e o
        // WhenAll nomeia as 6 tarefas, aguardado com o token da leitura.
        Assert.Equal(6, Ocorrencias(corpo, "Task.Run(() => query("));
        Assert.Contains(
            "Task.WhenAll(winT, statT, fullT, cycT, liveT, planT).WaitAsync(ct)", corpo);
    }

    [Fact]
    public void ResgateDoPlano_TemOrcamentoProprio()
    {
        string corpo = CorpoMetodo(Fonte("BatteryInfo.cs"),
            "private static async Task<string?> PlanFromPowerCfgAsync(CancellationToken ct)",
            "public static async Task<(List<DiskHealthCard> Cards, bool BatteryReadFailed)> ReadAsync(");
        // Prazo por chamada de 3 s (o teto real do ExternalProcess é
        // prazo + 15 s de kill/drenos) e a 2ª chamada condicionada ao
        // relógio do resgate: sem isso, o resgate sozinho estoura o
        // prazo total da página (veto 1001 D2 na PR #1274).
        Assert.Equal(2, Ocorrencias(corpo, "TimeSpan.FromSeconds(3)"));
        Assert.DoesNotContain("TimeSpan.FromSeconds(5)", corpo);
        Assert.Contains("relogio.Elapsed.TotalSeconds > 5", corpo);
    }
}
