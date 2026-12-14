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

    /// <summary>Apaga recursivamente só pasta própria e sem ser link.</summary>
    internal static void DeleteOwn(string dir)
    {
        if (!IsOwnDirName(Path.GetFileName(dir))) return;
        if (!Directory.Exists(dir)) return;
        if ((File.GetAttributes(dir) & FileAttributes.ReparsePoint) != 0) return;
        Directory.Delete(dir, recursive: true);
    }
}
