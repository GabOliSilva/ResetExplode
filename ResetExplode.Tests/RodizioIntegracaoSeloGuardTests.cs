using System.Globalization;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Rodízio de 2026-12-23, defeito 4: na captura do Gabriel (20:53:04 e
/// 20:53:07), a página Integração mostrava os selos do OpenRGB e do
/// Razer em "Conectando…" enquanto o diagnóstico da mesma tela já
/// trazia as falhas gravadas ("20:53:05 OpenRGB · o OpenRGB não
/// respondeu na porta 6742." / "20:53:06 Razer Chroma · O Razer
/// Synapse demorou para responder…"). Duas lacunas reais no código:
/// (a) o painel de diagnóstico nunca é limpo quando uma tentativa nova
/// começa — DiagLog só tinha Add/Count, sem Clear — então a falha da
/// tentativa anterior convive com o "Conectando…" da corrente, como se
/// já tivesse concluído; (b) o selo não tem prazo próprio na camada da
/// janela: a invariante "toda tentativa conclui o selo" dependia só
/// dos prazos internos de cada backend. Correção: ConnectAllAsync
/// limpa o diagnóstico no início da tentativa e cada Connect arma um
/// vigia (prazo puro em IntegPresentation) que conclui o selo com o
/// motivo curto se a tentativa corrente seguir em "Conectando…" além
/// do prazo — que cobre o pior caso legítimo (OpenRGB: 2 s de connect
/// + 15 s de deadline de conversa).
/// </summary>
public sealed class RodizioIntegracaoSeloGuardTests
{
    private static string Raiz => GuardasContencaoTests.RaizPublica();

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

    // ---------- Fatos puros do vigia ----------

    [Fact]
    public void Vigia_TextoConcluiComoErroComMotivoCurto()
    {
        foreach (string backend in new[] { "iCUE", "OpenRGB", "Razer Chroma" })
        {
            string texto = IntegPresentation.ConnectWatchdogText(backend);
            Assert.StartsWith(backend + ": ", texto);
            Assert.Contains("não respondeu", texto);
            Assert.Equal(IntegStatusKind.Error,
                IntegPresentation.StatusKindFor(texto));
        }
    }

    [Fact]
    public void Vigia_ReconheceSoOsTextosDeConectando()
    {
        Assert.True(IntegPresentation.IsConnectingText("Conectando ao iCUE…"));
        Assert.True(IntegPresentation.IsConnectingText("Conectando ao OpenRGB…"));
        Assert.True(IntegPresentation.IsConnectingText("Conectando ao Razer Synapse…"));

        Assert.False(IntegPresentation.IsConnectingText(null));
        Assert.False(IntegPresentation.IsConnectingText(""));
        Assert.False(IntegPresentation.IsConnectingText("Aguardando…"));
        Assert.False(IntegPresentation.IsConnectingText(
            IntegPresentation.CorsairDllMissingText));
        Assert.False(IntegPresentation.IsConnectingText(
            IntegPresentation.CorsairConnectedText(1, 10)));
        Assert.False(IntegPresentation.IsConnectingText(
            IntegPresentation.OpenRgbStatusText(
                "o OpenRGB não respondeu na porta 6742.", false)));
        Assert.False(IntegPresentation.IsConnectingText(
            "Razer Chroma: O Razer Synapse demorou para responder."));
        Assert.False(IntegPresentation.IsConnectingText(
            IntegPresentation.ConnectWatchdogText("OpenRGB")));
    }

    [Fact]
    public void Vigia_DecisaoSoConcluiTentativaCorrenteAindaConectando()
    {
        // Tentativa corrente + selo ainda conectando: conclui.
        Assert.True(IntegPresentation.WatchdogShouldConclude(
            "Conectando ao OpenRGB…", tentativa: 2, ultimaTentativa: 2));
        // Vigia de tentativa antiga não toca no selo da tentativa nova.
        Assert.False(IntegPresentation.WatchdogShouldConclude(
            "Conectando ao OpenRGB…", tentativa: 1, ultimaTentativa: 2));
        // Selo já concluído pela tentativa real: vigia não sobrescreve.
        Assert.False(IntegPresentation.WatchdogShouldConclude(
            "OpenRGB: conectado (protocolo 3)", tentativa: 2, ultimaTentativa: 2));
        Assert.False(IntegPresentation.WatchdogShouldConclude(
            null, tentativa: 2, ultimaTentativa: 2));
    }

    [Fact]
    public void Vigia_PrazoCobreOPiorCasoLegitimoDoOpenRgb()
    {
        // Pior caso legítimo: connect de 2 s + deadline de conversa de
        // 15 s (ConnectDeadlineSeconds). O vigia dispara DEPOIS disso,
        // nunca no meio de uma tentativa saudável — e tem teto são.
        Assert.True(IntegPresentation.ConnectWatchdogSeconds
            >= OpenRgbBackend.ConnectDeadlineSeconds + 2);
        Assert.True(IntegPresentation.ConnectWatchdogSeconds <= 60);
    }

    [Fact]
    public void DiagLog_ClearEsvaziaERecomeca()
    {
        var log = new DiagLog();
        var cultura = CultureInfo.InvariantCulture;
        log.Add(new DateTime(2026, 12, 23, 20, 53, 5), "OpenRGB · falhou", cultura);
        log.Add(new DateTime(2026, 12, 23, 20, 53, 6), "Razer · falhou", cultura);
        Assert.Equal(2, log.Count);
        log.Clear();
        Assert.Equal(0, log.Count);
        string texto = log.Add(
            new DateTime(2026, 12, 23, 20, 54, 0), "OpenRGB · conectado", cultura);
        Assert.Equal(1, log.Count);
        Assert.Contains("conectado", texto);
    }

    // ---------- Guardas de fiação ----------

    [Fact]
    public void ConnectAll_LimpaDiagnosticoNoInicioDaTentativa()
    {
        string corpo = Corpo(Fonte("MainWindow.Integ.cs"),
            "private async Task ConnectAllAsync");
        Assert.Contains("_diag.Clear()", corpo);
        Assert.Contains("LightDiag.Text", corpo);
    }

    [Fact]
    public void CadaConnect_ArmaOVigiaAoEntrarEmConectando()
    {
        string fonte = Fonte("MainWindow.Integ.cs");
        Assert.Contains("WatchConnectAsync(\"iCUE\"", fonte);
        Assert.Contains("WatchConnectAsync(\"OpenRGB\"", fonte);
        Assert.Contains("WatchConnectAsync(\"Razer Chroma\"", fonte);
        string corpo = Corpo(fonte, "private async Task WatchConnectAsync");
        Assert.Contains("IntegPresentation.ConnectWatchdogSeconds", corpo);
        Assert.Contains("IntegPresentation.WatchdogShouldConclude", corpo);
        Assert.Contains("IntegPresentation.ConnectWatchdogText", corpo);
    }

    [Fact]
    public void DiagLog_ClearExisteNaApresentacao()
    {
        Assert.Contains("internal void Clear()",
            Fonte("IntegPresentation.cs"));
    }
}
