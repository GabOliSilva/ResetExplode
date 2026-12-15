using System.IO;
using System.Text;

namespace ResetExplode;

/// <summary>Leitura local com teto: arquivo gigante cai na recuperação existente.</summary>
internal static class LocalFiles
{
    internal static string ReadTextCapped(string path, int maxBytes)
    {
        var info = new FileInfo(path);
        if (info.Length > maxBytes)
            throw new InvalidDataException($"Arquivo local grande demais: {Path.GetFileName(path)}.");
        return File.ReadAllText(path, Encoding.UTF8);
    }

    /// <summary>
    /// Linhas com teto por linha e de varredura total: linha gigante
    /// (arquivo corrompido/adulterado sem quebra) vira linha vazia —
    /// lixo que quem lê já ignora — sem alocar o conteúdo inteiro nem
    /// perder as linhas válidas seguintes. File.ReadLines alocaria a
    /// linha toda antes de qualquer teto de quantidade de linhas.
    /// </summary>
    internal static List<string> ReadLinesCapped(
        string path, int maxLines, int maxLineChars, int maxTotalChars)
    {
        var lines = new List<string>();
        if (maxLines <= 0 || maxLineChars <= 0 || maxTotalChars <= 0)
            return lines;
        using var reader = new StreamReader(
            path, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        var current = new StringBuilder();
        bool overlong = false;
        bool pending = false; // há linha em andamento (mesmo vazia ao fim)
        int total = 0;
        int read;
        while (lines.Count < maxLines && total < maxTotalChars
               && (read = reader.Read()) >= 0)
        {
            total++;
            char c = (char)read;
            if (c == '\r' || c == '\n')
            {
                // CRLF conta uma quebra só.
                if (c == '\r' && reader.Peek() == '\n' && total < maxTotalChars)
                {
                    reader.Read();
                    total++;
                }
                lines.Add(overlong ? "" : current.ToString());
                current.Clear();
                overlong = false;
                pending = false;
                continue;
            }
            pending = true;
            if (current.Length < maxLineChars) current.Append(c);
            else overlong = true;
        }
        // Última linha sem quebra final entra; parcial cortada pelo
        // teto total (arquivo hostil) é descartada, não truncada.
        if (pending && lines.Count < maxLines
            && (overlong || total < maxTotalChars || reader.Peek() < 0))
            lines.Add(overlong ? "" : current.ToString());
        return lines;
    }
}
