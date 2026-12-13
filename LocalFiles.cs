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
}
