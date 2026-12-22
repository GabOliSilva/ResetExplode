using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// MF-TICK-REENTRANTE (C1 da revisão do Codex, conferida pelo Muse
/// em 2026-12-22): o handler do timer de 1 s é async; enquanto um
/// RefreshAsync lento não conclui, o timer dispara de novo, o
/// RefreshAsync devolve false (coleta em voo no SensorBatchGate) e
/// o tick seguia atualizando painéis e coletando amostras sobre o
/// lote vencido — e a continuação do tick original repetia o bloco
/// depois, com amostra em duplicidade sobre o mesmo lote. Estas
/// guardas fixam: painéis, alertas e amostras só dentro do ramo de
/// lote novo aplicado neste tick; supervisão do stress, watchdog e
/// painel do stress fora do ramo, rodando em todo tick.
/// Sem costura comportamental viável: o handler vive na janela WPF.
/// </summary>
public sealed class TickReentrancyGuardTests
{
    private static string Tick()
    {
        string fonte = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "MainWindow.xaml.cs"));
        int inicio = fonte.IndexOf("_timer.Tick +=", StringComparison.Ordinal);
        Assert.True(inicio >= 0, "handler do timer precisa existir");
        int fim = fonte.IndexOf("_timer.Start();", inicio, StringComparison.Ordinal);
        Assert.True(fim > inicio, "fim do handler do timer");
        return fonte[inicio..fim];
    }

    [Fact]
    public void Tick_CapturaOResultadoDoRefresh()
    {
        string tick = Tick();
        Assert.Contains("loteNovo = await _monitor.RefreshAsync()", tick);
    }

    [Fact]
    public void Tick_AmostrasSoDentroDoRamoDeLoteNovo()
    {
        string tick = Tick();
        int ramo = tick.IndexOf("if (loteNovo)", StringComparison.Ordinal);
        Assert.True(ramo >= 0, "o ramo de lote novo precisa existir");
        int sessao = tick.IndexOf("CollectSessionSample();", StringComparison.Ordinal);
        int dash = tick.IndexOf("CollectDashSample();", StringComparison.Ordinal);
        Assert.True(sessao > ramo && dash > ramo,
            "as amostras só podem ser coletadas com lote novo aplicado");
    }

    [Fact]
    public void Tick_SupervisaoDoStressForaDoRamoDeLoteNovo()
    {
        string tick = Tick();
        int ramo = tick.IndexOf("if (loteNovo)", StringComparison.Ordinal);
        int supervisao = tick.IndexOf("SuperviseStressGuarded(sensorsPaused: false)",
            StringComparison.Ordinal);
        int watchdog = tick.IndexOf("_stressWatchdog.Heartbeat();",
            tick.IndexOf("SuperviseStressGuarded(sensorsPaused: false)",
                StringComparison.Ordinal), StringComparison.Ordinal);
        Assert.True(supervisao >= 0 && supervisao < ramo,
            "a supervisão do stress roda em todo tick, antes do ramo de lote novo");
        Assert.True(watchdog > supervisao && watchdog < ramo,
            "o watchdog acompanha a supervisão, fora do ramo de lote novo");
    }
}
