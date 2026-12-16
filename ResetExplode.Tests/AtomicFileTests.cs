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
}
