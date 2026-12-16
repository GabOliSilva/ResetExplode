using Xunit;

namespace ResetExplode.Tests;

public sealed class BenchTempTests
{
    [Fact]
    public void NewDirPath_UnicoPorExecucaoENomeProprio()
    {
        string a = BenchTemp.NewDirPath(Path.GetTempPath());
        string b = BenchTemp.NewDirPath(Path.GetTempPath());
        Assert.NotEqual(a, b);
        Assert.True(BenchTemp.IsOwnDirName(Path.GetFileName(a)));
        Assert.False(BenchTemp.IsOwnDirName("ResetExplodeBench"));
        Assert.False(BenchTemp.IsOwnDirName("ResetExplodeBench-xyz"));
        Assert.False(BenchTemp.IsOwnDirName(null));
    }

    [Fact]
    public void CreateEDeleteOwn_SoApagaAPastaDaExecucao()
    {
        string dir = BenchTemp.Create(Path.GetTempPath());
        try
        {
            File.WriteAllText(Path.Combine(dir, "bench.tmp"), "teste");
            Assert.True(Directory.Exists(dir));
        }
        finally { BenchTemp.DeleteOwn(dir); }
        Assert.False(Directory.Exists(dir));
    }

    [Fact]
    public void DeleteOwn_RecusaPastaQueNaoGerou()
    {
        string dir = Path.Combine(Path.GetTempPath(),
            "pasta-alheia-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            File.WriteAllText(Path.Combine(dir, "importante.txt"), "não apagar");
            BenchTemp.DeleteOwn(dir);
            Assert.True(File.Exists(Path.Combine(dir, "importante.txt")));
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    [Fact]
    public void DeleteTreeNoLinks_ApagaAninhadoERespeitaTeto()
    {
        string dir = Path.Combine(Path.GetTempPath(),
            "re-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(dir, "sub", "fundo"));
        File.WriteAllText(Path.Combine(dir, "a.tmp"), "x");
        File.WriteAllText(Path.Combine(dir, "sub", "fundo", "b.tmp"), "y");
        // Teto menor que a árvore: nada é apagado.
        Assert.False(BenchTemp.DeleteTreeNoLinks(dir, maxEntries: 2));
        Assert.True(File.Exists(Path.Combine(dir, "a.tmp")));
        Assert.False(BenchTemp.DeleteTreeNoLinks(dir, maxEntries: 0));
        Assert.True(BenchTemp.DeleteTreeNoLinks(dir));
        Assert.False(Directory.Exists(dir));
        // Pasta ausente é sucesso (nada a apagar).
        Assert.True(BenchTemp.DeleteTreeNoLinks(dir));
    }

    [Fact]
    public void DeleteTreeNoLinks_LinkInternoNaoApagaAlvo()
    {
        string dir = Path.Combine(Path.GetTempPath(),
            "re-test-" + Guid.NewGuid().ToString("N"));
        string fora = Path.Combine(Path.GetTempPath(),
            "re-test-" + Guid.NewGuid().ToString("N"));
        string link = Path.Combine(dir, "atalho");
        bool linkCriado = false;
        try
        {
            Directory.CreateDirectory(dir);
            Directory.CreateDirectory(fora);
            File.WriteAllText(Path.Combine(fora, "importante.txt"), "fica");
            File.WriteAllText(Path.Combine(dir, "a.tmp"), "x");
            try { Directory.CreateSymbolicLink(link, fora); linkCriado = true; }
            catch (Exception ex) when (ex is UnauthorizedAccessException
                or IOException or PlatformNotSupportedException)
            {
                return; // sem privilégio de link aqui; guarda cobre
            }
            Assert.True(BenchTemp.DeleteTreeNoLinks(dir));
            Assert.False(Directory.Exists(dir));
            Assert.True(File.Exists(Path.Combine(fora, "importante.txt")));
        }
        finally
        {
            if (linkCriado && Directory.Exists(link))
                Directory.Delete(link, false);
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
            if (Directory.Exists(fora)) Directory.Delete(fora, true);
        }
    }
}
