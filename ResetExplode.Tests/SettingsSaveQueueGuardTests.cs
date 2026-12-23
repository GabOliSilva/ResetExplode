using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// MF-SETTINGS-SAVE-FILA (item 6 restante da reanálise fina de
/// 2026-12-23): AppSettings.Save() síncrono com Flush(flushToDisk:
/// true) era chamado de 38 pontos do code-behind — cada interruptor
/// de preferência prendia a thread da janela ao disco/antivírus.
/// Estas guardas fixam a fiação que os testes comportamentais de
/// SettingsSaveQueueTests não enxergam: a fila existe com laço único
/// e coalescência, os pontos de preferência frequente enfileiram, o
/// Save() síncrono continua para quem exige gravação imediata e o
/// fechamento drena a fila com teto e tentativa final — a prova de
/// "salvou tudo ao fechar".
/// </summary>
public sealed class SettingsSaveQueueGuardTests
{
    private static string Ler(string arquivo) =>
        File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), arquivo));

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
    public void Fila_LacoUnicoLimpaPendenciaAntesDeGravarERearmaNaFalha()
    {
        string fonte = Ler("AppSettings.cs");
        Assert.Contains("public void SaveQueued()", fonte);
        Assert.Contains("Task.Run(DrainQueuedSaves)", fonte);
        string corpo = Corpo(fonte, "private void DrainQueuedSaves()");
        int limpa = corpo.IndexOf("_saveDirty = false;", StringComparison.Ordinal);
        int grava = corpo.IndexOf("Save();", StringComparison.Ordinal);
        Assert.True(limpa >= 0 && grava > limpa,
            "a pendência precisa ser limpa ANTES de gravar: marcação durante a gravação rearma e ganha uma passada seguinte (coalescência)");
        Assert.Contains("_saveDirty = true;", corpo);
        Assert.Contains("AppLog.Warn(\"config\"", corpo);
    }

    [Fact]
    public void Fila_ExpõeDrenagemEPendenciaParaOFechamento()
    {
        string fonte = Ler("AppSettings.cs");
        Assert.Contains("internal Task FlushQueuedSavesAsync()", fonte);
        Assert.Contains("internal bool HasPendingSave", fonte);
    }

    [Fact]
    public void SaveSincrono_SegueExistindoParaGravacaoImediata()
    {
        string fonte = Ler("AppSettings.cs");
        Assert.Contains("public void Save()", fonte);
        Assert.Contains("stream.Flush(flushToDisk: true);", fonte);
    }

    [Fact]
    public void PreferenciasFrequentes_EnfileiramEmVezDeGravarNaThreadDaJanela()
    {
        string history = Ler("MainWindow.History.cs");
        foreach (string metodo in new[]
        {
            "ThermalAlerts_Changed(object sender",
            "BatteryAlerts_Changed(object sender",
            "ResourceAlerts_Changed(object sender",
            "Sentinel_Changed(object sender",
        })
        {
            string corpo = Corpo(history, metodo);
            Assert.Contains("_settings.SaveQueued();", corpo);
            Assert.DoesNotContain("_settings.Save();", corpo);
        }
        string net = Ler("MainWindow.Net.cs");
        string tema = Corpo(net, "Theme_Click(object sender");
        Assert.Contains("_settings.SaveQueued();", tema);
        Assert.DoesNotContain("_settings.Save();", tema);
        string overlay = Ler("MainWindow.Overlay.cs");
        string itens = Corpo(overlay, "SaveOverlayItems()");
        Assert.Contains("_settings.SaveQueued();", itens);
        Assert.DoesNotContain("_settings.Save();", itens);
    }

    [Fact]
    public void Closing_DrenaAFilaDasConfiguracoesComTetoETentativaFinal()
    {
        string history = Ler("MainWindow.History.cs");
        string corpo = Corpo(history, "OnJournalClosing(object sender");
        Assert.Contains("_settings.FlushQueuedSavesAsync()", corpo);
        Assert.Contains("filaSettings.IsCompleted && !_settings.HasPendingSave", corpo);
        Assert.Contains("Task.WhenAny(filaSettings", corpo);
        int pendencia = corpo.IndexOf("if (_settings.HasPendingSave)", StringComparison.Ordinal);
        int tentativa = corpo.IndexOf("_settings.Save();", pendencia < 0 ? 0 : pendencia, StringComparison.Ordinal);
        Assert.True(pendencia >= 0 && tentativa > pendencia,
            "restando pendência após a drenagem, o fechamento precisa de UMA tentativa final síncrona de Save()");
        Assert.Contains("Não foi possível gravar as configurações ao fechar", corpo);
    }
}
