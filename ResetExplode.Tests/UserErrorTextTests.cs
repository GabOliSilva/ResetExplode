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
}
