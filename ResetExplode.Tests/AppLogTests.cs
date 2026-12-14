using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Log local: formatação pura de uma entrada (instante, nível, área, mensagem
/// e exceção), sempre em uma única linha. Não grava arquivo algum.
/// </summary>
public sealed class AppLogTests
{
    private static readonly DateTimeOffset When =
        new(2026, 12, 13, 5, 30, 15, 250, TimeSpan.FromHours(-3));

    [Fact]
    public void FormatLine_FormatoCompleto()
    {
        var line = AppLog.FormatLine(When, "INFO", "inicio", "aplicativo aberto", null);
        Assert.Equal("2026-12-13T05:30:15.250-03:00 [INFO] [inicio] aplicativo aberto", line);
    }

    [Fact]
    public void FormatLine_ComExcecaoAcrescentaTipoEMensagem()
    {
        var line = AppLog.FormatLine(When, "ERROR", "disco", "falha ao ler",
            new InvalidOperationException("setor ilegível"));
        Assert.EndsWith("[ERROR] [disco] falha ao ler | InvalidOperationException: setor ilegível", line);
    }

    [Fact]
    public void FormatLine_QuebrasDeLinhaViramEspaco()
    {
        var line = AppLog.FormatLine(When, "WARN", "a\r\nb", "linha1\nlinha2\r\nlinha3",
            new InvalidOperationException("erro\ncom quebra"));
        Assert.DoesNotContain('\n', line);
        Assert.DoesNotContain('\r', line);
        Assert.Contains("[a  b]", line);
        Assert.Contains("linha1 linha2  linha3", line);
    }

    [Fact]
    public void FormatLine_AreaEMensagemNulasNaoQuebram()
    {
        var line = AppLog.FormatLine(When, "INFO", null, null, null);
        Assert.Equal("2026-12-13T05:30:15.250-03:00 [INFO] [] ", line);
    }

    [Fact]
    public void WarnOnce_SoPrimeiraVezPorChave()
    {
        var warned = new HashSet<string>();
        Assert.True(AppLog.TryMarkWarned(warned, "config\nFalha ao salvar o perfil do jogo."));
        Assert.False(AppLog.TryMarkWarned(warned, "config\nFalha ao salvar o perfil do jogo."));
        Assert.True(AppLog.TryMarkWarned(warned, "config\nOutra falha."));
        warned.Remove("config\nFalha ao salvar o perfil do jogo.");
        Assert.True(AppLog.TryMarkWarned(warned, "config\nFalha ao salvar o perfil do jogo."));
    }

    [Fact]
    public void Caminhos_FicamDentroDaPastaDoApp()
    {
        Assert.EndsWith("logs", AppLog.Folder);
        Assert.EndsWith("reset-explode.log", AppLog.FilePath);
        Assert.StartsWith(AppLog.Folder, AppLog.FilePath);
    }

    [Fact]
    public void FormatLine_CaminhoLocalDaExcecaoERedigido()
    {
        var line = AppLog.FormatLine(When, "WARN", "config", "falha ao salvar",
            new System.IO.IOException(
                @"Não foi possível gravar em C:\Users\gabriel\AppData\x.json (negado)."));
        Assert.DoesNotContain("gabriel", line, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(@"C:\Users", line);
        Assert.Contains("[caminho]", line);
        Assert.Contains("falha ao salvar", line);
        Assert.Contains("IOException", line);
    }
}
