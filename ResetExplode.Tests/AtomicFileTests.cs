using System.Text;
using Xunit;

namespace ResetExplode.Tests;

public sealed class AtomicFileTests : IDisposable
{
    private readonly string _folder = Path.Combine(
        Path.GetTempPath(), "reset-explode-atomic-" + Guid.NewGuid().ToString("N"));

    public AtomicFileTests() => Directory.CreateDirectory(_folder);
    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void GravaNovoESobrescreveSemDeixarTemporario()
    {
        string path = Path.Combine(_folder, "exportacao.txt");
        AtomicFile.WriteText(path, "primeiro");
        Assert.Equal("primeiro", File.ReadAllText(path));
        AtomicFile.WriteText(path, "segundo");
        Assert.Equal("segundo", File.ReadAllText(path));
        Assert.Single(Directory.GetFiles(_folder));
    }

    [Fact]
    public void CodificacaoPedidaEhRespeitada()
    {
        string path = Path.Combine(_folder, "relatorio.txt");
        AtomicFile.WriteText(path, "conteúdo", new UTF8Encoding(true));
        byte[] bytes = File.ReadAllBytes(path);
        Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF }, bytes[..3]);
        Assert.Equal("conteúdo", File.ReadAllText(path));
    }

    [Fact]
    public void FalhaNaoDeixaTemporario()
    {
        string path = Path.Combine(_folder, "pasta", "exportacao.txt");
        Assert.ThrowsAny<Exception>(() => AtomicFile.WriteText(path, "x"));
        Assert.Empty(Directory.GetFiles(_folder));
    }

    [Fact]
    public void TryDeleteTemp_TravadoNaoLanca()
    {
        string path = Path.Combine(Path.GetTempPath(),
            "reset-explode-teste-" + Guid.NewGuid().ToString("N") + ".tmp");
        using var stream = new FileStream(path, FileMode.CreateNew,
            FileAccess.Write, FileShare.None);
        // Handle aberto: apagar pode falhar, mas nunca lanca.
        AtomicFile.TryDeleteTemp(path, "teste");
        stream.Dispose();
        Assert.True(AtomicFile.TryDeleteTemp(path, "teste"));
        Assert.False(File.Exists(path));
    }
}

public sealed class AtomicFileBytesTests
{
    [Fact]
    public void WriteBytes_SubstituiInteiroECriaNovo()
    {
        string folder = Path.Combine(Path.GetTempPath(),
            "reset-explode-atomic-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            string path = Path.Combine(folder, "cartao.png");
            AtomicFile.WriteBytes(path, new byte[] { 1, 2, 3 });
            Assert.Equal(new byte[] { 1, 2, 3 }, File.ReadAllBytes(path));
            AtomicFile.WriteBytes(path, new byte[] { 9 });
            Assert.Equal(new byte[] { 9 }, File.ReadAllBytes(path));
            Assert.Single(Directory.GetFiles(folder));
        }
        finally { try { Directory.Delete(folder, true); } catch { } }
    }
}
