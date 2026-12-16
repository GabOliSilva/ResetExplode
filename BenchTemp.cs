using System.IO;

namespace ResetExplode;

/// <summary>
/// Pasta temporária própria de cada execução de benchmark. O caminho
/// previsível antigo (ResetExplodeBench fixo) podia ser uma junção/symlink
/// pré-plantado: o benchmark escreveria dentro do alvo e a limpeza
/// recursiva apagaria o conteúdo dele. Agora cada execução cria uma pasta
/// com Guid, recusa reparse point e só apaga recursivamente pasta com o
/// nome que ela mesma geraria.
/// </summary>
internal static class BenchTemp
{
    internal const string Prefix = "ResetExplodeBench-";

    internal static string NewDirPath(string baseDir) =>
        Path.Combine(baseDir, Prefix + Guid.NewGuid().ToString("N"));

    /// <summary>Nome no formato gerado aqui: prefixo + Guid "N" (32 hex).</summary>
    internal static bool IsOwnDirName(string? name)
    {
        if (name == null || !name.StartsWith(Prefix, StringComparison.Ordinal)) return false;
        string suffix = name[Prefix.Length..];
        return suffix.Length == 32 && Guid.TryParseExact(suffix, "N", out _);
    }

    internal static string Create(string baseDir)
    {
        string dir = NewDirPath(baseDir);
        Directory.CreateDirectory(dir);
        if ((File.GetAttributes(dir) & FileAttributes.ReparsePoint) != 0)
            throw new IOException("Pasta de teste do benchmark é um link; execução recusada.");
        return dir;
    }

    /// <summary>Teto de itens da exclusão de temporários próprios.</summary>
    internal const int MaxDeleteEntries = 100_000;

    /// <summary>
    /// Apaga uma árvore temporária sem seguir link interno: junção ou
    /// symlink dentro dela é removido como link, nunca atravessado —
    /// a exclusão recursiva comum apagaria o conteúdo do alvo. Coleta
    /// tudo antes de apagar (com teto); passou do teto ou a raiz é
    /// link, não apaga nada e devolve false. Item que falhar (em uso)
    /// não impede os demais, mas o resultado é false.
    /// </summary>
    internal static bool DeleteTreeNoLinks(string dir,
        int maxEntries = MaxDeleteEntries)
    {
        if (maxEntries <= 0 || !Directory.Exists(dir)) return maxEntries > 0;
        if ((File.GetAttributes(dir) & FileAttributes.ReparsePoint) != 0)
            return false;
        var dirs = new List<string>();
        var files = new List<string>();
        var links = new List<(string Path, bool IsDirectory)>();
        var stack = new Stack<string>();
        stack.Push(dir);
        int seen = 0;
        while (stack.Count > 0)
        {
            string current = stack.Pop();
            dirs.Add(current);
            foreach (string entry in Directory.EnumerateFileSystemEntries(current))
            {
                if (++seen > maxEntries) return false;
                FileAttributes attrs = File.GetAttributes(entry);
                if ((attrs & FileAttributes.ReparsePoint) != 0)
                    links.Add((entry,
                        (attrs & FileAttributes.Directory) != 0));
                else if ((attrs & FileAttributes.Directory) != 0)
                    stack.Push(entry);
                else
                    files.Add(entry);
            }
        }
        bool ok = true;
        foreach (string file in files)
            try
            {
                File.SetAttributes(file, FileAttributes.Normal);
                File.Delete(file);
            }
            catch (Exception ex) when (ex is IOException
                or UnauthorizedAccessException)
            { ok = false; }
        foreach (var (path, isDirectory) in links)
            try
            {
                // Apaga o link em si; o alvo não é tocado.
                if (isDirectory) Directory.Delete(path, recursive: false);
                else File.Delete(path);
            }
            catch (Exception ex) when (ex is IOException
                or UnauthorizedAccessException)
            { ok = false; }
        foreach (string d in dirs.OrderByDescending(x => x.Length))
            try { Directory.Delete(d, recursive: false); }
            catch (Exception ex) when (ex is IOException
                or UnauthorizedAccessException)
            { ok = false; }
        return ok;
    }

    /// <summary>Apaga só pasta própria e sem ser link.</summary>
    internal static void DeleteOwn(string dir)
    {
        if (!IsOwnDirName(Path.GetFileName(dir))) return;
        DeleteTreeNoLinks(dir);
    }
}
