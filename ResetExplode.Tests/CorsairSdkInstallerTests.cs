using System.Globalization;
using System.IO.Compression;
using Xunit;

namespace ResetExplode.Tests;

/// <summary>
/// Instalador do SDK Corsair: parsing da release, escolha da DLL no zip,
/// cabeçalho e assinante. Não baixa nada.
/// </summary>
public sealed class CorsairSdkInstallerTests
{
    public CorsairSdkInstallerTests() =>
        Thread.CurrentThread.CurrentCulture = CultureInfo.InvariantCulture;

    [Fact]
    public void ParseRelease_OrdenaSdkAntesDoZipball()
    {
        string json = """
            {"tag_name":"v4.0","zipball_url":"https://github.com/CorsairOfficial/cue-sdk/zipball/v4.0","assets":[
              {"name":"docs.zip","browser_download_url":"https://github.com/CorsairOfficial/cue-sdk/releases/download/v4.0/docs.zip"},
              {"name":"cue-sdk.zip","browser_download_url":"https://github.com/CorsairOfficial/cue-sdk/releases/download/v4.0/sdk.zip"},
              {"name":"setup.exe","browser_download_url":"https://github.com/CorsairOfficial/cue-sdk/releases/download/v4.0/setup.exe"},
              {"name":"inseguro.zip","browser_download_url":"http://github.com/x.zip"},
              {"name":"falso.zip","browser_download_url":"https://github.com.exemplo.com/x.zip"}]}
            """;
        var (tag, candidates) = CorsairSdkInstaller.ParseRelease(json);
        Assert.Equal("v4.0", tag);
        Assert.Equal(new[] { "cue-sdk.zip", "docs.zip", "código-fonte v4.0" },
            candidates.Select(c => c.Name));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("não é json")]
    [InlineData("[]")]
    [InlineData("""{"tag_name":123,"assets":"x"}""")]
    [InlineData("""{"assets":[42,{"name":1,"browser_download_url":2}]}""")]
    public void ParseRelease_ToleraMalformado(string? json)
    {
        var (tag, candidates) = CorsairSdkInstaller.ParseRelease(json);
        Assert.Equal("?", tag);
        Assert.Empty(candidates);
    }

    [Fact]
    public void SelectDllEntry_PrefereX64Redist()
    {
        var entries = new[]
        {
            "sdk/bin/x86/iCUESDK.x64_2019.dll",
            "sdk/redist/x64/iCUESDK.x64_2019.dll",
            "sdk/leiame.txt",
        };
        Assert.Equal("sdk/redist/x64/iCUESDK.x64_2019.dll",
            CorsairSdkInstaller.SelectDllEntry(entries));
        Assert.Equal("a/ICUESDK.X64_2019.DLL",
            CorsairSdkInstaller.SelectDllEntry(new[] { "a/ICUESDK.X64_2019.DLL" }));
        Assert.Null(CorsairSdkInstaller.SelectDllEntry(new[] { "a/outra.dll" }));
        Assert.Null(CorsairSdkInstaller.SelectDllEntry(Array.Empty<string>()));
    }

    [Fact]
    public void CheckDllHeader_TamanhoEMagic()
    {
        Assert.True(CorsairSdkInstaller.CheckDllHeader(100_000, new byte[] { (byte)'M', (byte)'Z' }));
        Assert.False(CorsairSdkInstaller.CheckDllHeader(99_999, new byte[] { (byte)'M', (byte)'Z' }));
        Assert.False(CorsairSdkInstaller.CheckDllHeader(200_000, new byte[] { (byte)'Z', (byte)'M' }));
        Assert.False(CorsairSdkInstaller.CheckDllHeader(200_000, Array.Empty<byte>()));
    }

    [Theory]
    [InlineData("CN=Corsair Memory, Inc., O=Corsair", true)]
    [InlineData("CN=NotCorsair LLC", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void SignerMatches_Palavra(string? signer, bool expected) =>
        Assert.Equal(expected, AuthenticodeSigner.SignerMatches(signer, "Corsair"));

    [Fact]
    public void FormatDownloadProgress_ComESemTotal()
    {
        Assert.Equal("Baixando sdk.zip… 1.0 de 2.0 MB",
            CorsairSdkInstaller.FormatDownloadProgress("sdk.zip", 1_048_576, 2_097_152));
        Assert.Equal("Baixando sdk.zip… 1.0 MB",
            CorsairSdkInstaller.FormatDownloadProgress("sdk.zip", 1_048_576, 0));
    }

    [Fact]
    public async Task Install_CanceladoAntes_NaoBaixaNada()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => CorsairSdkInstaller.InstallAsync(_ => { }, cts.Token));
    }

    [Fact]
    public void FinalUrl_PortaNaoPadraoRecusada()
    {
        Assert.False(CorsairSdkInstaller.IsAllowedFinalUrl(
            "https://objects.githubusercontent.com:8443/github-production-release-asset/x"));
        Assert.True(CorsairSdkInstaller.IsAllowedFinalUrl(
            "https://objects.githubusercontent.com/github-production-release-asset/x"));
    }

    [Fact]
    public void ParseRelease_RascunhoPreReleaseEAssetNaoEnviadoRecusados()
    {
        const string asset = "{\"name\":\"sdk.zip\",\"state\":\"uploaded\"," +
            "\"browser_download_url\":\"https://github.com/CorsairOfficial/cue-sdk/releases/download/v1/sdk.zip\"}";
        Assert.Empty(CorsairSdkInstaller.ParseRelease(
            "{\"tag_name\":\"v1\",\"draft\":true,\"assets\":[" + asset + "]}").Candidates);
        Assert.Empty(CorsairSdkInstaller.ParseRelease(
            "{\"tag_name\":\"v1\",\"prerelease\":true,\"assets\":[" + asset + "]}").Candidates);
        Assert.Empty(CorsairSdkInstaller.ParseRelease(
            "{\"tag_name\":\"v1\",\"assets\":[{\"name\":\"sdk.zip\",\"state\":\"starter\"," +
            "\"browser_download_url\":\"https://github.com/CorsairOfficial/cue-sdk/releases/download/v1/sdk.zip\"}]}").Candidates);
        Assert.Single(CorsairSdkInstaller.ParseRelease(
            "{\"tag_name\":\"v1\",\"assets\":[" + asset + "]}").Candidates);
    }

    [Fact]
    public void CopyCapped_NoTetoCopia_PassandoDoTetoParaSemEscreverExcedente()
    {
        using var src = new MemoryStream(new byte[10]);
        using var dst = new MemoryStream();
        Assert.Equal(10, CorsairSdkInstaller.CopyCapped(src, dst, 10));
        Assert.Equal(10, dst.Length);

        using var src2 = new MemoryStream(new byte[11]);
        using var dst2 = new MemoryStream();
        Assert.Throws<InvalidDataException>(
            () => CorsairSdkInstaller.CopyCapped(src2, dst2, 10));
        Assert.True(dst2.Length <= 10);

        using var src3 = new MemoryStream(Array.Empty<byte>());
        using var dst3 = new MemoryStream();
        Assert.Equal(0, CorsairSdkInstaller.CopyCapped(src3, dst3, 0));
    }

    [Fact]
    public void ExtractDll_ZipComEntradasDemaisRecusaSemExtrair()
    {
        string dir = Path.Combine(Path.GetTempPath(),
            "reset-explode-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            string zipPath = Path.Combine(dir, "sdk.zip");
            using (var zip = ZipFile.Open(zipPath, ZipArchiveMode.Create))
            {
                for (int i = 0; i <= CorsairSdkInstaller.MaxZipEntries; i++)
                    zip.CreateEntry($"arquivo-{i}.txt");
                zip.CreateEntry("redist/x64/iCUESDK.x64_2019.dll");
            }
            Assert.Throws<InvalidDataException>(
                () => CorsairSdkInstaller.ExtractDll(zipPath, dir));
            Assert.False(File.Exists(
                Path.Combine(dir, "iCUESDK.x64_2019.dll")));

            // No teto exato, a DLL é extraída normalmente.
            string zipOk = Path.Combine(dir, "ok.zip");
            using (var zip = ZipFile.Open(zipOk, ZipArchiveMode.Create))
            {
                var entry = zip.CreateEntry("redist/x64/iCUESDK.x64_2019.dll");
                using var w = new StreamWriter(entry.Open());
                w.Write("dll");
            }
            string? extracted = CorsairSdkInstaller.ExtractDll(zipOk, dir);
            Assert.NotNull(extracted);
            Assert.True(File.Exists(extracted));
        }
        finally { Directory.Delete(dir, true); }
    }
}
