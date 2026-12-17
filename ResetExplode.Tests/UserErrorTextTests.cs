using System.IO;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>Erro na tela nunca carrega caminho do PC nem texto gigante.</summary>
public sealed class UserErrorTextTests
{
    [Fact]
    public void From_TiposConhecidosViramFraseCurtaSemCaminho()
    {
        var denied = new UnauthorizedAccessException(
            @"Access to the path 'C:\Users\Gabriel\Documents\historico.json' is denied.");
        Assert.Equal("sem permissão para acessar o arquivo ou a pasta", UserErrorText.From(denied));
        Assert.DoesNotContain("Gabriel", UserErrorText.From(denied));
        Assert.Equal("arquivo ou pasta não encontrado",
            UserErrorText.From(new FileNotFoundException("x", @"C:\Users\Gabriel\a.txt")));
        Assert.Equal("operação cancelada", UserErrorText.From(new OperationCanceledException()));
        Assert.Equal("erro desconhecido", UserErrorText.From(null));
    }

    [Fact]
    public void Sanitize_RemoveCaminhoELimitaTamanho()
    {
        string cleaned = UserErrorText.Sanitize(
            @"Falhou em C:\Users\Gabriel\AppData\Local\ResetExplode\log.txt e em \\servidor\pasta\arquivo.bin agora");
        Assert.DoesNotContain("Gabriel", cleaned);
        Assert.DoesNotContain("servidor", cleaned);
        Assert.Contains("[caminho]", cleaned);

        string huge = UserErrorText.Sanitize(new string('a', 500));
        Assert.True(huge.Length <= 160);
        Assert.EndsWith("…", huge);
        Assert.Equal("erro desconhecido", UserErrorText.Sanitize("   "));
        Assert.Equal("erro desconhecido", UserErrorText.Sanitize(null));
    }

    [Fact]
    public void Sanitize_SobrenomeComEspacoNaoVaza()
    {
        // A regex antiga parava no primeiro espaço: sobrava o sobrenome.
        foreach (string entrada in new[]
                 {
                     @"Falhou em C:\Users\João Silva\arquivo.txt agora",
                     "Falhou em C:/Users/João Silva/arquivo.txt agora",
                     @"Falhou em %USERPROFILE%\Documentos\arquivo.txt agora",
                 })
        {
            string cleaned = UserErrorText.Sanitize(entrada);
            Assert.DoesNotContain("Silva", cleaned);
            Assert.DoesNotContain("João", cleaned);
            Assert.Contains("[caminho]", cleaned);
        }
    }

    [Fact]
    public void Sanitize_TetoMaiorParaMensagemPropria()
    {
        string longa = new string('a', 300);
        Assert.Equal(longa, UserErrorText.Sanitize(longa, 400));
        Assert.True(UserErrorText.Sanitize(longa, 10).Length <= 10);
        Assert.True(UserErrorText.Sanitize(longa, 0).Length <= 2);
    }

    [Fact]
    public void Telas_NaoMostramMensagemCruaDaExcecao()
    {
        // ex.Message cru na tela vaza caminho do PC; exceções: comparação
        // interna IsFatalApiError (não exibe), Sanitize (saneado), o log
        // local AppLog (detalhe completo só no arquivo do usuário) e o
        // próprio UserErrorText. Vale para todo .cs da raiz, não só telas:
        // mensagem montada fora da página também chega à tela/histórico.
        string raiz = GuardasContencaoTests.RaizPublica();
        foreach (string arquivo in Directory.GetFiles(raiz, "*.cs"))
        {
            string nome = Path.GetFileName(arquivo);
            if (nome is "AppLog.cs" or "UserErrorText.cs") continue;
            string fonte = File.ReadAllText(arquivo);
            int crus = fonte.Split("ex.Message").Length - 1;
            int internos = fonte.Split("IsFatalApiError(ex.Message)").Length - 1
                + fonte.Split("Sanitize(ex.Message").Length - 1;
            Assert.True(crus == internos,
                $"{Path.GetFileName(arquivo)}: {crus} ex.Message, {internos} internos/saneados");
        }
        string disco = DiskPresentation.InnerMessage(new AggregateException(
            new UnauthorizedAccessException(@"C:\Users\Gabriel\x")));
        Assert.DoesNotContain("Gabriel", disco);
    }
}
