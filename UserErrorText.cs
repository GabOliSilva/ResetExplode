using System.IO;
using System.Text.RegularExpressions;

namespace ResetExplode;

/// <summary>
/// Texto de erro seguro para a tela: a mensagem crua da exceção pode
/// carregar caminho completo do PC (com nome de usuário) e texto gigante
/// do sistema; em captura de tela/relatório isso vaza dado pessoal.
/// Tipos conhecidos viram frase curta em português; o resto passa por
/// saneamento (caminhos removidos, teto de tamanho). O detalhe completo
/// continua no log local via AppLog, nunca na tela.
/// </summary>
public static partial class UserErrorText
{
    private const int MaxLength = 160;

    // Caminho Windows (C:\... ou \\servidor\...) até aspas/fim de frase.
    [GeneratedRegex(@"(?:[A-Za-z]:\\|\\\\)[^\s""'<>|]*", RegexOptions.CultureInvariant)]
    private static partial Regex PathPattern();

    public static string From(Exception? ex) => ex switch
    {
        null => "erro desconhecido",
        UnauthorizedAccessException => "sem permissão para acessar o arquivo ou a pasta",
        FileNotFoundException or DirectoryNotFoundException => "arquivo ou pasta não encontrado",
        PathTooLongException => "caminho longo demais",
        IOException => "falha de leitura/gravação no disco",
        OutOfMemoryException => "sem memória disponível",
        OperationCanceledException => "operação cancelada",
        _ => Sanitize(ex.Message),
    };

    /// <summary>Remove caminhos e limita o tamanho de texto externo.</summary>
    internal static string Sanitize(string? message) => Sanitize(message, MaxLength);

    /// <summary>Mesmo saneamento com teto maior, para mensagem própria longa.</summary>
    internal static string Sanitize(string? message, int maxLength)
    {
        string text = PathPattern().Replace(message ?? "", "[caminho]");
        text = string.Join(" ", text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        if (text.Length == 0) return "erro desconhecido";
        int cap = Math.Max(2, maxLength);
        return text.Length <= cap ? text : text[..(cap - 1)].TrimEnd() + "…";
    }
}
