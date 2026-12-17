using System.IO;
using System.Text;

namespace ResetExplode;

/// <summary>
/// Escrita de exportação sem truncar o destino antes de concluir:
/// grava em temporário GUID na mesma pasta, força o disco e só então
/// substitui. Falta de espaço, travamento ou desligamento no meio
/// preserva a exportação anterior em vez de deixar arquivo parcial
/// com aparência de resultado. A substituição troca a entrada do
/// destino (link no destino não é atravessado).
/// </summary>
internal static class AtomicFile
{
    /// <summary>Apaga temporario sem lancar: falha aqui (antivirus
    /// travando o temp) nao pode mascarar gravacao ja concluida.</summary>
    internal static bool TryDeleteTemp(string path, string area)
    {
        try { if (File.Exists(path)) File.Delete(path); return true; }
        catch (Exception ex) when (ex is IOException
            or UnauthorizedAccessException)
        {
            AppLog.Warn(area,
                "Não foi possível apagar o arquivo temporário.", ex);
            return false;
        }
    }

    /// <summary>Mesma escrita atômica para bytes (PNG do cartão):
    /// codificar direto no destino truncava o arquivo anterior
    /// antes de concluir.</summary>
    internal static void WriteBytes(string path, byte[] bytes)
    {
        string full = Path.GetFullPath(path);
        string folder = Path.GetDirectoryName(full) ?? ".";
        string temp = Path.Combine(folder,
            ".reset-explode-" + Guid.NewGuid().ToString("N") + ".tmp");
        try
        {
            using (var stream = new FileStream(temp, FileMode.CreateNew,
                FileAccess.Write, FileShare.None))
            {
                stream.Write(bytes, 0, bytes.Length);
                stream.Flush(flushToDisk: true);
            }
            if (File.Exists(full))
                File.Replace(temp, full, null);
            else
                File.Move(temp, full);
        }
        catch
        {
            TryDeleteTemp(temp, "exportacao");
            throw;
        }
    }

    internal static void WriteText(string path, string text,
        Encoding? encoding = null)
    {
        string full = Path.GetFullPath(path);
        string folder = Path.GetDirectoryName(full) ?? ".";
        string temp = Path.Combine(folder,
            ".reset-explode-" + Guid.NewGuid().ToString("N") + ".tmp");
        try
        {
            using (var stream = new FileStream(temp, FileMode.CreateNew,
                FileAccess.Write, FileShare.None))
            using (var writer = new StreamWriter(stream,
                encoding ?? new UTF8Encoding(false)))
            {
                writer.Write(text);
                writer.Flush();
                stream.Flush(flushToDisk: true);
            }
            if (File.Exists(full))
                File.Replace(temp, full, null);
            else
                File.Move(temp, full);
        }
        catch
        {
            try { File.Delete(temp); }
            catch (Exception ex) when (ex is IOException
                or UnauthorizedAccessException)
            {
                AppLog.Warn("exportacao",
                    "Não foi possível apagar o temporário da exportação.", ex);
            }
            throw;
        }
    }
}
