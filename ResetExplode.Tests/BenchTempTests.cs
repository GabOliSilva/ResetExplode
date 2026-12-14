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
}
