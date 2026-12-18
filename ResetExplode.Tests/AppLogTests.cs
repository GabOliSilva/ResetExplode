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

    [Theory]
    [InlineData(@"falha em C:\Users\gabriel\arquivo.txt ao abrir")]
    [InlineData("falha em C:/Users/gabriel/arquivo.txt ao abrir")]
    [InlineData(@"falha em C:\Users\João Silva\arquivo.txt")]
    [InlineData(@"falha em %APPDATA%\ResetExplode\config.json")]
    [InlineData("falha em ~/documentos/arquivo.txt")]
    public void RedactLocalPaths_NaoDeixaNomeDoUsuario(string message)
    {
        string line = AppLog.FormatLine(When, "WARN", "disco", message, null);
        Assert.Contains("[caminho]", line);
        Assert.DoesNotContain("gabriel", line);
        Assert.DoesNotContain("Silva", line);
        Assert.DoesNotContain("APPDATA", line);
    }

    [Fact]
    public void RedactSensitive_MacCiscoERotuloComEspaco()
    {
        string mac = AppLog.FormatLine(When, "WARN", "rede", "placa aabb.ccdd.eeff caiu", null);
        Assert.DoesNotContain("aabb.ccdd.eeff", mac);
        string serial = AppLog.FormatLine(When, "WARN", "disco", "serial ABC123XYZ ilegível", null);
        Assert.DoesNotContain("ABC123XYZ", serial);
        Assert.Contains("[omitido]", serial);
    }

    [Fact]
    public void FormatLine_CarimboGregorianoEmQualquerCultura()
    {
        var previous = System.Globalization.CultureInfo.CurrentCulture;
        try
        {
            System.Globalization.CultureInfo.CurrentCulture =
                new System.Globalization.CultureInfo("ar-SA");
            string line = AppLog.FormatLine(When, "INFO", "inicio", "aberto", null);
            Assert.StartsWith("2026-12-13T05:30:15.250-03:00", line);
        }
        finally
        {
            System.Globalization.CultureInfo.CurrentCulture = previous;
        }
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

    [Fact]
    public void FormatLine_RedigeMacUuidIpEmail()
    {
        var line = AppLog.FormatLine(When, "WARN", "rede",
            "falha AA:BB:CC:DD:EE:FF 123e4567-e89b-12d3-a456-426614174000 " +
            "192.168.0.10 pessoa@exemplo.com", null);
        Assert.DoesNotContain("AA:BB", line);
        Assert.DoesNotContain("123e4567", line);
        Assert.DoesNotContain("192.168", line);
        Assert.DoesNotContain("pessoa@exemplo.com", line);
        Assert.Contains("[omitido]", line);
    }

    [Fact]
    public void FormatLine_TetoDeLinha()
    {
        var line = AppLog.FormatLine(When, "WARN", "x",
            new string('a', 100_000), null);
        Assert.True(line.Length <= AppLog.MaxLineChars + 1);
    }

    [Fact]
    public void FormatLine_ValorRotuladoSensivelEhOmitidoSemApagarOResto()
    {
        string line = AppLog.FormatLine(When, "WARN", "sistema",
            "falha WMI Serial: ABC123XYZ hostname=PC-SECRETO usuário: pessoa-secreta " +
            "IP público: 203.0.113.9 ao ler o disco", null);
        Assert.DoesNotContain("ABC123XYZ", line);
        Assert.DoesNotContain("PC-SECRETO", line);
        Assert.DoesNotContain("pessoa-secreta", line);
        Assert.DoesNotContain("203.0.113.9", line);
        Assert.Contains("Serial: [omitido]", line);
        Assert.Contains("ao ler o disco", line);
        // DNS público citado sem rótulo continua legível para diagnóstico.
        Assert.Contains("8.8.8.8",
            AppLog.FormatLine(When, "INFO", "rede", "ping 8.8.8.8 ok", null));
    }

    [Fact]
    public void FirstFrame_SoMetodoSemCaminho()
    {
        Exception ex;
        try { throw new OverflowException("estourou"); }
        catch (OverflowException caught) { ex = caught; }
        string frame = AppLog.FirstFrame(ex);
        Assert.Contains("FirstFrame_SoMetodoSemCaminho", frame);
        Assert.DoesNotContain(":\\", frame);
        Assert.Equal("", AppLog.FirstFrame(null));
        Assert.Equal("", AppLog.FirstFrame(new InvalidOperationException("sem pilha")));
    }

    [Fact]
    public void FormatLine_Ipv6EMacSemSeparador_SaoRedigidos()
    {
        string line = AppLog.FormatLine(When, "WARN", "rede",
            "endpoint fe80::1a2b:3c4d placa A1B2C3D4E5F6 dns 8.8.8.8", null);
        Assert.DoesNotContain("fe80", line);
        Assert.DoesNotContain("A1B2C3D4E5F6", line);
        Assert.Contains("8.8.8.8", line);
    }
}

