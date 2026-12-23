using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// MF-LOG-FORA-DA-TRAVA (resíduo R-08; item 6 da reanálise fina de
/// 2026-12-23): o AppLog.Write segurava a trava global (Gate) durante
/// TUDO — checagens de link, FormatLine (regex de redação com timeout
/// sobre a mensagem e a exceção) e o AppendAllText. Um registro lento
/// (disco/antivírus) segurava todos os outros registros e, em cadeia,
/// quem chamava. A formatação é pura e agora roda FORA da trava; a
/// trava cobre só rotação + acréscimo da linha inteira.
/// </summary>
public sealed class AppLogLockGuardTests
{
    private static string CorpoWrite()
    {
        string fonte = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "AppLog.cs"));
        int i = fonte.IndexOf("private static void Write(", StringComparison.Ordinal);
        Assert.True(i >= 0, "Write não encontrado");
        int abre = fonte.IndexOf('{', i);
        int prof = 0;
        for (int j = abre; j < fonte.Length; j++)
        {
            if (fonte[j] == '{') prof++;
            else if (fonte[j] == '}' && --prof == 0) return fonte[abre..(j + 1)];
        }
        throw new InvalidOperationException("Write sem fechamento");
    }

    [Fact]
    public void FormatLineRodaForaDaTrava()
    {
        string corpo = CorpoWrite();
        int format = corpo.IndexOf("FormatLine(", StringComparison.Ordinal);
        int trava = corpo.IndexOf("lock (Gate)", StringComparison.Ordinal);
        Assert.True(format >= 0 && trava >= 0);
        Assert.True(format < trava,
            "FormatLine voltou para dentro da trava global do log");
    }

    [Fact]
    public void AcrescimoERotacaoSeguemDentroDaTrava()
    {
        string corpo = CorpoWrite();
        int trava = corpo.IndexOf("lock (Gate)", StringComparison.Ordinal);
        int append = corpo.IndexOf("File.AppendAllText", StringComparison.Ordinal);
        int rotacao = corpo.IndexOf("File.Move(FilePath, old)", StringComparison.Ordinal);
        Assert.True(trava >= 0 && append > trava,
            "o acréscimo da linha saiu da trava: registros podem intercalar");
        Assert.True(rotacao > trava,
            "a rotação saiu da trava: dois registros podem rotacionar juntos");
    }

    [Fact]
    public void MarcacaoDeUmaVezNaoFazIo()
    {
        // WarnOnce/InfoOnce usam a trava só para o HashSet (memória);
        // a escrita em si passa pelo Write, fora daquele trecho.
        string fonte = File.ReadAllText(Path.Combine(
            GuardasContencaoTests.RaizPublica(), "AppLog.cs"));
        int i = fonte.IndexOf("public static void WarnOnce(", StringComparison.Ordinal);
        int abre = fonte.IndexOf('{', i);
        int prof = 0;
        string corpo = "";
        for (int j = abre; j < fonte.Length; j++)
        {
            if (fonte[j] == '{') prof++;
            else if (fonte[j] == '}' && --prof == 0) { corpo = fonte[abre..(j + 1)]; break; }
        }
        Assert.DoesNotContain("AppendAllText", corpo);
        Assert.DoesNotContain("FormatLine", corpo);
    }
}
