using Xunit;

namespace ResetExplode.Tests;

public sealed class LocalFilesTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(),
        "reset-explode-tests-" + Guid.NewGuid().ToString("N"));

    [Fact]
    public void ReadTextCapped_RecusaArquivoGrande()
    {
        Directory.CreateDirectory(_folder);
        string path = Path.Combine(_folder, "x.json");
        File.WriteAllText(path, new string('x', 100));
        Assert.Equal(100, LocalFiles.ReadTextCapped(path, 100).Length);
        Assert.Throws<InvalidDataException>(() => LocalFiles.ReadTextCapped(path, 10));
    }

    [Fact]
    public void ReadLinesCapped_LinhaGiganteViraLixoSemPerderSeguintes()
    {
        Directory.CreateDirectory(_folder);
        string path = Path.Combine(_folder, "diario.txt");
        File.WriteAllText(path,
            "inicio;a\n" + new string('x', 100_000) + "\namostra;0\r\nparada");
        var lines = LocalFiles.ReadLinesCapped(path, 10, 64, 1_000_000);
        Assert.Equal(new[] { "inicio;a", "", "amostra;0", "parada" }, lines);
    }

    [Fact]
    public void ReadLinesCapped_TetosDeLinhasETotalEBordas()
    {
        Directory.CreateDirectory(_folder);
        string path = Path.Combine(_folder, "diario.txt");
        File.WriteAllText(path, "a\n\nbb\nccc");
        Assert.Equal(new[] { "a", "" },
            LocalFiles.ReadLinesCapped(path, 2, 64, 1_000));
        // Teto total corta no meio da linha: parcial é descartada.
        Assert.Equal(new[] { "a", "" },
            LocalFiles.ReadLinesCapped(path, 10, 64, 5));
        // No teto exato da linha entra; um a mais vira lixo.
        File.WriteAllText(path, "1234\n12345\n");
        Assert.Equal(new[] { "1234", "" },
            LocalFiles.ReadLinesCapped(path, 10, 4, 1_000));
        File.WriteAllText(path, "");
        Assert.Empty(LocalFiles.ReadLinesCapped(path, 10, 4, 1_000));
        Assert.Empty(LocalFiles.ReadLinesCapped(path, 0, 4, 1_000));
        Assert.Empty(LocalFiles.ReadLinesCapped(path, 10, 0, 1_000));
        Assert.Empty(LocalFiles.ReadLinesCapped(path, 10, 4, 0));
    }

    [Fact]
    public void Sanitize_LimitaColecoesENumeros()
    {
        var settings = new AppSettings
        {
            BenchRuns = Enumerable.Range(0, 150)
                .Select(i => new BenchRun(new DateTime(2020, 6, 1), double.NaN, 1e20, false, new string('c', 500)))
                .ToList(),
            BenchRecords = Enumerable.Range(0, 250)
                .Select(i => new BenchRecord(new DateTime(2020, 6, 1), "gpu", double.PositiveInfinity, "ok"))
                .ToList(),
            CustomGames = Enumerable.Range(0, 600)
                .Select(i => new CustomGame { Name = "jogo", Exe = "x.exe" }).ToList(),
            ComDbBackup = new byte[1_000_001],
        }.Sanitize();

        Assert.Equal(100, settings.BenchRuns.Count);
        Assert.All(settings.BenchRuns, r =>
        {
            Assert.Null(r.Multi);
            Assert.Null(r.Single);
            Assert.Equal(256, r.Cpu.Length);
        });
        Assert.Equal(200, settings.BenchRecords.Count);
        Assert.All(settings.BenchRecords, r => Assert.Equal(0, r.Score));
        Assert.Equal(500, settings.CustomGames.Count);
        Assert.Null(settings.ComDbBackup);
    }

    [Fact]
    public void Vdf_LimitaToken()
    {
        string text = "\"root\" { \"key\" \"" + new string('x', Vdf.MaxTokenChars + 100) + "\" }";
        VdfNode root = Vdf.Parse(text);
        Assert.Equal(Vdf.MaxTokenChars, root.Child("root")!.Get("key")!.Length);
    }

    [Fact]
    public void Vdf_TokenSoDeEscapesRespeitaTetoEMarcaPerda()
    {
        string text = "\"root\" { \"key\" \"" +
            string.Concat(Enumerable.Repeat("\\a", Vdf.MaxTokenChars + 100)) + "\" }";
        VdfNode root = Vdf.Parse(text, out bool lossy);
        Assert.True(lossy);
        Assert.Equal(Vdf.MaxTokenChars, root.Child("root")!.Get("key")!.Length);
    }

    [Fact]
    public void Vdf_NormalSemPerdaEProfundoComPerda()
    {
        Vdf.Parse("\"root\" { \"key\" \"valor\" }", out bool normal);
        Assert.False(normal);
        string deep = string.Concat(Enumerable.Repeat("\"a\" { ", Vdf.MaxDepth + 5));
        Vdf.Parse(deep, out bool lossy);
        Assert.True(lossy);
    }

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, recursive: true);
    }
}
