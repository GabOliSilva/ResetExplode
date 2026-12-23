using System.Text.RegularExpressions;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// MF-FECHAMENTO-GPU-BENCH-CATCH (reanalise fina de 2026-12-23, NOVA-6):
/// a guarda da R-05 (ContinuacaoGuardTests) prova a PRESENCA de _closed
/// no corpo do metodo, nao cada caminho — e BtnGpuBench_Click era a
/// prova viva: estava em Guardados por causa do _closed do finally,
/// enquanto o catch escrevia GbStatus/AnnounceTerminal sem reverificar
/// e as escritas depois do await (resultado nulo e sucesso) idem.
/// Fechar a janela durante o bench e cair no catch virava escrita em
/// controle descartado dentro de async void — a familia do defeito que
/// derruba o programa. Esta guarda e POR CAMINHO: exige a reverificacao
/// dentro do catch e depois do bloco try, antes das escritas finais.
/// </summary>
public sealed class GpuBenchCloseGuardTests
{
    private static string Corpo()
    {
        string fonte = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "MainWindow.xaml.cs"));
        var rx = new Regex(
            @"async\s+(?:void|Task(?:<[^>]+>)?)\s+"
            + Regex.Escape("BtnGpuBench_Click") + @"\s*\(");
        Match m = rx.Match(fonte);
        Assert.True(m.Success, "BtnGpuBench_Click nao encontrado");
        int abre = fonte.IndexOf('{', m.Index);
        int prof = 0;
        for (int j = abre; j < fonte.Length; j++)
        {
            if (fonte[j] == '{') prof++;
            else if (fonte[j] == '}' && --prof == 0)
                return fonte[abre..(j + 1)];
        }
        throw new InvalidOperationException("BtnGpuBench_Click");
    }

    private static string BlocoApos(string texto, string marcador)
    {
        int i = texto.IndexOf(marcador, StringComparison.Ordinal);
        Assert.True(i >= 0, marcador);
        int abre = texto.IndexOf('{', i);
        int prof = 0;
        for (int j = abre; j < texto.Length; j++)
        {
            if (texto[j] == '{') prof++;
            else if (texto[j] == '}' && --prof == 0)
                return texto[abre..(j + 1)];
        }
        throw new InvalidOperationException(marcador);
    }

    [Fact]
    public void Catch_ReverificaFechamentoAntesDeEscrever()
    {
        string corpo = Corpo();
        string blocoCatch = BlocoApos(corpo, "catch (Exception ex)");
        int reverifica = blocoCatch.IndexOf("_closed", StringComparison.Ordinal);
        int escreve = blocoCatch.IndexOf("GbStatus.Text", StringComparison.Ordinal);
        Assert.True(reverifica >= 0, "catch sem reverificacao de _closed");
        Assert.True(escreve < 0 || reverifica < escreve,
            "catch escreve na tela antes de reverificar _closed");
    }

    [Fact]
    public void DepoisDoAwait_ReverificaAntesDasEscritasFinais()
    {
        string corpo = Corpo();
        int fimFinally = corpo.IndexOf("finally", StringComparison.Ordinal);
        Assert.True(fimFinally >= 0);
        string blocoFinally = BlocoApos(corpo, "finally");
        int depois = corpo.IndexOf(blocoFinally, fimFinally, StringComparison.Ordinal)
                     + blocoFinally.Length;
        string resto = corpo[depois..];
        int reverifica = resto.IndexOf("if (_closed) return;", StringComparison.Ordinal);
        int escreve = resto.IndexOf("GbStatus.Text", StringComparison.Ordinal);
        Assert.True(reverifica >= 0,
            "sem reverificacao depois do try/catch/finally");
        Assert.True(escreve < 0 || reverifica < escreve,
            "escrita final antes da reverificacao");
    }
}
