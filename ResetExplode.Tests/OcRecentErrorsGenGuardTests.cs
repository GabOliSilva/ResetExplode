using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// MF-OC-GERACAO (D4 da PR #1280) — guardas de fiação: o
/// UpdateRecentErrorsAsync carimba a geração no início e, depois do
/// await da leitura fora da UI, só escreve na tela se ainda for a
/// chamada mais nova (e a janela estiver aberta). Sem costura
/// comportamental viável sem extrair lógica da janela WPF — mesmo
/// precedente da MF-PERFIL-PENDENTE.
/// </summary>
public sealed class OcRecentErrorsGenGuardTests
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
    public void CampoDeGeracao_ExisteNaJanela()
    {
        Assert.Contains("private int _recentErrorsGen;", Ler("MainWindow.Oc.cs"));
    }

    [Fact]
    public void Metodo_CarimbaGeracaoAntesDaLeitura()
    {
        string corpo = Corpo(Ler("MainWindow.Oc.cs"),
            "private async Task UpdateRecentErrorsAsync()");
        int carimbo = corpo.IndexOf("int gen = ++_recentErrorsGen;", StringComparison.Ordinal);
        int leitura = corpo.IndexOf("OcCheck.ErrorsSince", StringComparison.Ordinal);
        Assert.True(carimbo >= 0, "carimbo da geração");
        Assert.True(leitura > carimbo, "a leitura vem depois do carimbo");
    }

    [Fact]
    public void Metodo_SoEscreveSeForAMaisNova()
    {
        string corpo = Corpo(Ler("MainWindow.Oc.cs"),
            "private async Task UpdateRecentErrorsAsync()");
        Assert.Contains("if (_closed || gen != _recentErrorsGen) return;", corpo);
        int guarda = corpo.IndexOf("gen != _recentErrorsGen", StringComparison.Ordinal);
        int escrita = corpo.IndexOf("OcRecentErrors.Text", StringComparison.Ordinal);
        Assert.True(escrita > guarda, "a escrita vem depois da guarda de geração");
    }
}
